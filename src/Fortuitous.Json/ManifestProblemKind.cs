namespace Fortuitous.Json
{
    /// <summary>The kinds of change that <see cref="ContentManifest.Compare"/> reports.</summary>
    public enum ManifestProblemKind
    {
        /// <summary>A released id, or a previous id, no longer finds any card.</summary>
        LostId = 0,

        /// <summary>A released id now finds a card with a different set, name or variant.</summary>
        ChangedCard = 1,

        /// <summary>An id that was retired is in use again, for a different card.</summary>
        ReusedRetiredId = 2,
    }
}
