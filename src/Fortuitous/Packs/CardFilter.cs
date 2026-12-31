using System;
using System.Collections.Generic;
using System.Text;
using Fortuitous.Cards;

namespace Fortuitous.Packs
{
    /// <summary>
    /// Selects the printings a pool draws from, by set, rarity, variant and tag (ARCHITECTURE.md
    /// §2.5, §4.1).
    /// </summary>
    /// <remarks>
    /// Immutable: every method returns a new filter, so you can share a partly built one.
    /// <para>
    /// <b>Each method adds an alternative within its own axis, and the four axes are combined with
    /// AND.</b> So <c>Any.FromSet(Sets.Emberfall).RarityAtLeast(Tier.Rare).Rarity(Tier.Promo)</c>
    /// reads as "from Emberfall, and either rare-or-better or a promo".
    /// </para>
    /// <para>
    /// <b>Remember the variant axis.</b> A generated foil is a separate printing with its base
    /// card's rarity (§2.2), so a filter naming only <c>common</c> matches the foil commons too. In
    /// a real set that gave 162 matches where 81 were wanted. A pool of non-foil commons is
    /// <c>Any.FromSet(blb).Rarity(common).WithoutVariant()</c>, and the pool for a foil slot is
    /// <c>Any.FromSet(blb).Variant(foil)</c>. See
    /// <see href="https://github.com/danielcoop/Fortuitous/blob/main/docs/REAL-PRODUCT-VALIDATION.md">REAL-PRODUCT-VALIDATION</see>.
    /// </para>
    /// <para>
    /// <b>Tags are ORed, never ANDed.</b> <c>Tagged(spring, summer)</c> means either. There is
    /// deliberately no way to ask for a printing with <i>both</i> tags, because every method on
    /// this type adds an alternative.
    /// </para>
    /// <para>
    /// <b>Comparisons never match an unranked tier.</b> A rarity absent from the catalogue's
    /// <see cref="RarityLadder"/> is unranked, and <see cref="RarityAtLeast"/> and
    /// <see cref="RarityBetween"/> exclude it. So a promo can never reach a slot that did not name
    /// it, but a slot meaning "anything good" silently leaves side tiers out. Name them with
    /// <see cref="Rarity"/> when you want them.
    /// </para>
    /// <para>
    /// Selection walks the catalogue in authoring order, so the same filter always gives a pool in
    /// the same order (§5.3).
    /// </para>
    /// </remarks>
    public sealed class CardFilter
    {
        private static readonly SetId[] NoSets = Array.Empty<SetId>();
        private static readonly RarityClause[] NoRarities = Array.Empty<RarityClause>();
        private static readonly VariantClause[] NoVariants = Array.Empty<VariantClause>();
        private static readonly Tag[] NoTags = Array.Empty<Tag>();

        private readonly SetId[] _sets;
        private readonly RarityClause[] _rarities;
        private readonly VariantClause[] _variants;
        private readonly Tag[] _tags;

        private CardFilter(SetId[] sets, RarityClause[] rarities, VariantClause[] variants, Tag[] tags)
        {
            _sets = sets;
            _rarities = rarities;
            _variants = variants;
            _tags = tags;
        }

        /// <summary>Matches every printing in the catalogue. The starting point for every filter.</summary>
        public static CardFilter Any { get; } = new CardFilter(NoSets, NoRarities, NoVariants, NoTags);

        /// <summary>
        /// Adds a set to draw from. Without this, a pool covers every set in the catalogue.
        /// </summary>
        /// <param name="set">The set's id.</param>
        /// <returns>A new filter with this set added to the set axis.</returns>
        /// <exception cref="ArgumentException"><paramref name="set"/> is
        /// default-constructed.</exception>
        public CardFilter FromSet(SetId set)
        {
            if (!set.HasValue)
            {
                throw new ArgumentException("Set id must be initialised.", nameof(set));
            }

            for (var i = 0; i < _sets.Length; i++)
            {
                if (_sets[i] == set)
                {
                    return this;
                }
            }

            return new CardFilter(Append(_sets, set), _rarities, _variants, _tags);
        }

        /// <summary>
        /// Adds rarity tiers by name. This works for any tier, and is the only way to reach one
        /// that is not on the ladder.
        /// </summary>
        /// <exception cref="ArgumentException">No tier is named, or one is
        /// default-constructed.</exception>
        public CardFilter Rarity(params Rarity[] rarities)
        {
            if (rarities is null)
            {
                throw new ArgumentNullException(nameof(rarities));
            }

            if (rarities.Length == 0)
            {
                throw new ArgumentException("Name at least one rarity tier.", nameof(rarities));
            }

            var clauses = _rarities;

            for (var i = 0; i < rarities.Length; i++)
            {
                clauses = Append(clauses, RarityClause.Exactly(Initialised(rarities[i], nameof(rarities))));
            }

            return new CardFilter(_sets, clauses, _variants, _tags);
        }

        /// <summary>
        /// Adds "<paramref name="minimum"/> or better", using the ladder. Unranked tiers never
        /// match.
        /// </summary>
        /// <exception cref="ArgumentException"><paramref name="minimum"/> is
        /// default-constructed.</exception>
        public CardFilter RarityAtLeast(Rarity minimum) =>
            new CardFilter(
                _sets,
                Append(_rarities, RarityClause.From(Initialised(minimum, nameof(minimum)), default)),
                _variants,
                _tags);

        /// <summary>
        /// Adds a range of ladder tiers, including both ends. Unranked tiers never match.
        /// </summary>
        /// <exception cref="ArgumentException">Either bound is default-constructed.</exception>
        public CardFilter RarityBetween(Rarity minimum, Rarity maximum) =>
            new CardFilter(
                _sets,
                Append(_rarities, RarityClause.From(Initialised(minimum, nameof(minimum)), Initialised(maximum, nameof(maximum)))),
                _variants,
                _tags);

        private static Rarity Initialised(Rarity rarity, string parameter) =>
            rarity.HasValue ? rarity : throw new ArgumentException("Rarity must be initialised.", parameter);

        /// <summary>
        /// Adds variants, such as foil, reverse holo or alternate art. Base printings, which carry
        /// no descriptor, do not match; add them with <see cref="WithoutVariant"/>.
        /// </summary>
        /// <param name="variants">One or more variant descriptors. Naming none is an error.</param>
        /// <returns>A new filter with these alternatives added to the variant axis.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="variants"/> is null.</exception>
        /// <exception cref="ArgumentException"> <paramref name="variants"/> is empty, or one is
        /// default-constructed. </exception>
        public CardFilter Variant(params VariantDescriptor[] variants)
        {
            if (variants is null)
            {
                throw new ArgumentNullException(nameof(variants));
            }

            if (variants.Length == 0)
            {
                throw new ArgumentException("Name at least one variant descriptor.", nameof(variants));
            }

            var clauses = _variants;

            for (var i = 0; i < variants.Length; i++)
            {
                // A default descriptor stands for "base printing" inside this type, so accepting
                // one here would silently mean WithoutVariant.
                if (!variants[i].HasValue)
                {
                    throw new ArgumentException("Variant descriptor must be initialised.", nameof(variants));
                }

                clauses = Append(clauses, VariantClause.Exactly(variants[i]));
            }

            return new CardFilter(_sets, _rarities, clauses, _tags);
        }

        /// <summary>
        /// Adds base printings, which have no variant descriptor, as an alternative on the variant
        /// axis.
        /// </summary>
        /// <remarks>
        /// A pool chosen by rarity almost always wants this. Without it, a pool of commons silently
        /// includes every foil common, because a generated variant has its base card's rarity
        /// (§2.2).
        /// </remarks>
        /// <returns>A new filter with base printings added to the variant axis.</returns>
        public CardFilter WithoutVariant() =>
            new CardFilter(_sets, _rarities, Append(_variants, VariantClause.Base()), _tags);

        /// <summary>
        /// Adds tags. A printing matches if it carries <i>any</i> of the tags named across every
        /// call.
        /// </summary>
        /// <remarks>
        /// Use tags for cycles, subsets, seasons and similar groups (§2.1). They are compared
        /// ordinally (§3.1).
        /// </remarks>
        /// <param name="tags">One or more tags. Naming none is an error.</param>
        /// <returns>A new filter with these alternatives added to the tag axis.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="tags"/> is null.</exception>
        /// <exception cref="ArgumentException"> <paramref name="tags"/> is empty, or contains a
        /// default-constructed tag. </exception>
        public CardFilter Tagged(params Tag[] tags)
        {
            if (tags is null)
            {
                throw new ArgumentNullException(nameof(tags));
            }

            if (tags.Length == 0)
            {
                throw new ArgumentException("Name at least one tag.", nameof(tags));
            }

            var accumulated = _tags;

            for (var i = 0; i < tags.Length; i++)
            {
                if (!tags[i].HasValue)
                {
                    throw new ArgumentException("Tag must be initialised.", nameof(tags));
                }

                accumulated = Append(accumulated, tags[i]);
            }

            return new CardFilter(_sets, _rarities, _variants, accumulated);
        }

        /// <summary>Tests one printing against the filter.</summary>
        public bool Matches(CardDefinition card, RarityLadder ladder)
        {
            if (card is null)
            {
                throw new ArgumentNullException(nameof(card));
            }

            if (ladder is null)
            {
                throw new ArgumentNullException(nameof(ladder));
            }

            return MatchesSet(card) && MatchesRarity(card, ladder) && MatchesVariant(card) && MatchesTag(card);
        }

        /// <summary>Returns the matching printings in catalogue authoring order.</summary>
        public IReadOnlyList<CardDefinition> SelectFrom(Catalogue catalogue)
        {
            if (catalogue is null)
            {
                throw new ArgumentNullException(nameof(catalogue));
            }

            var cards = catalogue.Cards;
            var ladder = catalogue.RarityLadder;
            var matched = new List<CardDefinition>();

            // Authoring order, never dictionary order: this list becomes pool order (§5.3).
            for (var i = 0; i < cards.Count; i++)
            {
                if (MatchesSet(cards[i])
                    && MatchesRarity(cards[i], ladder)
                    && MatchesVariant(cards[i])
                    && MatchesTag(cards[i]))
                {
                    matched.Add(cards[i]);
                }
            }

            return matched;
        }

        /// <summary>
        /// Describes the first name in this filter that the catalogue has never heard of, or null
        /// when every name is known (ARCHITECTURE.md §7.1).
        /// </summary>
        /// <remarks>
        /// <b>A misspelt name among several would otherwise fail silently.</b> <c>Rarity(common,
        /// uncommmon)</c> still matches the commons, and the pool is just missing a tier. Types
        /// cannot catch it, because a misspelt rarity is a valid
        /// <see cref="Fortuitous.Cards.Rarity"/>.
        /// <para>
        /// A rarity is known when it is on the ladder <i>or</i> on a card: a set with no mythics
        /// yet may still name them. A comparison bound must be on the ladder, because an unranked
        /// bound can never match anything.
        /// </para>
        /// <para>
        /// Called when a pool is built and not from <see cref="SelectFrom"/>, because asking a
        /// catalogue "any foils?" is a fair question even when the answer is none.
        /// </para>
        /// </remarks>
        internal string? DescribeUnknownName(Catalogue catalogue)
        {
            for (var i = 0; i < _sets.Length; i++)
            {
                if (!catalogue.TryGetSet(_sets[i], out _))
                {
                    return $"set '{_sets[i]}', which the catalogue does not hold";
                }
            }

            for (var i = 0; i < _rarities.Length; i++)
            {
                var unknown = _rarities[i].DescribeUnknownName(catalogue);

                if (unknown is not null)
                {
                    return unknown;
                }
            }

            for (var i = 0; i < _variants.Length; i++)
            {
                if (!_variants[i].IsKnownTo(catalogue.Cards))
                {
                    return $"{_variants[i].Describe()}, which no card carries";
                }
            }

            for (var i = 0; i < _tags.Length; i++)
            {
                if (!IsKnownTag(_tags[i], catalogue.Cards))
                {
                    return $"tag '{_tags[i]}', which no card carries";
                }
            }

            return null;
        }

        private static bool IsKnownTag(Tag tag, IReadOnlyList<CardDefinition> cards)
        {
            for (var i = 0; i < cards.Count; i++)
            {
                for (var j = 0; j < cards[i].Tags.Count; j++)
                {
                    if (cards[i].Tags[j] == tag)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Describes the filter for diagnostics.</summary>
        /// <returns>Text such as <c>set 'blb', rarity 'common', base printing</c>.</returns>
        public override string ToString()
        {
            if (_sets.Length == 0 && _rarities.Length == 0 && _variants.Length == 0 && _tags.Length == 0)
            {
                return "any card";
            }

            var text = new StringBuilder();

            for (var i = 0; i < _sets.Length; i++)
            {
                text.Append(i == 0 ? "set " : " or ").Append($"'{_sets[i].Value}'");
            }

            for (var i = 0; i < _rarities.Length; i++)
            {
                text.Append(i == 0 ? Lead(text, "rarity ") : " or ");
                text.Append(_rarities[i].Describe());
            }

            for (var i = 0; i < _variants.Length; i++)
            {
                // Each variant clause describes itself, so this axis needs no label.
                text.Append(i == 0 ? Lead(text, string.Empty) : " or ");
                text.Append(_variants[i].Describe());
            }

            for (var i = 0; i < _tags.Length; i++)
            {
                text.Append(i == 0 ? Lead(text, "tagged ") : " or ");
                text.Append($"'{_tags[i]}'");
            }

            return text.ToString();
        }

        // Axes are ANDed, so each one after the first follows a comma.
        private static string Lead(StringBuilder text, string label)
        {
            if (text.Length > 0)
            {
                text.Append(", ");
            }

            return label;
        }

        private static T[] Append<T>(T[] source, T value)
        {
            var extended = new T[source.Length + 1];
            Array.Copy(source, extended, source.Length);
            extended[source.Length] = value;
            return extended;
        }

        private bool MatchesSet(CardDefinition card)
        {
            if (_sets.Length == 0)
            {
                return true;
            }

            for (var i = 0; i < _sets.Length; i++)
            {
                if (card.Set == _sets[i])
                {
                    return true;
                }
            }

            return false;
        }

        private bool MatchesRarity(CardDefinition card, RarityLadder ladder)
        {
            if (_rarities.Length == 0)
            {
                return true;
            }

            for (var i = 0; i < _rarities.Length; i++)
            {
                if (_rarities[i].Matches(card.Rarity, ladder))
                {
                    return true;
                }
            }

            return false;
        }

        private bool MatchesVariant(CardDefinition card)
        {
            if (_variants.Length == 0)
            {
                return true;
            }

            for (var i = 0; i < _variants.Length; i++)
            {
                if (_variants[i].Matches(card.Variant))
                {
                    return true;
                }
            }

            return false;
        }

        private bool MatchesTag(CardDefinition card)
        {
            if (_tags.Length == 0)
            {
                return true;
            }

            var tags = card.Tags;

            for (var i = 0; i < _tags.Length; i++)
            {
                for (var j = 0; j < tags.Count; j++)
                {
                    // Ordinal, like every other identifier comparison (§3.1).
                    if (tags[j] == _tags[i])
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>One variant alternative: either a named descriptor or "no descriptor".</summary>
        private readonly struct VariantClause
        {
            private readonly VariantDescriptor _descriptor;

            private VariantClause(VariantDescriptor descriptor)
            {
                _descriptor = descriptor;
            }

            // The public constructor rejects blank text, so a descriptor with no value can only
            // mean the base-printing clause.
            internal static VariantClause Base() => new VariantClause(default);

            internal static VariantClause Exactly(VariantDescriptor descriptor) => new VariantClause(descriptor);

            internal bool Matches(VariantDescriptor? variant) =>
                _descriptor.HasValue
                    ? variant.HasValue && variant.Value == _descriptor
                    : !variant.HasValue || !variant.Value.HasValue;

            // The base-printing clause names nothing, so it cannot be misspelt.
            internal bool IsKnownTo(IReadOnlyList<CardDefinition> cards)
            {
                if (!_descriptor.HasValue)
                {
                    return true;
                }

                for (var i = 0; i < cards.Count; i++)
                {
                    if (Matches(cards[i].Variant))
                    {
                        return true;
                    }
                }

                return false;
            }

            internal string Describe() =>
                _descriptor.HasValue ? $"variant '{_descriptor.Value}'" : "base printing";
        }

        /// <summary>One rarity alternative: either a named tier or a ladder range.</summary>
        private readonly struct RarityClause
        {
            private readonly Rarity _exact;
            private readonly Rarity _minimum;
            private readonly Rarity _maximum;

            private RarityClause(Rarity exact, Rarity minimum, Rarity maximum)
            {
                _exact = exact;
                _minimum = minimum;
                _maximum = maximum;
            }

            internal static RarityClause Exactly(Rarity rarity) => new RarityClause(rarity, default, default);

            internal static RarityClause From(Rarity minimum, Rarity maximum)
            {
                if (!minimum.HasValue)
                {
                    throw new ArgumentException("A rarity range needs a lower bound.", nameof(minimum));
                }

                return new RarityClause(default, minimum, maximum);
            }

            internal bool Matches(Rarity rarity, RarityLadder ladder)
            {
                if (_exact.HasValue)
                {
                    return rarity == _exact;
                }

                // IsAtLeast is false when either side is unranked, which keeps an off-ladder tier
                // out of a comparison filter (§2.5).
                return ladder.IsAtLeast(rarity, _minimum)
                    && (!_maximum.HasValue || ladder.IsAtLeast(_maximum, rarity));
            }

            internal string? DescribeUnknownName(Catalogue catalogue)
            {
                var ladder = catalogue.RarityLadder;

                if (_exact.HasValue)
                {
                    return ladder.IsRanked(_exact) || IsOnACard(_exact, catalogue.Cards)
                        ? null
                        : $"rarity '{_exact}', which is not on the rarity ladder and which no card carries";
                }

                if (!ladder.IsRanked(_minimum))
                {
                    return UnrankedBound(_minimum);
                }

                return _maximum.HasValue && !ladder.IsRanked(_maximum) ? UnrankedBound(_maximum) : null;
            }

            private static string UnrankedBound(Rarity bound) =>
                $"rarity '{bound}' in a comparison, but it is not on the rarity ladder, so the comparison can " +
                "never match";

            private static bool IsOnACard(Rarity rarity, IReadOnlyList<CardDefinition> cards)
            {
                for (var i = 0; i < cards.Count; i++)
                {
                    if (cards[i].Rarity == rarity)
                    {
                        return true;
                    }
                }

                return false;
            }

            internal string Describe()
            {
                if (_exact.HasValue)
                {
                    return $"'{_exact.Value}'";
                }

                return _maximum.HasValue
                    ? $"'{_minimum.Value}' to '{_maximum.Value}'"
                    : $"'{_minimum.Value}' or better";
            }
        }
    }
}
