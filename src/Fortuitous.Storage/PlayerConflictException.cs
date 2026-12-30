namespace Fortuitous.Storage;

/// <summary>
/// The player was saved by something else after this snapshot was loaded, so nothing was saved.
/// </summary>
/// <remarks>
/// Two requests opening packs for one player is ordinary, and without this both would read a pity
/// counter one short of its threshold and both would grant the guarantee. Load the player again,
/// open again, and save again: the first opening never happened, because it was never stored.
/// </remarks>
public sealed class PlayerConflictException : Exception
{
    internal PlayerConflictException(string playerId, Exception innerException)
        : base($"Player '{playerId}' was changed by another save. Nothing was saved. Load the player and open again.", innerException)
    {
        PlayerId = playerId;
    }

    /// <summary>The player whose save was refused.</summary>
    public string PlayerId { get; }
}
