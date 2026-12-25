using System;
using System.Collections.Generic;
using Fortuitous.Cards;

namespace Fortuitous.Packs
{
    /// <summary>
    /// Authors a <see cref="CardPool"/> from integer weights or from <c>1 in N</c> odds
    /// (ARCHITECTURE.md §4.4).
    /// </summary>
    /// <remarks>
    /// A pool is authored in <b>one</b> of two styles, never both:
    /// <list type="bullet">
    /// <item><description><b>Weights</b> — relative integers. Three entries weighted 4, 1, 1 draw
    /// in that proportion, and adding a fourth entry changes what every existing weight means.</description></item>
    /// <item><description><b>Odds</b> — each entry declares its own share, and the shares must
    /// total exactly one. <see cref="Rest"/> takes whatever is left over, which is how printed
    /// odds sheets read: "1 in 8 is a mythic, the rest are rares".</description></item>
    /// </list>
    /// Mixing the two is rejected, because a weight has no meaning until the total is known and
    /// an odds share fixes the total — together they would silently misprice both.
    /// <para>
    /// Odds conversion is <b>exact</b>: shares are put over their lowest common denominator, so
    /// the stored integer weights reproduce the authored odds with no rounding, and
    /// <see cref="CardPool.TryGetOdds(int, out Odds)"/> reads them back out.
    /// </para>
    /// </remarks>
    public sealed class CardPoolBuilder
    {
        private readonly List<Draft> _drafts = new List<Draft>();
        private readonly Catalogue _catalogue;
        private readonly string _name;
        private bool _withoutReplacement;

        /// <summary>Starts a pool over a validated catalogue.</summary>
        /// <param name="catalogue">The catalogue entries are resolved against.</param>
        /// <param name="name">The pool's name, as it appears in provenance.</param>
        /// <exception cref="ArgumentNullException">Either argument is null.</exception>
        public CardPoolBuilder(Catalogue catalogue, string name)
        {
            _catalogue = catalogue ?? throw new ArgumentNullException(nameof(catalogue));
            _name = name ?? throw new ArgumentNullException(nameof(name));
        }

        /// <summary>Adds one printing with a relative integer weight.</summary>
        public CardPoolBuilder Add(CardId cardId, uint weight = 1) => AddWeighted(One(Lookup(cardId)), weight);

        /// <summary>Adds one printing with a relative integer weight.</summary>
        public CardPoolBuilder Add(CardDefinition card, uint weight = 1) => AddWeighted(One(Require(card)), weight);

        /// <summary>Adds one printing with an exact share of the pool.</summary>
        public CardPoolBuilder Add(CardId cardId, Odds odds) => AddOdds(One(Lookup(cardId)), odds);

        /// <summary>Adds one printing with an exact share of the pool.</summary>
        public CardPoolBuilder Add(CardDefinition card, Odds odds) => AddOdds(One(Require(card)), odds);

        /// <summary>Adds every matching printing, each with the same relative weight.</summary>
        public CardPoolBuilder AddAll(CardFilter filter, uint weight = 1) => AddWeighted(Select(filter), weight);

        /// <summary>
        /// Adds every matching printing, sharing <paramref name="combinedOdds"/> equally between
        /// them — "1 in 8 is a mythic" over however many mythics the set has.
        /// </summary>
        public CardPoolBuilder AddAll(CardFilter filter, Odds combinedOdds) => AddOdds(Select(filter), combinedOdds);

        /// <summary>
        /// Adds whatever probability the explicit odds left over, shared equally between the
        /// matching printings that were not given a share of their own.
        /// </summary>
        /// <remarks>
        /// Printings already added by name are skipped, so <c>Rest</c> reads the way an odds
        /// sheet does: "1 in 5 is the foil, the rest are the regular printings" can pass the
        /// same filter for both lines. At most one <c>Rest</c> per pool, and only in an
        /// odds-authored pool.
        /// </remarks>
        public CardPoolBuilder Rest(CardFilter filter)
        {
            var cards = Select(filter);

            for (var i = 0; i < _drafts.Count; i++)
            {
                if (_drafts[i].IsRest)
                {
                    throw new InvalidOperationException(
                        $"Pool '{_name}' already has a remainder. Only one Rest is meaningful — a second " +
                        "would have nothing left to divide.");
                }
            }

            _drafts.Add(Draft.Remainder(cards));
            return this;
        }

        /// <summary>Converts the authored shares into integer weights and builds the pool.</summary>
        public CardPool Build()
        {
            if (_drafts.Count == 0)
            {
                throw new InvalidOperationException($"Pool '{_name}' has no entries.");
            }

            var authoredByOdds = false;
            var authoredByWeight = false;

            for (var i = 0; i < _drafts.Count; i++)
            {
                if (_drafts[i].IsWeighted)
                {
                    authoredByWeight = true;
                }
                else
                {
                    authoredByOdds = true;
                }
            }

            if (authoredByOdds && authoredByWeight)
            {
                throw new InvalidOperationException(
                    $"Pool '{_name}' mixes relative weights with exact odds. Author the whole pool one way: " +
                    "a weight only means something relative to the total, and an odds share fixes that total.");
            }

            return authoredByOdds ? BuildFromOdds() : BuildFromWeights();
        }

        /// <summary>
        /// One pack never draws the same printing from this pool twice (ARCHITECTURE.md §4.1).
        /// </summary>
        /// <remarks>
        /// What a physical booster does by construction: commons come off a print sheet that
        /// cannot place one card in a pack twice. Without this, several slots sharing a pool draw
        /// independently and a realistically sized set repeats a common in about a quarter of
        /// packs — measured at 23.2% against a real product in M5.
        /// <para>
        /// <b>This changes results for every seed drawing from this pool</b>, which is why it is
        /// opt-in rather than the default. Entries already taken are removed before the selection
        /// roll, changing the pool's total weight and therefore the bound handed to the
        /// generator. It consumes no extra draws — the draw order of CONTRIBUTING §4 is
        /// untouched.
        /// </para>
        /// <para>
        /// The pack is validated when it is built: a pool with fewer entries than the slots that
        /// can draw from it would run out, so that is an authoring error and is refused rather
        /// than degraded at runtime.
        /// </para>
        /// </remarks>
        /// <returns>This builder, for chaining.</returns>
        public CardPoolBuilder WithoutReplacement()
        {
            _withoutReplacement = true;
            return this;
        }

        private CardPool BuildFromWeights()
        {
            var entries = new List<PoolEntry>();

            for (var i = 0; i < _drafts.Count; i++)
            {
                var draft = _drafts[i];

                for (var j = 0; j < draft.Cards.Count; j++)
                {
                    entries.Add(new PoolEntry(draft.Cards[j], draft.Weight));
                }
            }

            return new CardPool(_name, entries, _withoutReplacement);
        }

        private CardPool BuildFromOdds()
        {
            // One exact share per card, in authoring order.
            var shares = new List<Rational>();
            var cards = new List<CardDefinition>();
            var restIndex = -1;
            var restCount = 0;
            var declared = Rational.Zero;
            var named = NamedCards();

            for (var i = 0; i < _drafts.Count; i++)
            {
                var draft = _drafts[i];

                if (draft.IsRest)
                {
                    restIndex = cards.Count;

                    for (var j = 0; j < draft.Cards.Count; j++)
                    {
                        // Skip anything that already carries a share of its own.
                        if (named.Contains(draft.Cards[j].Id))
                        {
                            continue;
                        }

                        cards.Add(draft.Cards[j]);
                        shares.Add(Rational.Zero);
                        restCount++;
                    }

                    if (restCount == 0)
                    {
                        throw new InvalidOperationException(
                            $"Pool '{_name}': every card the remainder matches already has odds of its own, " +
                            "so there is nothing left to give the remainder to.");
                    }

                    continue;
                }

                if (!draft.Odds.AsRational().TryDivide((ulong)draft.Cards.Count, out var share))
                {
                    throw Unrepresentable();
                }

                for (var j = 0; j < draft.Cards.Count; j++)
                {
                    cards.Add(draft.Cards[j]);
                    shares.Add(share);

                    if (!Rational.TryAdd(declared, share, out declared))
                    {
                        throw Unrepresentable();
                    }
                }
            }

            FillRemainder(shares, restIndex, restCount, declared);

            return new CardPool(_name, ToWeights(cards, shares), _withoutReplacement);
        }

        private void FillRemainder(List<Rational> shares, int restIndex, int restCount, Rational declared)
        {
            if (restIndex < 0)
            {
                var comparison = declared.CompareToOne();

                if (comparison != 0)
                {
                    throw new InvalidOperationException(
                        $"Pool '{_name}' declares odds totalling {declared}, not 1. " +
                        (comparison < 0
                            ? "Add the missing share, or call Rest(...) to give the remainder to the cards that carry it."
                            : "Reduce the declared shares — together they exceed certainty."));
                }

                return;
            }

            if (!Rational.TrySubtract(Rational.One, declared, out var remainder) || remainder.IsZero)
            {
                throw new InvalidOperationException(
                    $"Pool '{_name}' declares odds totalling {declared}, leaving nothing for Rest(...). " +
                    "Remove the remainder, or lower the declared shares.");
            }

            if (!remainder.TryDivide((ulong)restCount, out var restShare))
            {
                throw Unrepresentable();
            }

            for (var i = restIndex; i < restIndex + restCount; i++)
            {
                shares[i] = restShare;
            }
        }

        private IReadOnlyList<PoolEntry> ToWeights(List<CardDefinition> cards, List<Rational> shares)
        {
            // Put every share over one common denominator: that denominator becomes the pool's
            // total weight, and each numerator becomes an entry weight. Exact, so the authored
            // odds survive the conversion and can be read back out.
            var common = 1UL;

            for (var i = 0; i < shares.Count; i++)
            {
                if (!IntegerMath.TryLcm(common, shares[i].Denominator, out common) || common > uint.MaxValue)
                {
                    throw Unrepresentable();
                }
            }

            var entries = new List<PoolEntry>(cards.Count);

            for (var i = 0; i < cards.Count; i++)
            {
                var weight = shares[i].Numerator * (common / shares[i].Denominator);
                entries.Add(new PoolEntry(cards[i], (uint)weight));
            }

            return entries;
        }

        private InvalidOperationException Unrepresentable() =>
            new InvalidOperationException(
                $"Pool '{_name}' declares odds whose common denominator does not fit in a 32-bit weight. " +
                "Odds are converted exactly rather than rounded, so denominators with no small common " +
                "multiple cannot be represented. Round the authored odds to a coarser draw space.");

        /// <summary>
        /// The cards given an explicit share. A set, used only for membership tests — nothing
        /// is ever enumerated from it, so no unordered iteration reaches pool order (§5.3).
        /// </summary>
        private HashSet<CardId> NamedCards()
        {
            var named = new HashSet<CardId>();

            for (var i = 0; i < _drafts.Count; i++)
            {
                var draft = _drafts[i];

                if (draft.IsRest)
                {
                    continue;
                }

                for (var j = 0; j < draft.Cards.Count; j++)
                {
                    named.Add(draft.Cards[j].Id);
                }
            }

            return named;
        }

        private CardPoolBuilder AddWeighted(IReadOnlyList<CardDefinition> cards, uint weight)
        {
            if (weight == 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(weight),
                    "Weight must be greater than zero. Omit the card instead of giving it a zero weight.");
            }

            _drafts.Add(Draft.Weighted(cards, weight));
            return this;
        }

        private CardPoolBuilder AddOdds(IReadOnlyList<CardDefinition> cards, Odds odds)
        {
            if (!odds.HasValue)
            {
                throw new ArgumentException("Odds must be initialised.", nameof(odds));
            }

            _drafts.Add(Draft.Shared(cards, odds));
            return this;
        }

        private IReadOnlyList<CardDefinition> Select(CardFilter filter)
        {
            if (filter is null)
            {
                throw new ArgumentNullException(nameof(filter));
            }

            // Before the empty check, because naming the misspelt value is the more useful report.
            var unknown = filter.DescribeUnknownName(_catalogue);

            if (unknown is not null)
            {
                throw new ArgumentException($"Pool '{_name}': the filter names {unknown}.", nameof(filter));
            }

            var matched = filter.SelectFrom(_catalogue);

            if (matched.Count == 0)
            {
                throw new ArgumentException(
                    $"Pool '{_name}': no cards in the catalogue match {filter}.",
                    nameof(filter));
            }

            return matched;
        }

        private CardDefinition Lookup(CardId cardId)
        {
            if (!_catalogue.TryGetCard(cardId, out var card))
            {
                throw new ArgumentException($"Pool '{_name}' references unknown card '{cardId}'.", nameof(cardId));
            }

            return card;
        }

        private static CardDefinition Require(CardDefinition card) =>
            card ?? throw new ArgumentNullException(nameof(card));

        private static IReadOnlyList<CardDefinition> One(CardDefinition card) => new[] { card };

        private readonly struct Draft
        {
            private Draft(IReadOnlyList<CardDefinition> cards, uint weight, Odds odds, bool isRest)
            {
                Cards = cards;
                Weight = weight;
                Odds = odds;
                IsRest = isRest;
            }

            internal IReadOnlyList<CardDefinition> Cards { get; }

            internal uint Weight { get; }

            internal Odds Odds { get; }

            internal bool IsRest { get; }

            internal bool IsWeighted => Weight != 0;

            internal static Draft Weighted(IReadOnlyList<CardDefinition> cards, uint weight) =>
                new Draft(cards, weight, default, false);

            internal static Draft Shared(IReadOnlyList<CardDefinition> cards, Odds odds) =>
                new Draft(cards, 0, odds, false);

            internal static Draft Remainder(IReadOnlyList<CardDefinition> cards) =>
                new Draft(cards, 0, default, true);
        }
    }
}
