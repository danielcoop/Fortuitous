using System;
using System.Security.Cryptography;

namespace Fortuitous.Randomness
{
    /// <summary>
    /// Hands out fresh seeds, one per opening. Safe to share between threads and to register as a
    /// singleton — which a generator is not.
    /// </summary>
    /// <remarks>
    /// <b>Share the seed source, never the generator.</b> A generator carries state that every draw
    /// advances, so one shared between openings makes each pack depend on every pack opened before
    /// it, in whatever order requests happened to arrive. No opening could then be reproduced from
    /// its seed, and the determinism contract (ARCHITECTURE.md §5.1) would be gone without a
    /// single error. The shape that keeps it is: take a seed from here, persist it with the
    /// opening, and build a new generator from it for that opening only.
    /// <code>
    /// var seed = seeds.Next();                                  // persist this with the opening
    /// var result = PackOpener.Open(pack, context, new Xoshiro256StarStar(seed));
    /// </code>
    /// <para>
    /// Seeds come from the operating system's cryptographic random number generator, so they
    /// cannot be predicted from earlier ones — a player who learns one seed learns nothing about
    /// the next pack. Seeds are inputs to an opening, not part of its algorithm: this class does
    /// not affect what any given seed produces, and nothing here is covered by
    /// <see cref="Xoshiro256StarStar.AlgorithmId"/>.
    /// </para>
    /// <para>
    /// The instance holds no state, so every call is independent and no lock is involved.
    /// </para>
    /// </remarks>
    public sealed class SeedSource
    {
        /// <summary>Returns a new, unpredictable seed. Every 64-bit value is a valid seed.</summary>
        /// <returns>A seed for exactly one opening. Persist it if the opening must be replayable.</returns>
        public ulong Next()
        {
            Span<byte> bytes = stackalloc byte[sizeof(ulong)];
            RandomNumberGenerator.Fill(bytes);
            return BitConverter.ToUInt64(bytes);
        }
    }
}
