namespace Fortuitous
{
    /// <summary>
    /// The default deterministic generator: xoshiro256** seeded via SplitMix64.
    /// </summary>
    /// <remarks>
    /// <b>This algorithm is public API.</b> Its output sequence is covered by the determinism
    /// contract (ARCHITECTURE.md §5.1) — same seed, same content, same algorithm version, same
    /// result, across processes, platforms, and machines. Changing it requires a version bump,
    /// because persisted seeds replayed against a changed algorithm would silently produce
    /// different openings.
    /// <para>
    /// Fortuitous ships its own generator rather than using <see cref="System.Random"/>, whose
    /// seeded sequence Microsoft explicitly declines to guarantee across .NET versions (§5.2).
    /// </para>
    /// <para>All arithmetic is integer and unchecked-wrapping; no floating point is involved (§5.3).</para>
    /// </remarks>
    public sealed class Xoshiro256StarStar : RandomSource
    {
        /// <summary>
        /// Identifies the algorithm and its version, for stamping alongside persisted seeds (§5.1).
        /// </summary>
        public const string AlgorithmId = "xoshiro256**/1";

        private ulong _s0;
        private ulong _s1;
        private ulong _s2;
        private ulong _s3;

        public Xoshiro256StarStar(ulong seed)
        {
            // SplitMix64 expands a single seed into the four words of state. Using the raw seed
            // directly would correlate nearby seeds; SplitMix64 decorrelates them.
            var x = seed;
            _s0 = SplitMix64(ref x);
            _s1 = SplitMix64(ref x);
            _s2 = SplitMix64(ref x);
            _s3 = SplitMix64(ref x);

            // All-zero state is a fixed point of the generator and would emit only zeroes.
            if ((_s0 | _s1 | _s2 | _s3) == 0)
            {
                _s0 = 0x9E3779B97F4A7C15UL;
            }
        }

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
