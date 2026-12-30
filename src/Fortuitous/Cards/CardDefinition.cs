using System;
using System.Collections.Generic;

namespace Fortuitous.Cards
{
    /// <summary>
    /// A specific card printing in a specific set — not an abstract card (ARCHITECTURE.md §2.1).
    /// </summary>
    /// <remarks>
    /// Carries only core-owned, collectible-economy fields. Consumer data (art, stats, flavour
    /// text, game-specific fields) lives in consumer-owned side tables keyed by <see cref="CardId"/>
    /// (§2.6), and the type stays data-shaped so gameplay remains a genuinely optional layer (§1).
    /// </remarks>
    public sealed class CardDefinition
    {
        /// <summary>Declares one printing.</summary>
        /// <param name="id">Globally unique across the catalogue. Must be initialised.</param>
        /// <param name="name">The display name. Never used for identity.</param>
        /// <param name="set">The set this printing belongs to — membership is 1:1 (§2.1).</param>
        /// <param name="rarity">
        /// The rarity <i>label</i>. Ordering comes from the catalogue's ladder; pull probability
        /// comes from pack slots (§2.5).
        /// </param>
        /// <param name="variant">The finish or treatment, if this printing is a variant (§2.2).</param>
        /// <param name="abstractCard">Optional grouping key shared with other printings of the same card (§2.3).</param>
        /// <param name="tags">Arbitrary tags for cycles, subsets, and chase groupings.</param>
        /// <param name="previousIds">Ids this printing was formerly known by (§3.4).</param>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/>, <paramref name="set"/>, <paramref name="rarity"/>,
        /// <paramref name="variant"/>, <paramref name="abstractCard"/>, or an entry of
        /// <paramref name="tags"/> or <paramref name="previousIds"/> is default-constructed.
        /// </exception>
        /// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
        public CardDefinition(
            CardId id,
            string name,
            SetId set,
            Rarity rarity,
            VariantDescriptor? variant = null,
            AbstractCardId? abstractCard = null,
            IReadOnlyList<Tag>? tags = null,
            IReadOnlyList<CardId>? previousIds = null)
            : this(id, name, set, rarity, variant, abstractCard, tags, previousIds, printRun: null)
        {
        }

        /// <summary>Declares one printing whose copies are told apart.</summary>
        /// <param name="id">Globally unique across the catalogue. Must be initialised.</param>
        /// <param name="name">The display name. Never used for identity.</param>
        /// <param name="set">The set this printing belongs to.</param>
        /// <param name="rarity">The rarity <i>label</i>.</param>
        /// <param name="printRun">How many copies exist, if there is a limit (§2.4).</param>
        /// <param name="variant">The finish or treatment, if this printing is a variant (§2.2).</param>
        /// <param name="abstractCard">Optional grouping key shared with other printings of the same card (§2.3).</param>
        /// <param name="tags">Arbitrary tags for cycles, subsets, and chase groupings.</param>
        /// <param name="previousIds">Ids this printing was formerly known by (§3.4).</param>
        /// <exception cref="ArgumentException">
        /// <paramref name="printRun"/> or any other typed value is default-constructed.
        /// </exception>
        /// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
        public CardDefinition(
            CardId id,
            string name,
            SetId set,
            Rarity rarity,
            PrintRun printRun,
            VariantDescriptor? variant = null,
            AbstractCardId? abstractCard = null,
            IReadOnlyList<Tag>? tags = null,
            IReadOnlyList<CardId>? previousIds = null)
            : this(id, name, set, rarity, variant, abstractCard, tags, previousIds, (PrintRun?)printRun)
        {
        }

        private CardDefinition(
            CardId id,
            string name,
            SetId set,
            Rarity rarity,
            VariantDescriptor? variant,
            AbstractCardId? abstractCard,
            IReadOnlyList<Tag>? tags,
            IReadOnlyList<CardId>? previousIds,
            PrintRun? printRun)
        {
            if (!id.HasValue)
            {
                throw new ArgumentException("Card id must be initialised.", nameof(id));
            }

            if (!set.HasValue)
            {
                throw new ArgumentException("Set id must be initialised.", nameof(set));
            }

            if (!rarity.HasValue)
            {
                throw new ArgumentException("Rarity must be initialised.", nameof(rarity));
            }

            // Null means "none". A default-constructed value is not another way to say it.
            if (variant is { HasValue: false })
            {
                throw new ArgumentException("Variant descriptor must be initialised.", nameof(variant));
            }

            if (abstractCard is { HasValue: false })
            {
                throw new ArgumentException("Abstract card id must be initialised.", nameof(abstractCard));
            }

            if (printRun is { HasValue: false })
            {
                throw new ArgumentException("Print run must be initialised.", nameof(printRun));
            }

            if (tags is not null)
            {
                for (var i = 0; i < tags.Count; i++)
                {
                    if (!tags[i].HasValue)
                    {
                        throw new ArgumentException("Tags must be initialised.", nameof(tags));
                    }
                }
            }

            if (previousIds is not null)
            {
                for (var i = 0; i < previousIds.Count; i++)
                {
                    if (!previousIds[i].HasValue)
                    {
                        throw new ArgumentException("Previous ids must be initialised.", nameof(previousIds));
                    }
                }
            }

            Id = id;
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Set = set;
            Rarity = rarity;
            Variant = variant;
            AbstractCard = abstractCard;
            Tags = tags ?? Array.Empty<Tag>();
            PreviousIds = previousIds ?? Array.Empty<CardId>();
            PrintRun = printRun;
        }

        /// <summary>This printing's id, unique across the catalogue.</summary>
        public CardId Id { get; }

        /// <summary>The display name. Several printings of one card share it.</summary>
        public string Name { get; }

        /// <summary>The set this printing belongs to. Membership is 1:1.</summary>
        public SetId Set { get; }

        /// <summary>The rarity label. Ordering comes from the catalogue's ladder, not from here.</summary>
        public Rarity Rarity { get; }

        /// <summary>The finish or treatment, if this printing is a variant.</summary>
        public VariantDescriptor? Variant { get; }

        /// <summary>Optional grouping key shared with other printings of the same abstract card.</summary>
        public AbstractCardId? AbstractCard { get; }

        /// <summary>Arbitrary tags for cycles, subsets, promos, and chase groupings.</summary>
        public IReadOnlyList<Tag> Tags { get; }

        /// <summary>
        /// Ids this printing was formerly known by, flat and without chains (ARCHITECTURE.md §3.4).
        /// </summary>
        public IReadOnlyList<CardId> PreviousIds { get; }

        /// <summary>
        /// Whether copies are told apart, and how many exist. Null for an ordinary card, where one
        /// copy is as good as another (ARCHITECTURE.md §2.4).
        /// </summary>
        public PrintRun? PrintRun { get; }

        /// <summary>Renders the printing as <c>Name (id)</c>.</summary>
        /// <returns>Text such as <c>Ember Moth (emberfall-001)</c>.</returns>
        public override string ToString() => $"{Name} ({Id})";
    }
}
