using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests.Opening;

/// <summary>
/// Bad-luck protection (ARCHITECTURE §4.2): the rule is authored on the pack, the counter is
/// caller-held state, and opening stays a pure function of <c>(pack, context, rng)</c>.
/// </summary>
public class PityTests
{
    private const string CounterKey = "mythic";

    [Fact]
    public void A_missed_roll_advances_the_counter()
    {
        var pack = ProtectedBooster(threshold: 4);

        // AlwaysHighest misses the 1-in-8 upgrade every time.
        var result = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysHighest);

        OpeningResultAssert.NotUpgraded(result, slotIndex: 4);
        OpeningResultAssert.PityMisses(result, Key(CounterKey), 1);
    }

    [Fact]
    public void A_hit_resets_the_counter()
    {
        var pack = ProtectedBooster(threshold: 4);
        var context = new OpeningContext(pityCounters: PityCounters.From((Key(CounterKey), 2u)));

        var result = PackOpener.Open(pack, context, RandomSources.AlwaysLowest);

        OpeningResultAssert.Upgraded(result, slotIndex: 4);
        OpeningResultAssert.PityMisses(result, Key(CounterKey), 0);
    }

    [Fact]
    public void The_upgrade_is_forced_on_the_threshold_attempt()
    {
        var pack = ProtectedBooster(threshold: 4);

        // Three misses already stand, so this fourth attempt is guaranteed however it rolls.
        var context = new OpeningContext(pityCounters: PityCounters.From((Key(CounterKey), 3u)));
        var result = PackOpener.Open(pack, context, RandomSources.AlwaysHighest);

        OpeningResultAssert.UpgradedByPity(result, slotIndex: 4);
        OpeningResultAssert.PityMisses(result, Key(CounterKey), 0);
    }

    [Fact]
    public void Provenance_separates_a_lucky_roll_from_a_guaranteed_one()
    {
        var pack = ProtectedBooster(threshold: 4);

        var lucky = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysLowest);
        var guaranteed = PackOpener.Open(
            pack,
            new OpeningContext(pityCounters: PityCounters.From((Key(CounterKey), 3u))),
            RandomSources.AlwaysHighest);

        // Both upgraded, and a player is owed a different explanation for each.
        Assert.Equal(UpgradeSource.Roll, lucky.Cards[4].UpgradeSource);
        Assert.Equal(UpgradeSource.Pity, guaranteed.Cards[4].UpgradeSource);
        Assert.True(lucky.Cards[4].WasUpgraded && guaranteed.Cards[4].WasUpgraded);
    }

    [Fact]
    public void A_run_of_misses_can_never_reach_the_threshold()
    {
        var pack = ProtectedBooster(threshold: 5);
        var counters = PityCounters.None;
        var upgrades = 0;

        // Carrying the counters forward is the caller's job; this is that loop.
        for (var i = 0; i < 20; i++)
        {
            var result = PackOpener.Open(pack, new OpeningContext(pityCounters: counters), RandomSources.AlwaysHighest);
            counters = result.UpdatedPityCounters;

            Assert.True(counters.MissesFor(Key(CounterKey)) < 5);

            if (result.Cards[4].WasUpgraded)
            {
                upgrades++;
            }
        }

        // Every fifth attempt pays out, even with a random source that never rolls a hit.
        Assert.Equal(4, upgrades);
    }

    [Fact]
    public void Counters_that_are_never_carried_forward_leave_the_guarantee_frozen()
    {
        var pack = ProtectedBooster(threshold: 3);

        // The engine keeps no state between openings. A caller that ignores the updated
        // counters gets the first attempt over and over.
        for (var i = 0; i < 10; i++)
        {
            var result = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysHighest);

            OpeningResultAssert.NotUpgraded(result, slotIndex: 4);
            OpeningResultAssert.PityMisses(result, Key(CounterKey), 1);
        }
    }

    [Fact]
    public void Pity_consumes_no_random_draws()
    {
        var pack = ProtectedBooster(threshold: 2);

        // Three common selections, one uncommon selection, the rare slot's upgrade roll, then
        // its selection roll. The pity rule overrides that upgrade roll without taking another,
        // so the script that fits an unprotected pack fits this one unchanged.
        var script = new ScriptedRandomSource(0, 0, 0, 0, 7, 0);
        var context = new OpeningContext(pityCounters: PityCounters.From((Key(CounterKey), 1u)));

        var result = PackOpener.Open(pack, context, script);

        OpeningResultAssert.UpgradedByPity(result, slotIndex: 4);
        Assert.Equal(6, script.Consumed);
    }

    [Fact]
    public void A_pack_without_a_pity_rule_reports_no_counters()
    {
        var pack = TestContent.Booster(TestContent.Catalogue());

        var result = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysHighest);

        Assert.Empty(result.UpdatedPityCounters.Keys);
    }

    [Fact]
    public void Counters_the_pack_does_not_touch_are_carried_through_untouched()
    {
        var pack = ProtectedBooster(threshold: 4);
        var context = new OpeningContext(
            pityCounters: PityCounters.From((Key(CounterKey), 1u), (Key("another-product"), 9u)));

        var result = PackOpener.Open(pack, context, RandomSources.AlwaysHighest);

        // A counter belongs to the player, not to this pack: opening one product must not
        // silently discard the progress stored against another.
        OpeningResultAssert.PityMisses(result, Key(CounterKey), 2);
        OpeningResultAssert.PityMisses(result, Key("another-product"), 9);
    }

    [Fact]
    public void Slots_sharing_a_counter_key_advance_it_together()
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Two Rare Slots");
        var rares = builder.Pool("rare", CardFilter.Any.FromSet(TestContent.SetId).Rarity("rare"));
        var mythics = builder.Pool("mythic", CardFilter.Any.FromSet(TestContent.SetId).Rarity("mythic"));
        var upgrade = new SlotUpgrade(1, 8, mythics, new PityRule(Key(CounterKey), threshold: 4));

        var pack = builder.AddSlots(2, "rare", rares, upgrade).Build();

        var result = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysHighest);

        // One counter, two attempts against it.
        OpeningResultAssert.PityMisses(result, Key(CounterKey), 2);
    }

    [Fact]
    public void A_threshold_of_one_is_rejected_as_an_upgrade_in_disguise()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => new PityRule(Key(CounterKey), threshold: 1));

        Assert.Contains("numerator equals its denominator", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_same_context_and_seed_reproduce_the_same_opening()
    {
        var pack = ProtectedBooster(threshold: 4);
        var context = new OpeningContext(pityCounters: PityCounters.From((Key(CounterKey), 3u)));

        var first = PackOpener.Open(pack, context, new Xoshiro256StarStar(seed: 99));
        var second = PackOpener.Open(pack, context, new Xoshiro256StarStar(seed: 99));

        OpeningResultAssert.Matches(first, second);
        Assert.Equal(
            first.UpdatedPityCounters.MissesFor(Key(CounterKey)),
            second.UpdatedPityCounters.MissesFor(Key(CounterKey)));
    }

    private static PackDefinition ProtectedBooster(uint threshold)
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Protected Booster");
        var scope = CardFilter.Any.FromSet(TestContent.SetId);

        var commons = builder.Pool("common", scope.Rarity("common"));
        var uncommons = builder.Pool("uncommon", scope.Rarity("uncommon"));
        var rares = builder.Pool("rare", scope.Rarity("rare"));
        var mythics = builder.Pool("mythic", scope.Rarity("mythic"));

        return builder
            .AddSlots(3, "common", commons)
            .AddSlot("uncommon", uncommons)
            .AddSlot("rare", rares, new SlotUpgrade(1, 8, mythics, new PityRule(Key(CounterKey), threshold)))
            .Build();
    }
}
