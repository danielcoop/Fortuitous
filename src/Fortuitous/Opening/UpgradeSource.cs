namespace Fortuitous.Opening
{
    /// <summary>
    /// Why a slot drew from its upgrade pool — part of provenance (ARCHITECTURE.md §4.3).
    /// </summary>
    /// <remarks>
    /// Distinguishing a lucky roll from a guaranteed one is the difference between "you hit the
    /// 1 in 8" and "your bad-luck protection paid out", which is exactly the kind of question
    /// provenance exists to answer.
    /// </remarks>
    public enum UpgradeSource
    {
        /// <summary>The slot drew from its own pool.</summary>
        None = 0,

        /// <summary>The upgrade roll came in under the numerator.</summary>
        Roll = 1,

        /// <summary>The roll missed, and the slot's pity rule forced the upgrade anyway.</summary>
        Pity = 2,
    }
}
