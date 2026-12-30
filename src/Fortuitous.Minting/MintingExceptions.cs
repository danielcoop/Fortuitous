using Fortuitous.Cards;

namespace Fortuitous.Minting;

/// <summary>
/// An opening held a limited card with too few numbers left. Roll the transaction back.
/// </summary>
/// <remarks>
/// An opening does not know what is sold out, so this is ordinary once a run is nearly gone. Open
/// again with a new seed. Limit how often: a pool holding nothing but sold-out cards is refused
/// every time.
/// </remarks>
public sealed class PrintRunSoldOutException : Exception
{
    internal PrintRunSoldOutException(CardId card, uint size)
        : base($"Card '{card}' is limited to {size}, and there are not enough left for this opening. Roll back, then open again with a new seed.")
    {
        Card = card;
        RunSize = size;
    }

    /// <summary>The card that ran out.</summary>
    public CardId Card { get; }

    /// <summary>How many copies of it can ever exist.</summary>
    public uint RunSize { get; }
}

/// <summary>
/// This opening id has been used before. Roll the transaction back, or its cards are granted twice.
/// </summary>
/// <remarks>
/// Usually a request that was sent again after its answer was lost.
/// <see cref="Minter.FindOpeningAsync"/> returns the numbers the first one was given.
/// </remarks>
public sealed class OpeningAlreadyMintedException : Exception
{
    internal OpeningAlreadyMintedException(string openingId, Exception innerException)
        : base($"Opening '{openingId}' has already been numbered. Roll back so its cards are not granted twice.", innerException)
    {
        OpeningId = openingId;
    }

    /// <summary>The id that was used before.</summary>
    public string OpeningId { get; }
}

/// <summary>
/// The database cancelled this transaction to let another through. Roll back and start again.
/// </summary>
public sealed class MintingConflictException : Exception
{
    internal MintingConflictException(string openingId, Exception innerException)
        : base($"The database cancelled opening '{openingId}' to let another through. Roll back, then try again.", innerException)
    {
        OpeningId = openingId;
    }

    /// <summary>The opening that was not numbered. Its id can be used again.</summary>
    public string OpeningId { get; }
}
