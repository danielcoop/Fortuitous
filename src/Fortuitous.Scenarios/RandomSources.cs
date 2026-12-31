using System;
using Fortuitous.Randomness;

namespace Fortuitous.Scenarios
{
    /// <summary>
    /// Random sources that force a consistent extreme outcome, for tests that need a mechanic to
    /// fire, or not to, and do not mind which card comes out.
    /// </summary>
    /// <remarks>
    /// They return bounded values directly, so they work with any bound.
    /// </remarks>
    public static class RandomSources
    {
        /// <summary>
        /// Always returns the lowest value in range. Every upgrade fires, and every pool
        /// selects its first entry in authoring order.
        /// </summary>
        public static IRandomSource AlwaysLowest { get; } = new ExtremeRandomSource(lowest: true);

        /// <summary>
        /// Always returns the highest value in range. No upgrade whose numerator is below its
        /// denominator fires, and every pool selects its last entry in authoring order.
        /// </summary>
        public static IRandomSource AlwaysHighest { get; } = new ExtremeRandomSource(lowest: false);

        private sealed class ExtremeRandomSource : IRandomSource
        {
            private readonly bool _lowest;

            internal ExtremeRandomSource(bool lowest)
            {
                _lowest = lowest;
            }

            // Recorded on every result, so that one of these is never mistaken for an opening that
            // can be replayed from a seed (§5.4).
            public string AlgorithmId => _lowest ? "always-lowest/1" : "always-highest/1";

            public ulong NextBounded(ulong exclusiveUpperBound)
            {
                if (exclusiveUpperBound == 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(exclusiveUpperBound), "Bound must be greater than zero.");
                }

                return _lowest ? 0UL : exclusiveUpperBound - 1;
            }
        }
    }
}
