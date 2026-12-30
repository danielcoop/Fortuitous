namespace Fortuitous.Storage;

/// <summary>The order in which <see cref="CopyStore"/> gives out a limited card's numbers.</summary>
public enum NumberOrder
{
    /// <summary>#1, then #2, then #3. The first players get the low numbers.</summary>
    Ascending = 0,

    /// <summary>
    /// A random order, different for each card and kept secret in the database. Each number still
    /// comes up exactly once. Cards with no limit are numbered in order regardless, since there is
    /// no last number to shuffle up to.
    /// </summary>
    Shuffled = 1,
}
