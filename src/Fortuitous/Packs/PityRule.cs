using System;

namespace Fortuitous.Packs
{
    /// <summary>
    /// Bad-luck protection for a slot upgrade: guarantee the upgrade once it has missed too
    /// often in a row (ARCHITECTURE.md §4.2).
    /// </summary>
    /// <remarks>
    /// The rule is authored on the pack, because it is part of what the product promises. The
    /// <b>counter</b> is not: it lives in the caller's storage and arrives on
    /// <see cref="Fortuitous.Opening.OpeningContext"/>, so opening stays a pure function. Each opening reports the
    /// updated counters on <see cref="Fortuitous.Opening.OpeningResult.UpdatedPityCounters"/> — persist those and
    /// hand them back next time.
    /// <para>
    /// Counters are addressed by <see cref="CounterKey"/> rather than by slot, because a pack
    /// can hold several slots sharing one guarantee, and because the counter outlives any
    /// particular pack definition in the caller's storage.
    /// </para>
    /// <para>
    /// <b>Pity consumes no random draws.</b> The upgrade roll happens either way and is simply
    /// overridden, which keeps the draw order in §5.3 rule 4 unchanged.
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
        /// The counter this rule reads and advances, addressed by name rather than by slot.
        /// </summary>
        /// <remarks>
        /// Any text on purpose, so several slots and several products can deliberately share
        /// one guarantee, and so a counter can outlive the pack definition in a caller's storage.
        /// The cost is a silent failure mode — a key that does not match what was persisted reads
        /// as zero misses forever — which is what
        /// <see cref="PackDefinition.PityCounterKeys"/> exists to make checkable.
        /// </remarks>
        public PityCounterKey CounterKey { get; }

        /// <summary>The consecutive attempt on which the upgrade is forced.</summary>
        public uint Threshold { get; }

        /// <summary>Renders the rule for diagnostics.</summary>
        /// <returns>Text such as <c>pity 'mythic' at 12</c>.</returns>
        public override string ToString() => $"pity '{CounterKey}' at {Threshold}";
    }
}
