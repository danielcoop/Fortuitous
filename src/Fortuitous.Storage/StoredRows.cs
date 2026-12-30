namespace Fortuitous.Storage;

// Internal, so the tables can change shape without breaking anyone's code. Consumers read a
// player through PlayerSnapshot.

/// <summary>One player, and the version that makes two overlapping saves visible.</summary>
internal sealed class StoredPlayer
{
    public required string PlayerId { get; init; }

    /// <summary>Goes up by one with every save. Zero is never stored: it means "no row yet".</summary>
    public required long Version { get; init; }
}

/// <summary>How many copies of a printing were stored under one card id.</summary>
internal sealed class StoredCard
{
    public required string PlayerId { get; init; }

    /// <summary>The id the copies were saved under, which may since have been retired.</summary>
    public required string CardId { get; init; }

    public required int Count { get; init; }
}

/// <summary>The misses standing against one pity counter. A counter at zero has no row.</summary>
internal sealed class StoredPityCounter
{
    public required string PlayerId { get; init; }

    public required string CounterKey { get; init; }

    public required long Misses { get; init; }
}
