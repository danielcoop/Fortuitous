namespace Fortuitous.Randomness
{
    /// <summary>
    /// The default deterministic generator: xoshiro256** seeded via SplitMix64.
    /// </summary>
    /// <remarks>
    /// <b>This algorithm is public API.</b> The determinism contract covers its output
    /// (ARCHITECTURE.md §5.1): same seed, same content, same algorithm version and same context
    /// give the same result on every platform and machine. Changing the output needs a new
    /// <see cref="AlgorithmId"/>.
    /// <para>
    /// Fortuitous does not use <see cref="System.Random"/>, because Microsoft does not guarantee
    /// its seeded sequence across .NET versions (§5.2).
    /// </para>
    /// <para>
    /// All arithmetic is on integers that wrap on overflow. There is no floating point (§5.3).
    /// </para>
    /// <para>
    /// <b>Not thread-safe, and not meant to be shared.</b> Every draw changes the generator's
    /// state, with no locking. Create one per opening from a saved seed, and never register one as
    /// a singleton. Two threads drawing from one corrupt it, and even on one thread a shared
    /// generator makes each opening depend on every one before it, so none can be replayed from its
    /// seed. Share a <see cref="SeedSource"/> instead.
    /// </para>
    /// </remarks>
    public sealed class Xoshiro256StarStar : RandomSource
    {
        /// <summary>
        /// Identifies the algorithm and its version, to save alongside each seed (§5.1, §5.4).
        /// </summary>
        /// <remarks>
        /// <b>Bump this whenever the output sequence changes</b>, including through a change to how
        /// <see cref="RandomSource.NextBounded"/> rejects values. The golden files have this string
        /// in their header.
        /// </remarks>
        public override string AlgorithmId => "xoshiro256**/1";

        private ulong _s0;
        private ulong _s1;
        private ulong _s2;
        private ulong _s3;

        /// <summary>Seeds the generator, expanding one word into four via SplitMix64.</summary>
        /// <param name="seed"> The seed. <b>Save it yourself:</b> the engine never sees the seed,
        /// so it is not on the result (§5.4). Every value is valid, including zero. </param>
        public Xoshiro256StarStar(ulong seed)
        {
            // SplitMix64 expands one seed into the four words of state. With the raw seed, nearby
            // seeds would give related sequences.
            var x = seed;
            _s0 = SplitMix64(ref x);
            _s1 = SplitMix64(ref x);
            _s2 = SplitMix64(ref x);
            _s3 = SplitMix64(ref x);

            // A generator whose state is all zeroes would only ever return zero.
            if ((_s0 | _s1 | _s2 | _s3) == 0)
            {
                _s0 = 0x9E3779B97F4A7C15UL;
            }
        }

        /// <inheritdoc />
        /// <remarks>
        /// <b>This output sequence is public API.</b> Changing it requires bumping
        /// <see cref="AlgorithmId"/>, or saved seeds would silently give different openings.
        /// </remarks>
        public override ulong Next()
        {
            unchecked
            {
                var result = RotateLeft(_s1 * 5UL, 7) * 9UL;
                var t = _s1 << 17;

                _s2 ^= _s0;
                _s3 ^= _s1;
                _s1 ^= _s2;
                _s0 ^= _s3;
                _s2 ^= t;
                _s3 = RotateLeft(_s3, 45);

                return result;
            }
        }

        private static ulong RotateLeft(ulong value, int offset)
        {
            unchecked
            {
                return (value << offset) | (value >> (64 - offset));
            }
        }

        private static ulong SplitMix64(ref ulong state)
        {
            unchecked
            {
                state += 0x9E3779B97F4A7C15UL;
                var z = state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
    }
}
