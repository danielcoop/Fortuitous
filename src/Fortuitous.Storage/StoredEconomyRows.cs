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
