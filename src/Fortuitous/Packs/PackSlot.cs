using System;

namespace Fortuitous
{
    /// <summary>
    /// One position in a pack. Slots are independent of one another (ARCHITECTURE.md §4.1).
    /// </summary>
    /// <remarks>
    /// Cross-slot constraints ("no duplicates in a pack", "never two mythics") are deliberately
    /// excluded: they turn generation into constraint satisfaction, which can fail and retry,
    /// and whose rejection sampling skews the weights the author declared.
    /// </remarks>
    public sealed class PackSlot
    {
        public PackSlot(string name, CardPool pool, SlotUpgrade? upgrade = null)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Pool = pool ?? throw new ArgumentNullException(nameof(pool));
            Upgrade = upgrade;
        }

        /// <summary>Names the slot in provenance, so a result can say where a card came from.</summary>
        public string Name { get; }

        /// <summary>The pool drawn from when no upgrade fires.</summary>
        public CardPool Pool { get; }

        /// <summary>The optional upgrade/replacement rule.</summary>
        public SlotUpgrade? Upgrade { get; }

        public override string ToString() => Name;
    }
}
