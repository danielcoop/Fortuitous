namespace Fortuitous.Opening
{
    /// <summary>
    /// What duplicate protection did to one draw (ARCHITECTURE.md §4.3).
    /// </summary>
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
