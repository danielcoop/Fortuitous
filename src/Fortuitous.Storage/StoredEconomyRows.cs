namespace Fortuitous.Storage;

// Internal, for the reason in StoredRows.cs. Consumers read these through PlayerSnapshot.Purse.

/// <summary>How much of one currency a player has. A balance of zero has no row.</summary>
internal sealed class StoredBalance
{
    public required string PlayerId { get; init; }

    public required string CurrencyId { get; init; }

    public required long Amount { get; init; }
}

/// <summary>One supply of free packs, as it stood at a moment.</summary>
internal sealed class StoredFreePacks
{
    public required string PlayerId { get; init; }

    public required string FreePackId { get; init; }

    public required long Count { get; init; }

    /// <summary>
    /// UTC, in ticks. The databases round their own time types differently, and every round would
    /// move the timer.
    /// </summary>
    public required long AsOfTicks { get; init; }
}

/// <summary>One line of a player's history. Only ever added.</summary>
internal sealed class StoredPurseChange
{
    public required string PlayerId { get; init; }

    /// <summary>
    /// The player's version once saved. Every save raises it by one, so it orders the history and no
    /// two saves can write the same line.
    /// </summary>
    public required long Version { get; init; }

    /// <summary>The order within one save.</summary>
    public required int Line { get; init; }

    public required bool IsFreePack { get; init; }

    /// <summary>A currency id, or a free pack id.</summary>
    public required string ItemId { get; init; }

    public required long Change { get; init; }

    public required long Balance { get; init; }

    public required string? Reason { get; init; }

    public required string? OpeningId { get; init; }

    public required long AtTicks { get; init; }
}
