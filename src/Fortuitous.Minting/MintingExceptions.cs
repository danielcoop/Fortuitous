using System;
using Fortuitous.Cards;

namespace Fortuitous.Minting
{
    /// <summary>
    /// An opening held a limited card with too few numbers left, so none of it was numbered.
    /// </summary>
    /// <remarks>
    /// An opening does not know what is sold out, so this is ordinary once a run is nearly gone. Drop
    /// the opening and open again with a new seed. Limit how often: a pool holding nothing but
    /// sold-out cards is refused every time.
    /// </remarks>
    public sealed class PrintRunSoldOutException : Exception
    {
        /// <summary>Reports a card that ran out.</summary>
        /// <param name="card">The card.</param>
        /// <param name="runSize">How many copies of it can ever exist.</param>
        public PrintRunSoldOutException(CardId card, uint runSize)
            : base($"Card '{card}' is limited to {runSize}, and there are not enough left for this opening. Undo it, then open again with a new seed.")
        {
            Card = card;
            RunSize = runSize;
        }

        /// <summary>The card that ran out.</summary>
        public CardId Card { get; }

        /// <summary>How many copies of it can ever exist.</summary>
        public uint RunSize { get; }
    }

    /// <summary>
    /// This opening id has been used before. Undo the opening, or its cards are granted twice.
    /// </summary>
    /// <remarks>
    /// Usually a request that was sent again after its answer was lost. Look the opening up to find
    /// the numbers the first one was given.
    /// </remarks>
    public sealed class OpeningAlreadyMintedException : Exception
    {
        /// <summary>Reports an opening id that was used before.</summary>
        /// <param name="openingId">The id.</param>
        /// <param name="innerException">What revealed it, if anything did.</param>
        public OpeningAlreadyMintedException(string openingId, Exception? innerException = null)
            : base($"Opening '{openingId}' has already been numbered. Undo it so its cards are not granted twice.", innerException)
        {
            OpeningId = openingId;
        }

        /// <summary>The id that was used before.</summary>
        public string OpeningId { get; }
    }
}
