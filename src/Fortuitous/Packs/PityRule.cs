using System;

namespace Fortuitous.Packs
{
    /// <summary>
    /// Bad-luck protection for a slot upgrade: guarantee the upgrade once it has missed too often
    /// in a row (ARCHITECTURE.md §4.2).
    /// </summary>
    /// <remarks>
    /// The rule is part of the pack. The <b>counter</b> is in your storage: pass it in on
    /// <see cref="Fortuitous.Opening.OpeningContext"/>, save the updated value from
    /// <see cref="Fortuitous.Opening.OpeningResult.UpdatedPityCounters"/>, and pass that in next
    /// time.
    /// <para>
    /// A counter is named by <see cref="CounterKey"/> and not by slot, so several slots can share
    /// one guarantee.
    /// </para>
    /// <para>
    /// <b>Pity takes no random draws.</b> The upgrade roll happens either way, and pity overrides
    /// it (§5.3 rule 4).
    /// </para>
    /// </remarks>
    public sealed class PityRule
    {
        /// <param name="counterKey">Names the counter in <see cref="Fortuitous.Opening.PityCounters"/>.</param>
        /// <param name="threshold">
        /// The attempt on which the upgrade becomes guaranteed. With a threshold of 8, at most
        /// seven consecutive misses can occur before the eighth attempt forces the upgrade.
        /// </param>
        public PityRule(PityCounterKey counterKey, uint threshold)
        {
            if (!counterKey.HasValue)
            {
                throw new ArgumentException("Pity counter key must be initialised.", nameof(counterKey));
            }

            CounterKey = counterKey;

            if (threshold < 2)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(threshold),
                    "Threshold must be at least 2. A threshold of 1 guarantees every attempt — author that " +
                    "as an upgrade whose numerator equals its denominator.");
            }

            Threshold = threshold;
        }

        /// <summary>
        /// The counter this rule reads and advances.
        /// </summary>
        /// <remarks>
        /// Several slots, or several packs, can share one guarantee by using the same key. A key
        /// that does not match your storage always reads as zero misses, so check it with
        /// <see cref="PackDefinition.PityCounterKeys"/>.
        /// </remarks>
        public PityCounterKey CounterKey { get; }

        /// <summary>The consecutive attempt on which the upgrade is forced.</summary>
        public uint Threshold { get; }

        /// <summary>Renders the rule for diagnostics.</summary>
        /// <returns>Text such as <c>pity 'mythic' at 12</c>.</returns>
        public override string ToString() => $"pity '{CounterKey}' at {Threshold}";
    }
}
