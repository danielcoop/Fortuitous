namespace Fortuitous.Storage;

/// <summary>
/// Another save got in the way of this one, so nothing was saved.
/// </summary>
/// <remarks>
/// This is normal when two requests open packs for one player. Without it, both could read a pity
/// counter one short of its threshold, and both would grant the guarantee. Load the player again,
/// open again, and save again: the first opening never happened, because it was never stored. A trade
/// reads both players itself, so there you only call it again.
/// </remarks>
public sealed class PlayerConflictException : Exception
{
    internal PlayerConflictException(string playerId, Exception innerException)
        : base($"Another save got in the way of saving player '{playerId}'. Nothing was saved. Load the player and try again.", innerException)
    {
        PlayerId = playerId;
    }

    /// <summary>The player whose save was refused.</summary>
    public string PlayerId { get; }
}
