using System;

namespace Fortuitous.Packs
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
        /// <summary>Declares one slot, its pool, and an optional upgrade rule.</summary>
        /// <param name="name">The slot's name, as it appears in provenance.</param>
        /// <param name="pool">The pool drawn from when no upgrade fires.</param>
        /// <param name="upgrade">The optional upgrade rule. Null for an ordinary slot.</param>
        /// <exception cref="ArgumentNullException"><paramref name="name"/> or <paramref name="pool"/> is null.</exception>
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

        /// <summary>The optional upgrade/replacement rule — the first tier of its chain.</summary>
        /// <remarks>
        /// An upgrade may carry an upgrade of its own (<see cref="SlotUpgrade.Upgrade"/>), so a
        /// slot can be several tiers deep. This property is the tier attempted first; the ones
        /// above it are reached only when it fires.
        /// </remarks>
        public SlotUpgrade? Upgrade { get; }

        /// <summary>Returns <see cref="Name"/>.</summary>
        /// <returns>The slot's name.</returns>
        public override string ToString() => Name;
    }
}
