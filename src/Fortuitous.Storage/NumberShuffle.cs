using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;

namespace Fortuitous.Storage;

/// <summary>Turns "the nth copy issued" into that copy's number, in a secret order.</summary>
/// <remarks>
/// A permutation, so the counter alone still guarantees that no number repeats: there is nothing to
/// look up and nothing to retry when two players arrive together. It is a Feistel network, which is
/// reversible whatever its round function does, over the smallest suitable power of two; a result
/// past the end of the run is put through again until it lands inside.
/// <para>
/// <b>What it computes can never change.</b> A run part-way through would start repeating numbers.
/// <c>NumberShuffleTests</c> pins it.
/// </para>
/// </remarks>
internal static class NumberShuffle
{
    internal const int KeyLength = 16;

    private const int Rounds = 10;

    // Below 256 values the network has too few distinct arrangements to be even-handed.
    private const int MinimumHalfBits = 4;

    /// <summary>A new secret. Unpredictable, so nobody can work out who is about to get #1.</summary>
    internal static byte[] NewKey() => RandomNumberGenerator.GetBytes(KeyLength);

    /// <summary>The number of the nth copy issued, both counted from 1.</summary>
    internal static long NumberOf(long nth, long size, byte[] key)
    {
        var bits = 64 - BitOperations.LeadingZeroCount((ulong)(size - 1));
        var half = Math.Max(MinimumHalfBits, (bits + 1) / 2);
        var value = (ulong)(nth - 1);

        do
        {
            value = Permute(value, half, key);
        }
        while (value >= (ulong)size);

        return (long)value + 1;
    }

    private static ulong Permute(ulong value, int half, byte[] key)
    {
        var mask = (1UL << half) - 1;
        var left = value >> half;
        var right = value & mask;
        Span<byte> input = stackalloc byte[9];
        Span<byte> hash = stackalloc byte[HMACSHA256.HashSizeInBytes];

        for (var round = 0; round < Rounds; round++)
        {
            input[0] = (byte)round;
            BinaryPrimitives.WriteUInt64LittleEndian(input[1..], right);
            HMACSHA256.HashData(key, input, hash);
            (left, right) = (right, left ^ (BinaryPrimitives.ReadUInt64LittleEndian(hash) & mask));
        }

        return (left << half) | right;
    }
}
