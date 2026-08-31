using System;

namespace Fortuitous
{
    /// <summary>
    /// One card from an opening, together with how it was obtained (ARCHITECTURE.md §4.3).
    /// </summary>
    /// <remarks>
    /// Provenance serves reveal sequencing, analytics, audit, and "why did I get this?"
    /// debugging — without core owning any presentation. Core defines no reveal ordering.
    /// <para>
    /// Every mechanic that can change what a slot produces reports itself here: the upgrade
    /// (and whether a roll or a pity rule caused it) and duplicate protection. A card that
    /// arrives with no marks was an ordinary weighted draw from the slot's own pool.
    /// </para>
    /// </remarks>
    public sealed class OpenedCard
    {
        /// <remarks>
        /// <b>Internal.</b> Provenance describes what an opening actually did, so a hand-built
        /// one would be a claim about an opening that never happened. Tests that need a result
        /// with a known shape produce a real one through <c>Fortuitous.Scenarios</c>'s scripted
        /// sources, which is cheaper than fabricating this and cannot drift from the engine.
        /// Widening this later is additive; narrowing it would not be (ARCHITECTURE.md §11.1).
        /// </remarks>
        internal OpenedCard(
            CardDefinition card,
            int slotIndex,
            string slotName,
            string poolName,
            UpgradeSource upgradeSource = UpgradeSource.None,
            DuplicateProtectionOutcome duplicateProtection = DuplicateProtectionOutcome.NotApplied)
        {
            Card = card ?? throw new ArgumentNullException(nameof(card));
            SlotIndex = slotIndex;
            SlotName = slotName ?? throw new ArgumentNullException(nameof(slotName));
            PoolName = poolName ?? throw new ArgumentNullException(nameof(poolName));
            UpgradeSource = upgradeSource;
            DuplicateProtection = duplicateProtection;
        }

        /// <summary>The printing drawn.</summary>
        public CardDefinition Card { get; }

        /// <summary>Zero-based position of the slot that produced this card.</summary>
        public int SlotIndex { get; }

        /// <summary>The name of the slot that produced this card.</summary>
        public string SlotName { get; }

        /// <summary>The pool actually drawn from — the upgrade pool when an upgrade fired.</summary>
        public string PoolName { get; }

        /// <summary>True when this slot's upgrade rule fired, however it fired.</summary>
        public bool WasUpgraded => UpgradeSource != UpgradeSource.None;

        /// <summary>Whether the upgrade came from the roll or from bad-luck protection.</summary>
        public UpgradeSource UpgradeSource { get; }

        /// <summary>What duplicate protection did to this draw, if anything.</summary>
        public DuplicateProtectionOutcome DuplicateProtection { get; }

        /// <summary>Renders the card with everything that shaped its draw.</summary>
        /// <returns>
        /// Text such as <c>emberfall-020 from 'rare' (upgraded by pity, pool 'mythics')</c>.
        /// </returns>
        public override string ToString()
        {
            var origin = UpgradeSource switch
            {
                UpgradeSource.Roll => $" (upgraded, pool '{PoolName}')",
                UpgradeSource.Pity => $" (upgraded by pity, pool '{PoolName}')",
                _ => $" (pool '{PoolName}')",
            };

            var duplicates = DuplicateProtection switch
            {
                DuplicateProtectionOutcome.Applied => ", duplicate protection applied",
                DuplicateProtectionOutcome.Exhausted => ", duplicate protection exhausted",
                _ => string.Empty,
            };

            return $"{Card.Id} from '{SlotName}'{origin}{duplicates}";
        }
    }
}
