using System.Buffers.Binary;
using System.Reflection;
using Fortuitous.Storage;

namespace Fortuitous.Tests.Storage;

/// <summary>The secret order that <see cref="NumberOrder.Shuffled"/> gives numbers out in.</summary>
public sealed class NumberShuffleTests
{
    private static readonly Func<long, long, byte[], long> NumberOf = typeof(CopyStore).Assembly
        .GetType("Fortuitous.Storage.NumberShuffle")!
        .GetMethod("NumberOf", BindingFlags.Static | BindingFlags.NonPublic)!
        .CreateDelegate<Func<long, long, byte[], long>>();

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(255)]
    [InlineData(256)]
    [InlineData(257)]
    [InlineData(5000)]
    public void Every_number_comes_up_exactly_once(int size)
    {
        var numbers = Enumerable.Range(1, size).Select(nth => NumberOf(nth, size, Key(7)));

        Assert.Equal(Enumerable.Range(1, size).Select(number => (long)number), numbers.Order());
    }

    /// <remarks>
    /// <b>Not a test to update.</b> Runs already part-way through would begin to repeat numbers, and
    /// packs holding those cards would fail. The values were computed by a separate implementation.
    /// </remarks>
    [Fact]
    public void The_order_for_a_key_never_changes()
    {
        Assert.Equal(new long[] { 4, 8, 2, 5, 10, 1, 6, 7, 9, 3 }, Enumerable.Range(1, 10).Select(nth => NumberOf(nth, 10, Key(1))));
        Assert.Equal(new long[] { 4186138495, 2559943209, 2662304937, 3156337202 }, Enumerable.Range(1, 4).Select(nth => NumberOf(nth, uint.MaxValue, Key(1))));
    }

    /// <remarks>
    /// All six orders of three, over 6,000 keys: 1,000 each if fair. The keys are fixed, so this
    /// cannot fail by chance. 20.5 is the one-in-a-thousand limit for chi-squared with five degrees.
    /// </remarks>
    [Fact]
    public void Every_order_is_equally_likely()
    {
        var orders = Enumerable.Range(0, 6000)
            .GroupBy(key => string.Join(",", Enumerable.Range(1, 3).Select(nth => NumberOf(nth, 3, Key(key)))))
            .Select(group => group.Count())
            .ToList();

        Assert.Equal(6, orders.Count);
        Assert.InRange(orders.Sum(count => Math.Pow(count - 1000, 2) / 1000), 0, 20.5);
    }

    /// <remarks>Which number comes first, over 5,000 keys: each of 50 about 100 times.</remarks>
    [Fact]
    public void The_first_copy_can_be_any_number()
    {
        var first = Enumerable.Range(0, 5000).GroupBy(key => NumberOf(1, 50, Key(key))).Select(group => group.Count()).ToList();

        // The one-in-a-thousand limit with 49 degrees.
        Assert.Equal(50, first.Count);
        Assert.InRange(first.Sum(count => Math.Pow(count - 100, 2) / 100), 0, 85.4);
    }

    private static byte[] Key(int seed)
    {
        var key = new byte[16];
        BinaryPrimitives.WriteInt32LittleEndian(key, seed);
        return key;
    }
}
