using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests.Packs;

/// <summary>
/// Criterion (c): weighted selection works.
/// </summary>
public class WeightedSelectionTests
{
    private static Catalogue WeightedCatalogue() =>
        new CatalogueBuilder()
            .WithRarityLadder("common")
            .AddSet("w", "Weighted", set => set
                .AddCard("heavy", "Heavy", "common")
                .AddCard("light", "Light", "common"))
            .Build();

    private static PackDefinition SingleSlot(Catalogue catalogue, uint heavyWeight, uint lightWeight)
    {
        var builder = new PackDefinitionBuilder(catalogue, "Weighted");
        var pool = builder.Pool("pool", ("heavy", heavyWeight), ("light", lightWeight));
        return builder.AddSlot("only", pool).Build();
    }

    [Fact]
    public void Cumulative_weight_boundaries_select_the_expected_entry()
    {
        // Weights 3 and 1 give cumulative boundaries [0,3) -> heavy, [3,4) -> light.
        // Scripting the roll directly pins the boundary rather than inferring it statistically.
        var catalogue = WeightedCatalogue();
        var pack = SingleSlot(catalogue, heavyWeight: 3, lightWeight: 1);

        Assert.Equal("heavy", DrawWithRoll(pack, 0));
        Assert.Equal("heavy", DrawWithRoll(pack, 1));
        Assert.Equal("heavy", DrawWithRoll(pack, 2));
        Assert.Equal("light", DrawWithRoll(pack, 3));
    }

    [Fact]
    public void Weights_shift_the_observed_distribution()
    {
        var catalogue = WeightedCatalogue();
        var pack = SingleSlot(catalogue, heavyWeight: 9, lightWeight: 1);

        var results = Enumerable.Range(0, 4000)
            .Select(seed => PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar((ulong)seed)));

        var counts = OpeningResultAssert.CountByCardId(results);
        counts.TryGetValue(Id("heavy"), out var heavy);
        counts.TryGetValue(Id("light"), out var light);

        Assert.Equal(4000, heavy + light);

        // Expected 90/10. A generous band: this asserts the weights are honoured, not that the
        // generator passes a statistical quality suite.
        Assert.InRange(heavy, 3400, 3800);
        Assert.InRange(light, 200, 600);
    }

    [Fact]
    public void Equal_weights_reach_every_entry()
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Commons");
        var pack = builder.AddSlot("common", builder.Pool("common", CardFilter.Any.Rarity("common"))).Build();

        var seen = Enumerable.Range(0, 200)
            .Select(seed => PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar((ulong)seed)))
            .Select(r => r.Cards[0].Card.Id.Value)
            .ToHashSet();

        Assert.Equal(new[] { "bulbasaur", "charmander", "squirtle" }.ToHashSet(), seen);
    }

    [Fact]
    public void Pool_rejects_a_zero_weight_entry()
    {
        var catalogue = WeightedCatalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Weighted");

        // A zero-weight entry can never be drawn; silently keeping it would misrepresent the
        // authored odds, so it is rejected rather than ignored.
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Pool("pool", ("heavy", 0u)));
    }

    private static string DrawWithRoll(PackDefinition pack, ulong roll)
    {
        var random = new ScriptedRandomSource(roll);
        var result = PackOpener.Open(pack, OpeningContext.Empty, random);
        return result.Cards[0].Card.Id.Value;
    }
}
