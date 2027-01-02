using System.Globalization;
using Fortuitous.Cards;

namespace Fortuitous.Trading
{
    /// <summary>One line of a trade: some copies of a card, or one numbered copy.</summary>
    public sealed class TradeItem
    {
        internal TradeItem(string playerId, CardId card, int count, uint? number)
        {
            PlayerId = playerId;
            Card = card;
            Count = count;
            Number = number;
        }

        /// <summary>The player who gives it.</summary>
        public string PlayerId { get; }

        /// <summary>The printing.</summary>
        public CardId Card { get; }

        /// <summary>How many copies. Always one when there is a <see cref="Number"/>.</summary>
        public int Count { get; }

        /// <summary>Which copy, or null for ordinary ones, which have no number.</summary>
        public uint? Number { get; }

        /// <summary>Renders the line for diagnostics.</summary>
        /// <returns>Text such as <c>2 x ember-001</c> or <c>ember-003 #47</c>.</returns>
        public override string ToString() => Number is { } number
            ? Card + " #" + number.ToString(CultureInfo.InvariantCulture)
            : Count.ToString(CultureInfo.InvariantCulture) + " x " + Card;
    }
}
