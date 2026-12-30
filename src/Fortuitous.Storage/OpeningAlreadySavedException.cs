namespace Fortuitous.Storage;

/// <summary>
/// This opening id has been saved before, so nothing was saved this time: no cards, no charge.
/// </summary>
/// <remarks>
/// Usually a request that was sent again after its answer was lost. Load the player and show them what
/// they have. If the opening held numbered cards, <see cref="CopyStore.FindOpeningAsync"/> returns them.
/// </remarks>
public sealed class OpeningAlreadySavedException : Exception
{
    internal OpeningAlreadySavedException(string openingId, Exception innerException)
        : base($"Opening '{openingId}' has already been saved. Nothing was saved this time.", innerException)
    {
        OpeningId = openingId;
    }

    /// <summary>The id that was used before.</summary>
    public string OpeningId { get; }
}
