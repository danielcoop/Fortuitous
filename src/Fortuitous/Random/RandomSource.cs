using System;

namespace Fortuitous
{
    /// <summary>
    /// Base class supplying the unbiased bounded reduction over a raw 64-bit generator.
    /// </summary>
    /// <remarks>
    /// The reduction is part of the determinism contract (ARCHITECTURE.md §5.1) and must not
    /// change without a version bump: rejection consumes a variable number of raw draws, so
    /// altering it shifts every subsequent value in a sequence.
    /// <para>
    /// A plain <c>% bound</c> would be biased toward low values whenever <c>2^64</c> is not a
    /// multiple of the bound, which would quietly skew authored pack odds.
    /// </para>
    /// </remarks>
    public abstract class RandomSource : IRandomSource
    {
        public abstract ulong Next();

        public ulong NextBounded(ulong exclusiveUpperBound)
        {
            if (exclusiveUpperBound == 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(exclusiveUpperBound),
                    "Bound must be greater than zero.");
            }

            if (exclusiveUpperBound == 1)
            {
                return 0;
            }

            // Reject the lowest (2^64 mod bound) values so the remaining range divides evenly.
            var threshold = (ulong.MaxValue - exclusiveUpperBound + 1) % exclusiveUpperBound;

            while (true)
            {
                var value = Next();

                if (value >= threshold)
                {
                    return value % exclusiveUpperBound;
                }
            }
        }
    }
}
