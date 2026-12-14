using System;

namespace Fortuitous.Randomness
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
        /// <inheritdoc />
        /// <remarks>
        /// Abstract rather than defaulted: a generator that forgot to identify itself would
        /// stamp every opening with a lie, and the failure would only surface years later when
        /// somebody tried to replay one.
        /// </remarks>
        public abstract string AlgorithmId { get; }

        /// <summary>Returns the next raw 64 bits from the underlying generator.</summary>
        /// <remarks>
        /// Public on this base class but <b>not</b> on <see cref="IRandomSource"/>: a generator
        /// built on raw bits has a raw sequence worth pinning — <c>DeterminismTests</c> pins
        /// <see cref="Xoshiro256StarStar"/>'s against an independently computed reference — while
        /// a source that only knows how to produce bounded values has nothing to return here.
        /// </remarks>
        /// <returns>The next 64 bits of output.</returns>
        public abstract ulong Next();

        /// <inheritdoc />
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="exclusiveUpperBound"/> is zero.
        /// </exception>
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
