using System;
using System.Security.Cryptography;

namespace Fortuitous.Randomness
{
    /// <summary>
    /// Hands out fresh seeds, one per opening. Safe to share between threads and to register as a
    /// singleton, unlike a generator.
    /// </summary>
    /// <remarks>
    /// <b>Share the seed source, never the generator.</b> With a shared generator, each pack
    /// depends on every pack opened before it, so none can be reproduced from its seed, and nothing
    /// reports it (ARCHITECTURE.md §5.1). Take a seed from here, save it with the opening, and
    /// build a new generator from it for that opening only.
    /// <code>
    /// var seed = seeds.Next();                                  // persist this with the opening
    /// var result = PackOpener.Open(pack, context, new Xoshiro256StarStar(seed));
    /// </code>
    /// <para>
    /// Seeds come from the operating system's cryptographic random number generator, so a player
    /// who learns one seed learns nothing about the next pack.
    /// </para>
    /// <para>
    /// The instance holds no state, so it needs no lock.
    /// </para>
    /// </remarks>
    public sealed class SeedSource
    {
        /// <summary>
        /// Returns a new, unpredictable seed. Every 64-bit value is a valid seed.
        /// </summary>
        /// <returns>A seed for exactly one opening. Save it if you want to replay the
        /// opening.</returns>
        public ulong Next()
        {
            Span<byte> bytes = stackalloc byte[sizeof(ulong)];
            RandomNumberGenerator.Fill(bytes);
            return BitConverter.ToUInt64(bytes);
        }
    }
}
