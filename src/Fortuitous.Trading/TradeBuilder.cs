using Fortuitous.Cards;

namespace Fortuitous.Trading
{
    /// <summary>Writes down what each player gives. Start one with <see cref="Trade.Between"/>.</summary>
    public sealed class TradeBuilder
    {
        private readonly string _firstPlayerId;
        private readonly string _secondPlayerId;
        private readonly Dictionary<(string PlayerId, CardId Card), int> _counts = new Dictionary<(string PlayerId, CardId Card), int>();
        private readonly HashSet<(string PlayerId, CardId Card, uint Number)> _numbers = new HashSet<(string PlayerId, CardId Card, uint Number)>();

        internal TradeBuilder(string firstPlayerId, string secondPlayerId)
        {
            RequireId(firstPlayerId, nameof(firstPlayerId));
            RequireId(secondPlayerId, nameof(secondPlayerId));

            if (string.Equals(firstPlayerId, secondPlayerId, StringComparison.Ordinal))
            {
                throw new ArgumentException("A trade needs two different players.", nameof(secondPlayerId));
            }

            _firstPlayerId = firstPlayerId;
            _secondPlayerId = secondPlayerId;
        }

        /// <summary>Adds ordinary copies of a card. Calling it again for the same card adds more.</summary>
        /// <remarks>For a copy that has a number, use <see cref="GivesCopy"/>.</remarks>
        /// <param name="playerId">The player who gives them.</param>
        /// <param name="card">The printing.</param>
        /// <param name="count">How many.</param>
        /// <returns>This builder, for chaining.</returns>
        /// <exception cref="ArgumentException">The card id is blank, or the player is not part of this trade.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is less than one.</exception>
        /// <exception cref="OverflowException">That is more copies of one card than can be counted.</exception>
        public TradeBuilder Gives(string playerId, CardId card, int count = 1)
        {
            Require(playerId, card);

            if (count < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "A player gives at least one copy.");
            }

            _counts.TryGetValue((playerId, card), out var current);
            _counts[(playerId, card)] = checked(current + count);
            return this;
        }

        /// <summary>Adds one numbered copy, such as #47 of 500.</summary>
        /// <param name="playerId">The player who gives it.</param>
        /// <param name="card">The printing.</param>
        /// <param name="number">The copy's number, from 1.</param>
        /// <returns>This builder, for chaining.</returns>
        /// <exception cref="ArgumentException">
        /// The card id is blank, the player is not part of this trade, or this copy is already in it.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="number"/> is zero.</exception>
        public TradeBuilder GivesCopy(string playerId, CardId card, uint number)
        {
            Require(playerId, card);

            if (number == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(number), number, "Numbers start at 1.");
            }

            // Whoever gives it: there is only one, so it cannot move twice.
            if (_numbers.Contains((_firstPlayerId, card, number)) || _numbers.Contains((_secondPlayerId, card, number)))
            {
                throw new ArgumentException($"Card '{card}' #{number} is already in this trade.", nameof(number));
            }

            _numbers.Add((playerId, card, number));
            return this;
        }

        /// <summary>Finishes the trade.</summary>
        /// <remarks>One side may be empty, which makes it a gift.</remarks>
        /// <returns>The trade.</returns>
        /// <exception cref="InvalidOperationException">Nobody gives anything.</exception>
        public Trade Build()
        {
            if (_counts.Count + _numbers.Count == 0)
            {
                throw new InvalidOperationException("Nobody gives anything in this trade.");
            }

            var items = _counts.Select(entry => new TradeItem(entry.Key.PlayerId, entry.Key.Card, entry.Value, null))
                .Concat(_numbers.Select(copy => new TradeItem(copy.PlayerId, copy.Card, 1, copy.Number)))
                .OrderBy(item => string.Equals(item.PlayerId, _firstPlayerId, StringComparison.Ordinal) ? 0 : 1)
                .ThenBy(item => item.Card)
                .ThenBy(item => item.Number ?? 0)
                .ToArray();

            return new Trade(_firstPlayerId, _secondPlayerId, items);
        }

        private static void RequireId(string playerId, string parameter)
        {
            if (string.IsNullOrWhiteSpace(playerId))
            {
                throw new ArgumentException("Player id is blank.", parameter);
            }
        }

        private void Require(string playerId, CardId card)
        {
            if (!string.Equals(playerId, _firstPlayerId, StringComparison.Ordinal)
                && !string.Equals(playerId, _secondPlayerId, StringComparison.Ordinal))
            {
                throw new ArgumentException($"Player '{playerId}' is not part of this trade.", nameof(playerId));
            }

            if (!card.HasValue)
            {
                throw new ArgumentException("Card id is blank.", nameof(card));
            }
        }
    }
}
