using Fortuitous.Collections;
using Fortuitous.Minting;

namespace Fortuitous.Trading
{
    /// <summary>What two players have agreed to give each other.</summary>
    /// <remarks>
    /// Immutable, and only a description: nothing moves until <c>TradeStore</c>, in
    /// <c>Fortuitous.Storage</c>, carries it out. It is not an offer waiting for an answer either.
    /// Your game keeps those, and decides who may accept one.
    /// </remarks>
    public sealed class Trade
    {
        private readonly TradeItem[] _items;

        internal Trade(string firstPlayerId, string secondPlayerId, TradeItem[] items)
        {
            FirstPlayerId = firstPlayerId;
            SecondPlayerId = secondPlayerId;
            _items = items;
        }

        /// <summary>One of the two players.</summary>
        public string FirstPlayerId { get; }

        /// <summary>The other one.</summary>
        public string SecondPlayerId { get; }

        /// <summary>Everything that changes hands, by giver, then card, then number.</summary>
        public IReadOnlyList<TradeItem> Items => _items;

        /// <summary>Starts a trade between two players.</summary>
        /// <param name="firstPlayerId">Your own id for one player.</param>
        /// <param name="secondPlayerId">Your own id for the other.</param>
        /// <returns>A builder for what each of them gives.</returns>
        /// <exception cref="ArgumentException">An id is blank, or both are the same.</exception>
        public static TradeBuilder Between(string firstPlayerId, string secondPlayerId) => new TradeBuilder(firstPlayerId, secondPlayerId);

        /// <summary>Lists what one player gives. The other player receives it.</summary>
        /// <param name="playerId">One of the two players.</param>
        /// <returns>Their side of the trade. Empty when they only receive.</returns>
        /// <exception cref="ArgumentException">The player is not part of this trade.</exception>
        public IReadOnlyList<TradeItem> GivenBy(string playerId)
        {
            RequirePlayer(playerId);
            return _items.Where(item => Same(item.PlayerId, playerId)).ToArray();
        }

        /// <summary>Checks whether one player can give their side.</summary>
        /// <remarks>
        /// For showing an offer. It can only answer for what it is handed, which may be out of date, so
        /// <c>TradeStore</c> asks again when the trade is carried out.
        /// </remarks>
        /// <param name="playerId">One of the two players.</param>
        /// <param name="collection">What they own.</param>
        /// <param name="copies">
        /// The numbered copies, from <c>CopyStore</c> or a <see cref="CopyLedger"/>. Other players' are
        /// ignored. Leave it out if your game does not number cards.
        /// </param>
        /// <returns>Every reason they cannot. Empty when they can.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="collection"/> is null.</exception>
        /// <exception cref="ArgumentException">The player is not part of this trade.</exception>
        public IReadOnlyList<TradeProblem> FindProblems(string playerId, ICardCollection collection, IEnumerable<MintedCopy>? copies = null)
        {
            if (collection is null)
            {
                throw new ArgumentNullException(nameof(collection));
            }

            var given = GivenBy(playerId).GroupBy(item => item.Card).ToList();
            var owned = collection.GetOwned(given.Select(group => group.Key).ToArray());
            var held = (copies ?? Array.Empty<MintedCopy>())
                .Where(copy => Same(copy.PlayerId, playerId))
                .Select(copy => (copy.Card, copy.Number))
                .ToHashSet();
            var problems = new List<TradeProblem>();

            foreach (var group in given)
            {
                var card = group.Key;
                var count = owned.CountOf(card);

                // A copy they do not have is a problem of its own, below, and not also one too many.
                if (group.Where(item => item.Number is null || held.Contains((card, item.Number.Value))).Sum(item => (long)item.Count) > count)
                {
                    problems.Add(new TradeProblem(TradeProblemKind.NotEnoughCopies, playerId, card, null));
                }
                else if (group.Where(item => item.Number is null).Sum(item => item.Count) > count - held.Count(copy => copy.Card == card))
                {
                    // Taking one anyway would leave them more numbers than cards.
                    problems.Add(new TradeProblem(TradeProblemKind.NumberNeeded, playerId, card, null));
                }

                foreach (var item in group)
                {
                    if (item.Number is { } number && !held.Contains((card, number)))
                    {
                        problems.Add(new TradeProblem(TradeProblemKind.CopyNotHeld, playerId, card, number));
                    }
                }
            }

            return problems;
        }

        /// <summary>Renders the trade for diagnostics.</summary>
        /// <returns>Text such as <c>ada gives 2 x ember-001; ben gives ember-003 #47</c>.</returns>
        public override string ToString() => Side(FirstPlayerId) + "; " + Side(SecondPlayerId);

        private static bool Same(string left, string right) => string.Equals(left, right, StringComparison.Ordinal);

        private string Side(string playerId)
        {
            var given = GivenBy(playerId);
            return playerId + " gives " + (given.Count == 0 ? "nothing" : string.Join(", ", given));
        }

        private void RequirePlayer(string playerId)
        {
            if (!Same(playerId, FirstPlayerId) && !Same(playerId, SecondPlayerId))
            {
                throw new ArgumentException($"Player '{playerId}' is not part of this trade.", nameof(playerId));
            }
        }
    }
}
