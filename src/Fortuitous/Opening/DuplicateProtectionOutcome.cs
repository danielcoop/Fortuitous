namespace Fortuitous.Opening
{
    /// <summary>
    /// What duplicate protection actually did to one draw — part of provenance
    /// (ARCHITECTURE.md §4.3).
    /// </summary>
    /// <remarks>
    /// The three states answer "why did I get this?" precisely: nothing to do, the pool was
    /// reshaped, or the player already owns everything the slot could offer.
    /// </remarks>
    public enum DuplicateProtectionOutcome
    {
        /// <summary>
        /// No policy was in force, or none of the slot's candidates would have been a duplicate, so
        /// the authored pool was already the right one.
        /// </summary>
        NotApplied = 0,

        /// <summary>The pool was reshaped before the draw.</summary>
        Applied = 1,

        /// <summary>
        /// Every candidate was already owned, so the authored pool was drawn from unchanged and
        /// a duplicate was unavoidable.
        /// </summary>
        Exhausted = 2,
    }
}
