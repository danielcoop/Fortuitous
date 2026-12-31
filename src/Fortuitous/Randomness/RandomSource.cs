using System;

namespace Fortuitous.Randomness
{
    /// <summary>
    /// Base class that reduces a raw 64-bit generator to bounded values without bias.
    /// </summary>
    /// <remarks>
    /// The reduction is part of the determinism contract (ARCHITECTURE.md §5.1). It rejects some
    /// raw values, so changing it would shift every later value in a sequence, and needs a new
    /// <see cref="AlgorithmId"/>.
    /// <para>
    /// A plain <c>% bound</c> would favour low values whenever <c>2^64</c> is not a multiple of the
    /// bound, which would skew authored pack odds.
    /// </para>
    /// </remarks>
    public abstract class RandomSource : IRandomSource
    {
        /// <inheritdoc />
        /// <remarks>
        /// There is no default, so that a generator cannot forget to identify itself.
        /// </remarks>
        public abstract string AlgorithmId { get; }

        /// <summary>Returns the next raw 64 bits from the underlying generator.</summary>
        /// <remarks>
        /// Public so that a test can pin the raw sequence, as <c>DeterminismTests</c> does for
        /// <see cref="Xoshiro256StarStar"/>. It is <b>not</b> on <see cref="IRandomSource"/>,
        /// because some sources only have bounded values.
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
