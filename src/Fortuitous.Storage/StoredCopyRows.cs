namespace Fortuitous.Storage;

// Internal, so the tables can change shape without breaking anyone's code. Consumers read copies
// through CopyStore.

/// <summary>One numbered card, and how many of its numbers are gone.</summary>
internal sealed class StoredPrintRun
{
    /// <summary>The id the first copy was issued under, which may since have been retired.</summary>
    public required string CardId { get; init; }

    /// <summary>The run size when the first copy was issued. Null is unlimited.</summary>
    public required long? Size { get; init; }

    /// <summary>How many have been issued. Only ever goes up.</summary>
    public required long Issued { get; init; }

    /// <summary>The secret behind a shuffled order. Null is in order. Never changes once set.</summary>
    public required byte[]? ShuffleKey { get; init; }
}

/// <summary>One opening that has been saved, numbered, or both.</summary>
internal sealed class StoredOpening
{
    public required string OpeningId { get; init; }

    public required string PlayerId { get; init; }

    /// <summary>
    /// Saved with its player and not numbered yet, so numbering it is the second half of the same
    /// opening and not a repeat. False is the default a migration gives rows from before this existed,
    /// and those have all been numbered.
    /// </summary>
    public required bool AwaitsNumbers { get; init; }
}

/// <summary>One numbered copy.</summary>
internal sealed class StoredCopy
{
    public required string CardId { get; init; }

    public required long Number { get; init; }

    public required string PlayerId { get; init; }

    public required string OpeningId { get; init; }

    /// <summary>Where the card was in the opening, from zero.</summary>
    public required int Position { get; init; }
}
