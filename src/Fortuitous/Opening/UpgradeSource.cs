namespace Fortuitous.Opening
{
    /// <summary>
    /// Why a slot drew from its upgrade pool (ARCHITECTURE.md §4.3).
    /// </summary>
    /// <remarks>
    /// It separates "you hit the 1 in 8" from "your bad-luck protection paid out".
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
