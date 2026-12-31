namespace Fortuitous.Opening
{
    /// <summary>
    /// The kinds of duplicate protection (ARCHITECTURE.md §4.2).
    /// </summary>
    public enum DuplicateProtectionMode
    {
        /// <summary>Duplicates are not treated specially.</summary>
        None = 0,

        /// <summary>Owned printings are removed from the pool while anything new remains.</summary>
        ExcludeOwned = 1,

        /// <summary>
        /// Unowned printings are given more weight, and duplicates are still possible.
        /// </summary>
        PreferNew = 2,
    }
}
