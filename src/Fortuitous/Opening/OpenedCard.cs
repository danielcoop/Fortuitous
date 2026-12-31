using System;
using Fortuitous.Cards;

namespace Fortuitous.Opening
{
    /// <summary>
    /// One card from an opening, and how it was obtained (ARCHITECTURE.md §4.3).
    /// </summary>
    /// <remarks>
    /// Use it to stage a reveal, for analytics, or to answer "why did I get this?". Core has no
    /// opinion on the order cards are revealed in.
    /// <para>
    /// Every mechanic that can change what a slot gives is reported here: the upgrade, whether a
    /// roll or a pity rule caused it, and duplicate protection. A card with none of these was an
    /// ordinary weighted draw from the slot's own pool.
    /// </para>
    /// </remarks>
    public sealed class OpenedCard
    {
        /// <remarks>
        /// <b>Internal</b>, because a hand-built one would describe an opening that never happened.
        /// A test that needs a particular result can produce a real one with the scripted sources
        /// in <c>Fortuitous.Scenarios</c>. This could be made public later, but not withdrawn once
        /// it was (ARCHITECTURE.md §11.1).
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

        /// <summary>
        /// The pool the card was drawn from, which is the upgrade pool when an upgrade fired.
        /// </summary>
        public string PoolName { get; }

        /// <summary>True when this slot's upgrade rule fired, however it fired.</summary>
        public bool WasUpgraded => UpgradeSource != UpgradeSource.None;

        /// <summary>Whether the upgrade came from the roll or from bad-luck protection.</summary>
        /// <remarks>
        /// It describes the tier in <see cref="UpgradeTier"/>, which is the one that produced this
        /// card. The lower tiers of a chain also fired, and may have done so for a different
        /// reason.
        /// </remarks>
        public UpgradeSource UpgradeSource { get; }

        /// <summary>
        /// How far up the slot's upgrade chain this card came from: 0 for none, 1 for the slot's
        /// own upgrade, 2 for the tier nested in that, and so on (ARCHITECTURE.md §4.3).
        /// </summary>
        /// <remarks>
        /// Use it to tell a mythic pull from a secret one without knowing the pool names.
        /// <para>
        /// For a slot with a single upgrade it is 1 when the upgrade fires and 0 when it does not,
        /// the same as <see cref="WasUpgraded"/>.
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
            // The tier is named only from the second one up, where it adds something.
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
