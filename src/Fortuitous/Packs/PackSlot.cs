using System;

namespace Fortuitous.Packs
{
    /// <summary>
    /// One position in a pack. Slots are independent of one another (ARCHITECTURE.md §4.1).
    /// </summary>
    /// <remarks>
    /// Rules between slots, such as "never two mythics", are deliberately left out. They can fail,
    /// and retrying skews the authored weights.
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

        /// <summary>The optional upgrade rule, which is the first tier of its chain.</summary>
        /// <remarks>
        /// An upgrade may carry an upgrade of its own (<see cref="SlotUpgrade.Upgrade"/>), so a
        /// slot can have several tiers. This one is attempted first, and the ones above it only
        /// when it fires.
        /// </remarks>
        public SlotUpgrade? Upgrade { get; }

        /// <summary>Returns <see cref="Name"/>.</summary>
        /// <returns>The slot's name.</returns>
        public override string ToString() => Name;
    }
}
