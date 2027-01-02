using System.Globalization;
using Fortuitous.Cards;

namespace Fortuitous.Minting
{
    /// <summary>One numbered copy of a card, such as <c>#47 of 500</c>.</summary>
    public sealed class MintedCopy
    {
        /// <summary>
        /// Describes a copy that has already been issued, for reading one back from a save. New ones
        /// come from <see cref="CopyLedger.Mint"/>.
        /// </summary>
        /// <param name="card">The printing.</param>
        /// <param name="number">Its number, from 1.</param>
        /// <param name="runSize">How many can ever exist, or null when there is no limit.</param>
        /// <param name="playerId">The player who has it.</param>
        /// <param name="openingId">The opening it came from.</param>
        /// <param name="position">Which card of that opening it was, from zero.</param>
        /// <exception cref="ArgumentException">The card or an id is blank.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// The number is zero or past the run size, or the position is negative.
        /// </exception>
        public MintedCopy(CardId card, uint number, uint? runSize, string playerId, string openingId, int position)
        {
            Require.Id(card.Value, "Card id", nameof(card));
            Require.Id(playerId, "Player id", nameof(playerId));
            Require.Id(openingId, "Opening id", nameof(openingId));

            if (number == 0 || number > runSize)
            {
                throw new ArgumentOutOfRangeException(nameof(number), number, "A copy's number runs from 1 to the size of its print run.");
            }

            if (position < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(position), position, "A position counts from zero.");
            }

            Card = card;
            Number = number;
            RunSize = runSize;
            PlayerId = playerId;
            OpeningId = openingId;
            Position = position;
        }

        /// <summary>The printing this is a copy of.</summary>
        public CardId Card { get; }

        /// <summary>The copy's number, from 1. No other copy of this printing has it.</summary>
        public uint Number { get; }

        /// <summary>How many copies can ever exist, or null for <see cref="PrintRun.Unlimited"/>.</summary>
        public uint? RunSize { get; }

        /// <summary>The player who has it: the one it was issued to, until it is traded.</summary>
        public string PlayerId { get; }

        /// <summary>The opening it came from.</summary>
        public string OpeningId { get; }

        /// <summary>
        /// Which card of that opening it was, as an index into
        /// <see cref="Fortuitous.Opening.OpeningResult.Cards"/>.
        /// </summary>
        public int Position { get; }

        /// <summary>Renders the copy for people.</summary>
        /// <returns>Text such as <c>gold-001 #47 of 500</c>, or <c>gold-001 #47</c> for an unlimited run.</returns>
        public override string ToString()
        {
            var text = Card + " #" + Number.ToString(CultureInfo.InvariantCulture);
            return RunSize is { } size ? text + " of " + size.ToString(CultureInfo.InvariantCulture) : text;
        }
    }
}
