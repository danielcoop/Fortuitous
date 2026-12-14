using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests.Opening;

/// <summary>
/// Criteria (d) and (e): a rare-slot upgrade is deterministically testable without seed-hunting,
/// and provenance correctly identifies the source slot and the upgrade.
/// </summary>
public class UpgradeAndProvenanceTests
{
    [Fact]
    public void Upgrade_can_be_forced_without_hunting_for_a_seed()
    {
        var pack = TestContent.Booster(TestContent.Catalogue());

        // AlwaysLowest makes every bounded draw return 0, so the 1-in-8 upgrade always fires.
        // The test states the outcome it wants; it does not search for a seed that produces it.
        var result = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysLowest);

        OpeningResultAssert.Upgraded(result, slotIndex: 4);
        Assert.Equal("mewtwo", result.Cards[4].Card.Id.Value);
        Assert.Equal("mythic", result.Cards[4].Card.Rarity.Value);
    }

    [Fact]
    public void Upgrade_can_be_forced_not_to_fire()
    {
        var pack = TestContent.Booster(TestContent.Catalogue());

        // AlwaysHighest returns bound-1, which is 7 for the 1-in-8 roll: above the numerator,
        // so the upgrade never fires.
        var result = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysHighest);

        OpeningResultAssert.NotUpgraded(result, slotIndex: 4);
        Assert.Equal("rare", result.Cards[4].Card.Rarity.Value);
    }

    [Theory]
    [InlineData(0UL, true)]
    [InlineData(1UL, false)]
    [InlineData(7UL, false)]
    public void Upgrade_fires_exactly_on_rolls_below_the_numerator(ulong upgradeRoll, bool expectUpgrade)
    {
        var pack = TestContent.Booster(TestContent.Catalogue());

        // Draw order is part of the contract: three common selections, one uncommon selection,
        // then the rare slot's upgrade roll followed by its selection roll.
        var random = new ScriptedRandomSource(0, 0, 0, 0, upgradeRoll, 0);
        var result = PackOpener.Open(pack, OpeningContext.Empty, random);

        Assert.Equal(expectUpgrade, result.Cards[4].WasUpgraded);
    }

    [Fact]
    public void Provenance_identifies_the_source_slot_and_pool()
    {
        var pack = TestContent.Booster(TestContent.Catalogue());

        var result = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysHighest);

        OpeningResultAssert.Provenance(result, slotIndex: 0, slotName: "common", poolName: "common");
        OpeningResultAssert.Provenance(result, slotIndex: 1, slotName: "common", poolName: "common");
        OpeningResultAssert.Provenance(result, slotIndex: 2, slotName: "common", poolName: "common");
        OpeningResultAssert.Provenance(result, slotIndex: 3, slotName: "uncommon", poolName: "uncommon");
        OpeningResultAssert.Provenance(result, slotIndex: 4, slotName: "rare", poolName: "rare");
    }

    [Fact]
    public void Provenance_reports_the_upgrade_pool_when_the_upgrade_fires()
    {
        var pack = TestContent.Booster(TestContent.Catalogue());

        var result = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysLowest);

        // The slot keeps its own name; the pool is the one actually drawn from.
        OpeningResultAssert.Provenance(result, slotIndex: 4, slotName: "rare", poolName: "mythic");
        Assert.True(result.Cards[4].WasUpgraded);
    }

    [Fact]
    public void Only_the_upgraded_slot_is_marked_as_upgraded()
    {
        var pack = TestContent.Booster(TestContent.Catalogue());

        var result = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysLowest);

        for (var i = 0; i < 4; i++)
        {
            OpeningResultAssert.NotUpgraded(result, i);
        }

        OpeningResultAssert.Upgraded(result, 4);
    }

    [Fact]
    public void A_script_out_of_step_with_the_engine_fails_loudly()
    {
        var pack = TestContent.Booster(TestContent.Catalogue());

        // Two values where the engine needs six. A silent zero-fill would test the wrong thing.
        var random = new ScriptedRandomSource(0, 0);

        var error = Assert.Throws<InvalidOperationException>(
            () => PackOpener.Open(pack, OpeningContext.Empty, random));

        Assert.Contains("exhausted", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_upgrade_that_always_fires_is_expressible()
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Guaranteed");
        var rares = builder.Pool("rare", CardFilter.Any.Rarity("rare"));
        var mythics = builder.Pool("mythic", CardFilter.Any.Rarity("mythic"));
        var pack = builder.AddSlot("rare", rares, new SlotUpgrade(8, 8, mythics)).Build();

        // 8 in 8: every roll is below the numerator, so the upgrade fires for any seed.
        for (ulong seed = 0; seed < 20; seed++)
        {
            var result = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed));
            OpeningResultAssert.Upgraded(result, 0);
        }
    }

    [Fact]
    public void An_upgrade_that_never_fires_is_rejected_at_authoring_time()
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Impossible");
        var mythics = builder.Pool("mythic", CardFilter.Any.Rarity("mythic"));

        Assert.Throws<ArgumentOutOfRangeException>(() => new SlotUpgrade(0, 8, mythics));
    }
}
