using System;

namespace Fortuitous
{
    /// <summary>
    /// One card from an opening, together with how it was obtained (ARCHITECTURE.md §4.3).
    /// </summary>
    /// <remarks>
    /// Provenance serves reveal sequencing, analytics, audit, and "why did I get this?"
    /// debugging — without core owning any presentation. Core defines no reveal ordering.
    /// </remarks>
    public sealed class OpenedCard
    {
        public OpenedCard(CardDefinition card, int slotIndex, string slotName, string poolName, bool wasUpgraded)
        {
            Card = card ?? throw new ArgumentNullException(nameof(card));
            SlotIndex = slotIndex;
            SlotName = slotName ?? throw new ArgumentNullException(nameof(slotName));
            PoolName = poolName ?? throw new ArgumentNullException(nameof(poolName));
            WasUpgraded = wasUpgraded;
        }

        public CardDefinition Card { get; }

        /// <summary>Zero-based position of the slot that produced this card.</summary>
        public int SlotIndex { get; }

        public string SlotName { get; }

        /// <summary>The pool actually drawn from — the upgrade pool when an upgrade fired.</summary>
        public string PoolName { get; }

        /// <summary>True when this slot's upgrade rule fired.</summary>
        public bool WasUpgraded { get; }

        public override string ToString()
        {
            return WasUpgraded
                ? $"{Card.Id} from '{SlotName}' (upgraded, pool '{PoolName}')"
                : $"{Card.Id} from '{SlotName}' (pool '{PoolName}')";
        }
    }
}
