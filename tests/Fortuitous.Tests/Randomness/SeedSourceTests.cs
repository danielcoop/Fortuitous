using Fortuitous.Opening;
using Fortuitous.Randomness;

namespace Fortuitous.Tests.Randomness;

/// <summary>
/// <see cref="SeedSource"/> is the thing a host shares across requests, in place of a shared
/// generator. It has to be safe under concurrency, and the seeds it hands out have to replay.
/// </summary>
public class SeedSourceTests
{
    [Fact]
    public void Successive_seeds_differ()
    {
        var seeds = new SeedSource();

        var drawn = Enumerable.Range(0, 10_000).Select(_ => seeds.Next()).ToHashSet();

        // 10,000 draws from 2^64 values: a collision here means the source is broken, not unlucky.
        Assert.Equal(10_000, drawn.Count);
    }

    [Fact]
    public void One_instance_is_safe_to_share_between_threads()
    {
        // The use it exists for: one instance registered as a singleton, many requests at once.
        var seeds = new SeedSource();
        var drawn = new ulong[8][];

        Parallel.For(0, drawn.Length, thread =>
        {
            var mine = new ulong[10_000];
            for (var i = 0; i < mine.Length; i++)
            {
                mine[i] = seeds.Next();
            }

            drawn[thread] = mine;
        });

        var all = drawn.SelectMany(d => d).ToArray();
        Assert.Equal(all.Length, all.Distinct().Count());
    }

    [Fact]
    public void A_seed_it_hands_out_replays_the_same_opening()
    {
        var pack = TestContent.Booster(TestContent.Catalogue());
        var seed = new SeedSource().Next();

        var first = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed));
        var replay = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed));

        Assert.Equal(
            first.Cards.Select(c => c.Card.Id),
            replay.Cards.Select(c => c.Card.Id));
    }
}
