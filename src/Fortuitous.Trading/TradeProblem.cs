using System.Globalization;
using Fortuitous.Cards;

namespace Fortuitous.Trading
{
    /// <summary>Why a player cannot give one of the cards in a trade.</summary>
    public enum TradeProblemKind
    {
        /// <summary>They have fewer copies than the trade gives away.</summary>
        NotEnoughCopies = 0,

        /// <summary>
        /// The copies they have are numbered, and the trade does not say which one. Name it with
        /// <see cref="TradeBuilder.GivesCopy"/>.
        /// </summary>
        NumberNeeded = 1,

        /// <summary>The trade names a numbered copy that they do not have.</summary>
        CopyNotHeld = 2,
    }

    /// <summary>One reason a trade cannot go ahead, from <see cref="Trade.FindProblems"/>.</summary>
    public sealed class TradeProblem
    {
        internal TradeProblem(TradeProblemKind kind, string playerId, CardId card, uint? number)
        {
            Kind = kind;
            PlayerId = playerId;
            Card = card;
            Number = number;
        }

        /// <summary>What is wrong.</summary>
        public TradeProblemKind Kind { get; }

        /// <summary>The player who cannot give the card.</summary>
        public string PlayerId { get; }

        /// <summary>The card.</summary>
        public CardId Card { get; }

        /// <summary>The copy, for <see cref="TradeProblemKind.CopyNotHeld"/>. Otherwise null.</summary>
        public uint? Number { get; }

        /// <summary>Says what is wrong, for a log. Players should see your own words.</summary>
        /// <returns>Text such as <c>'ada' does not have enough of 'ember-001'</c>.</returns>
        public override string ToString() => Kind switch
        {
            TradeProblemKind.NotEnoughCopies => $"'{PlayerId}' does not have enough of '{Card}'",
            TradeProblemKind.NumberNeeded => $"'{PlayerId}' has only numbered copies of '{Card}' left to give, and the trade does not say which",
            _ => $"'{PlayerId}' does not have '{Card}' #" + Number?.ToString(CultureInfo.InvariantCulture),
        };
    }
}
