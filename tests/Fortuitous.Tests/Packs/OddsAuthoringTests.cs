using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Packs;

namespace Fortuitous.Tests.Packs;

/// <summary>
/// <c>1 in N</c> authoring sugar over integer pool weights (ARCHITECTURE §4.4): the conversion
/// is exact, and the authored form survives the round trip.
/// </summary>
public class OddsAuthoringTests
{
    [Fact]
    public void One_in_n_reduces_to_an_exact_ratio()
    {
        Assert.Equal(Odds.OneIn(8), Odds.Ratio(2, 16));
        Assert.Equal(1u, Odds.Ratio(2, 16).Numerator);
        Assert.Equal(8u, Odds.Ratio(2, 16).Denominator);
    }

    [Fact]
    public void Odds_beyond_certainty_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Odds.Ratio(9, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => Odds.OneIn(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Odds.Ratio(0, 8));
    }

    [Fact]
    public void An_authored_share_round_trips_out_of_the_stored_weights()
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Odds");

        // "1 in 8 is the mythic, the rest are rares" — the shape a printed odds sheet takes.
        var pool = builder.PoolBuilder("chase")
            .Add("mewtwo", Odds.OneIn(8))
            .Rest(CardFilter.Any.FromSet(TestContent.SetId).Rarity("rare"))
            .Build();

        Assert.True(pool.TryGetOdds(0, out var mythicOdds));
        Assert.Equal(Odds.OneIn(8), mythicOdds);

        // Two rares split the remaining 7/8, so each is 7 in 16.
        Assert.True(pool.TryGetOdds(1, out var rareOdds));
        Assert.Equal(Odds.Ratio(7, 16), rareOdds);
    }

    [Fact]
    public void Conversion_is_lossless_rather_than_rounded()
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Odds");

        // Denominators with no shared factors: 1/3 + 1/5 + rest. Rounding anywhere would leave
        // the totals off by a fraction of a weight.
        var pool = builder.PoolBuilder("mixed")
            .Add("charizard", Odds.OneIn(3))
            .Add("blastoise", Odds.OneIn(5))
            .Rest(CardFilter.Any.FromSet(TestContent.SetId).Rarity("mythic"))
            .Build();

        Assert.True(pool.TryGetOdds(0, out var first));
        Assert.True(pool.TryGetOdds(1, out var second));
        Assert.True(pool.TryGetOdds(2, out var remainder));

        Assert.Equal(Odds.OneIn(3), first);
        Assert.Equal(Odds.OneIn(5), second);
        Assert.Equal(Odds.Ratio(7, 15), remainder);

        // 5/15 + 3/15 + 7/15: the weights total exactly, with nothing lost.
        Assert.Equal(15UL, pool.TotalWeight);
    }

    [Fact]
    public void Authored_odds_are_what_the_engine_actually_draws_on()
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Odds");

        var pool = builder.PoolBuilder("chase")
            .Add("mewtwo", Odds.OneIn(8))
            .Rest(CardFilter.Any.FromSet(TestContent.SetId).Rarity("rare"))
            .Build();

        var pack = builder.AddSlot("chase", pool).Build();

        // The mythic occupies the first 2 of 16 weight, so rolls 0 and 1 hit it and 2 does not.
        Assert.Equal("mewtwo", Draw(pack, 0));
        Assert.Equal("mewtwo", Draw(pack, 1));
        Assert.NotEqual("mewtwo", Draw(pack, 2));
    }

    [Fact]
    public void Shares_that_do_not_total_one_are_rejected()
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Odds");

        var error = Assert.Throws<InvalidOperationException>(() => builder.PoolBuilder("short")
            .Add("mewtwo", Odds.OneIn(8))
            .Add("charizard", Odds.OneIn(8))
            .Build());

        Assert.Contains("not 1", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Shares_totalling_one_need_no_remainder()
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Odds");

        var pool = builder.PoolBuilder("exact")
            .Add("mewtwo", Odds.OneIn(4))
            .Add("charizard", Odds.Ratio(3, 4))
            .Build();

        Assert.Equal(4UL, pool.TotalWeight);
    }

    [Fact]
    public void A_remainder_with_nothing_left_to_give_is_rejected()
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Odds");

        var error = Assert.Throws<InvalidOperationException>(() => builder.PoolBuilder("full")
            .Add("mewtwo", Odds.Ratio(1, 1))
            .Rest(CardFilter.Any.FromSet(TestContent.SetId).Rarity("rare"))
            .Build());

        Assert.Contains("nothing", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_remainder_skips_cards_that_already_carry_a_share()
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Odds");

        // Both lines pass the same filter, exactly as an odds sheet reads: "1 in 4 is
        // Charizard, the rest are rares".
        var pool = builder.PoolBuilder("rares")
            .Add("charizard", Odds.OneIn(4))
            .Rest(CardFilter.Any.FromSet(TestContent.SetId).Rarity("rare"))
            .Build();

        Assert.Equal(2, pool.Entries.Count);
        Assert.True(pool.TryGetOdds(0, out var chase));
        Assert.True(pool.TryGetOdds(1, out var rest));
        Assert.Equal(Odds.OneIn(4), chase);
        Assert.Equal(Odds.Ratio(3, 4), rest);
    }

    [Fact]
    public void Weights_and_odds_cannot_be_mixed_in_one_pool()
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Odds");

        var error = Assert.Throws<InvalidOperationException>(() => builder.PoolBuilder("mixed")
            .Add("mewtwo", Odds.OneIn(8))
            .Add("charizard", weight: 3)
            .Build());

        Assert.Contains("mixes", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_combined_share_splits_equally_between_matching_printings()
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Odds");

        var pool = builder.PoolBuilder("split")
            .AddAll(CardFilter.Any.FromSet(TestContent.SetId).Rarity("rare"), Odds.OneIn(4))
            .Rest(CardFilter.Any.FromSet(TestContent.SetId).Rarity("common"))
            .Build();

        // Two rares share 1/4, so each is 1 in 8; three commons share 3/4, so each is 1 in 4.
        Assert.True(pool.TryGetOdds(0, out var rare));
        Assert.True(pool.TryGetOdds(2, out var common));
        Assert.Equal(Odds.OneIn(8), rare);
        Assert.Equal(Odds.OneIn(4), common);
    }

    [Fact]
    public void Weight_authored_pools_still_report_their_effective_odds()
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Weights");

        var pool = builder.PoolBuilder("weighted")
            .Add("mewtwo", weight: 1)
            .Add("charizard", weight: 3)
            .Build();

        Assert.True(pool.TryGetOdds(0, out var odds));
        Assert.True(odds.TryGetOneIn(out var n));
        Assert.Equal(4u, n);
    }

    private static string Draw(PackDefinition pack, ulong roll)
    {
        var result = PackOpener.Open(pack, OpeningContext.Empty, new Scenarios.ScriptedRandomSource(roll));
        return result.Cards[0].Card.Id.Value;
    }
}
