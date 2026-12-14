using System;
using Fortuitous.Cards;

namespace Fortuitous.Opening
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
            DuplicateProtectionOutcome duplicateProtection = DuplicateProtectionOutcome.NotApplied,
            int upgradeTier = 0)
        {
            Card = card ?? throw new ArgumentNullException(nameof(card));
            SlotIndex = slotIndex;
            SlotName = slotName ?? throw new ArgumentNullException(nameof(slotName));
            PoolName = poolName ?? throw new ArgumentNullException(nameof(poolName));
            UpgradeSource = upgradeSource;
            DuplicateProtection = duplicateProtection;
            UpgradeTier = upgradeTier;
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
        /// <remarks>
        /// It describes the <b>tier named by <see cref="UpgradeTier"/></b> — the one that
        /// actually produced this card. In a chain, a lower tier may have fired on its roll and
        /// the one above it on pity, or the reverse; what a player is asking when they ask this
        /// question is why they got <i>this</i> card, and the answer is what the last tier did.
        /// The lower tiers fired by definition, or the chain would not have reached this one.
        /// </remarks>
        public UpgradeSource UpgradeSource { get; }

        /// <summary>
        /// How far up the slot's upgrade chain this card came from: 0 for none, 1 for the slot's
        /// own upgrade, 2 for the tier nested in that, and so on (ARCHITECTURE.md §4.3).
        /// </summary>
        /// <remarks>
        /// <see cref="PoolName"/> already distinguishes the tiers, since each is its own pool,
        /// but only by name — a product reading provenance for analytics would have to know its
        /// own pool names to tell a mythic pull from a secret one. This says it structurally.
        /// <para>
        /// A slot with a single upgrade reports 1 when it fires and 0 when it does not, which is
        /// exactly <see cref="WasUpgraded"/>; the value only carries new information for a slot
        /// authored with more than one tier.
        /// </para>
        /// </remarks>
        public int UpgradeTier { get; }

        /// <summary>What duplicate protection did to this draw, if anything.</summary>
        public DuplicateProtectionOutcome DuplicateProtection { get; }

        /// <summary>Renders the card with everything that shaped its draw.</summary>
        /// <returns>
        /// Text such as <c>emberfall-020 from 'rare' (upgraded by pity, pool 'mythics')</c>.
        /// </returns>
        public override string ToString()
        {
            // The tier is named only past the first, so a single-upgrade slot reads exactly as
            // it always has and the extra word appears only where it says something.
            var tier = UpgradeTier > 1 ? $" to tier {UpgradeTier}" : string.Empty;

            var origin = UpgradeSource switch
            {
                UpgradeSource.Roll => $" (upgraded{tier}, pool '{PoolName}')",
                UpgradeSource.Pity => $" (upgraded{tier} by pity, pool '{PoolName}')",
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
