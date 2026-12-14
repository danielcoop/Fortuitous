namespace Fortuitous.Randomness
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
    /// <para>
    /// <b>Not thread-safe, and not meant to be shared.</b> Each instance holds four words of state
    /// that every draw advances, with no synchronisation. Create one per opening, from a persisted
    /// seed. Never register one as a singleton or use one from two threads: concurrent draws
    /// corrupt the state, and even single-threaded sharing makes each opening depend on every one
    /// before it, so none can be replayed from its seed. To share something across requests,
    /// share a <see cref="SeedSource"/> and build a generator per opening from its seeds.
    /// </para>
    /// </remarks>
    public sealed class Xoshiro256StarStar : RandomSource
    {
        /// <summary>
        /// Identifies the algorithm and its version, for stamping alongside persisted seeds
        /// (§5.1, §5.4).
        /// </summary>
        /// <remarks>
        /// <b>Bump this whenever the output sequence changes</b> — including a change to
        /// <see cref="RandomSource.NextBounded"/>'s rejection behaviour, which consumes a
        /// variable number of raw draws and so reshapes every sequence downstream of it. The
        /// golden files carry this string in their header, so a bump shows up as an intended
        /// diff and a silent change shows up as an unintended one.
        /// </remarks>
        public override string AlgorithmId => "xoshiro256**/1";

        private ulong _s0;
        private ulong _s1;
        private ulong _s2;
        private ulong _s3;

        /// <summary>Seeds the generator, expanding one word into four via SplitMix64.</summary>
        /// <param name="seed">
        /// The seed. <b>Persist it</b> — the engine is handed an <see cref="IRandomSource"/> and
        /// never sees a seed, so it cannot report one back on a result (§5.4). Every value is
        /// valid, including zero.
        /// </param>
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

        /// <inheritdoc />
        /// <remarks>
        /// <b>This output sequence is public API.</b> Changing it requires bumping
        /// <see cref="AlgorithmId"/>, because persisted seeds replayed against a changed
        /// algorithm would silently produce different openings.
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
