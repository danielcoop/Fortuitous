using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests.Guards;

/// <summary>
/// Criterion (b): a fixed seed with identical content produces identical results.
/// This is the determinism contract of ARCHITECTURE §5.1.
/// </summary>
public class DeterminismTests
{
    [Fact]
    public void Same_seed_and_content_produce_identical_results()
    {
        var pack = TestContent.Booster(TestContent.Catalogue());

        var first = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed: 12345));
        var second = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed: 12345));

        OpeningResultAssert.Matches(first, second);
    }

    [Fact]
    public void Same_seed_reproduces_across_independently_built_content()
    {
        // Rebuilding the catalogue from scratch must not perturb results: authoring order is
        // the only ordering that feeds selection (ARCHITECTURE §5.3).
        var first = PackOpener.Open(
            TestContent.Booster(TestContent.Catalogue()),
            OpeningContext.Empty,
            new Xoshiro256StarStar(seed: 99));

        var second = PackOpener.Open(
            TestContent.Booster(TestContent.Catalogue()),
            OpeningContext.Empty,
            new Xoshiro256StarStar(seed: 99));

        OpeningResultAssert.Matches(first, second);
    }

    [Fact]
    public void Different_seeds_generally_produce_different_results()
    {
        var pack = TestContent.Booster(TestContent.Catalogue());

        var results = Enumerable.Range(0, 40)
            .Select(seed => PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar((ulong)seed)))
            .Select(r => string.Join(",", r.Cards.Select(c => c.Card.Id.Value)))
            .Distinct()
            .Count();

        // Not a determinism guarantee — a guard against a generator stuck on one output.
        Assert.True(results > 20, $"Only {results} distinct results across 40 seeds.");
    }

    [Theory]
    [InlineData(0UL, new[] { 11091344671253066420UL, 13793997310169335082UL, 1900383378846508768UL, 7684712102626143532UL })]
    [InlineData(12345UL, new[] { 13720838825685603483UL, 2398916695208396998UL, 17770384849984869256UL, 891717726879801395UL })]
    public void Generator_is_pinned_to_the_reference_sequence(ulong seed, ulong[] expected)
    {
        // Expected values come from an independent implementation of xoshiro256** with
        // SplitMix64 seeding, not from this code. They lock the published algorithm: if this
        // fails, the PRNG changed, and every persisted seed replayed against it would silently
        // produce different openings (ARCHITECTURE §5.1, §5.2).
        var random = new Xoshiro256StarStar(seed);

        var drawn = new ulong[expected.Length];
        for (var i = 0; i < drawn.Length; i++)
        {
            drawn[i] = random.Next();
        }

        Assert.Equal(expected, drawn);
    }

    [Fact]
    public void Bounded_draws_stay_within_range()
    {
        var random = new Xoshiro256StarStar(seed: 42);

        for (var i = 0; i < 1000; i++)
        {
            var bound = (ulong)((i % 17) + 1);
            Assert.InRange(random.NextBounded(bound), 0UL, bound - 1);
        }
    }

    [Fact]
    public void Bounded_draw_of_one_is_always_zero()
    {
        var random = new Xoshiro256StarStar(seed: 5);

        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(0UL, random.NextBounded(1));
        }
    }

    [Fact]
    public void Bounded_draw_rejects_a_zero_bound()
    {
        var random = new Xoshiro256StarStar(seed: 5);

        Assert.Throws<ArgumentOutOfRangeException>(() => random.NextBounded(0));
    }
}
