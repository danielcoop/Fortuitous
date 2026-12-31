using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests.Opening;

/// <summary>
/// A realistic booster in one pack definition: a rare-or-mythic slot authored in <c>1 in N</c> odds
/// and limited to one set, with bad-luck protection and duplicate protection.
/// </summary>
public class RealisticBoosterTests
{
    private const string MythicCounter = "base:mythic";

    [Fact]
    public void The_whole_product_is_expressible_in_one_definition()
    {
        var catalogue = TestContent.TwoSetCatalogue();
        var pack = Booster(catalogue);

        Assert.Equal(5, pack.Slots.Count);
        Assert.Equal("Base Booster", pack.Name);

        // The chase slot: 1 in 8 on the roll, guaranteed by the twelfth attempt.
        var chase = pack.Slots[4].Upgrade!;
        Assert.Equal("1 in 8 -> base:chase (pity 'base:mythic' at 12)", chase.ToString());
    }

    [Fact]
    public void The_rare_slot_never_falls_below_rare_and_never_leaves_the_set()
    {
        var catalogue = TestContent.TwoSetCatalogue();
        var pack = Booster(catalogue);
        var ladder = catalogue.RarityLadder;

        for (ulong seed = 0; seed < 200; seed++)
        {
            var result = PackOpener.Open(pack, Fresh(), new Xoshiro256StarStar(seed));
            var chase = result.Cards[4];

            Assert.True(ladder.IsAtLeast(chase.Card.Rarity, new Rarity("rare")));
            Assert.All(result.Cards, c => Assert.Equal(TestContent.SetId, c.Card.Set.Value));
        }
    }

    [Fact]
    public void The_promo_never_leaks_into_a_rare_or_better_slot()
    {
        var catalogue = TestContent.TwoSetCatalogue();
        var pack = Booster(catalogue);

        for (ulong seed = 0; seed < 200; seed++)
        {
            var result = PackOpener.Open(pack, Fresh(), new Xoshiro256StarStar(seed));

            // "promo" is off the ladder, so no comparison filter can reach it.
            Assert.All(result.Cards, c => Assert.NotEqual("promo", c.Card.Rarity.Value));
        }
    }

    [Fact]
    public void The_chase_odds_read_back_as_authored()
    {
        var catalogue = TestContent.TwoSetCatalogue();
        var pool = ChasePool(catalogue);

        // Mewtwo was written as 1 in 4 of the chase pool, and the two rares share the rest. The
        // named card comes first, then the remainder.
        Assert.True(pool.TryGetOdds(0, out var mythic));
        Assert.True(pool.TryGetOdds(1, out var rare));
        Assert.Equal(Odds.OneIn(4), mythic);
        Assert.Equal(Odds.Ratio(3, 8), rare);
    }

    [Fact]
    public void A_player_opening_a_box_gets_the_guarantee_and_keeps_their_progress()
    {
        var catalogue = TestContent.TwoSetCatalogue();
        var pack = Booster(catalogue);
        var collection = new RecordingCardCollection();
        var counters = PityCounters.None;
        var pityUpgrades = 0;

        // Twenty-four packs, passing the collection and the counters on as a product would.
        // AlwaysHighest never rolls the upgrade, so every upgrade here comes from bad-luck
        // protection.
        for (var i = 0; i < 24; i++)
        {
            var context = new OpeningContext(collection, counters, DuplicateProtection.ExcludeOwned);
            var result = PackOpener.Open(pack, context, RandomSources.AlwaysHighest);

            counters = result.UpdatedPityCounters;
            collection.AddOpening(result);

            if (result.Cards[4].UpgradeSource == UpgradeSource.Pity)
            {
                pityUpgrades++;
            }

            Assert.True(counters.MissesFor(Key(MythicCounter)) < 12);
        }

        Assert.Equal(2, pityUpgrades);
    }

    [Fact]
    public void Duplicate_protection_reads_the_collection_as_it_was_when_the_pack_was_opened()
    {
        var catalogue = TestContent.TwoSetCatalogue();
        var pack = Booster(catalogue);
        var collection = new RecordingCardCollection();

        var context = new OpeningContext(collection, duplicateProtection: DuplicateProtection.ExcludeOwned);
        var result = PackOpener.Open(pack, context, RandomSources.AlwaysLowest);

        // The three common slots use one snapshot of what the player owned before the pack. A card
        // drawn earlier in the pack does not count as owned for later slots (§4.1).
        Assert.Equal("bulbasaur", result.Cards[0].Card.Id.Value);
        Assert.Equal("bulbasaur", result.Cards[1].Card.Id.Value);
        Assert.Equal("bulbasaur", result.Cards[2].Card.Id.Value);
    }

    [Fact]
    public void Protection_bites_on_the_next_pack_once_the_collection_has_been_updated()
    {
        var catalogue = TestContent.TwoSetCatalogue();
        var pack = Booster(catalogue);
        var collection = new RecordingCardCollection();

        var first = PackOpener.Open(
            pack,
            new OpeningContext(collection, duplicateProtection: DuplicateProtection.ExcludeOwned),
            RandomSources.AlwaysLowest);

        collection.AddOpening(first);

        var second = PackOpener.Open(
            pack,
            new OpeningContext(collection, duplicateProtection: DuplicateProtection.ExcludeOwned),
            RandomSources.AlwaysLowest);

        // The set has two commons. With bulbasaur now owned, the common slots take the other.
        Assert.Equal("bulbasaur", first.Cards[0].Card.Id.Value);
        Assert.Equal("charmander", second.Cards[0].Card.Id.Value);
        OpeningResultAssert.DuplicateProtection(second, 0, DuplicateProtectionOutcome.Applied);
    }

    [Fact]
    public void An_opening_replays_exactly_from_its_seed_and_context()
    {
        var catalogue = TestContent.TwoSetCatalogue();
        var pack = Booster(catalogue);

        var context = new OpeningContext(
            CardCollections.Owning(Id("bulbasaur"), Id("charizard")),
            PityCounters.From((Key(MythicCounter), 7u)),
            DuplicateProtection.PreferNew(3));

        var original = PackOpener.Open(pack, context, new Xoshiro256StarStar(seed: 20260829));
        var replay = PackOpener.Open(pack, context, new Xoshiro256StarStar(seed: 20260829));

        OpeningResultAssert.Matches(original, replay);
    }

    /// <summary>
    /// Three commons, one uncommon, and a rare-or-better chase slot upgrading 1 in 8 with bad-luck
    /// protection, all from one set of a two-set catalogue.
    /// </summary>
    private static PackDefinition Booster(Catalogue catalogue)
    {
        var builder = new PackDefinitionBuilder(catalogue, "Base Booster");
        var scope = CardFilter.Any.FromSet(TestContent.SetId);

        return builder
            .AddSlots(3, "common", builder.Pool("base:common", scope.Rarity("common")))
            .AddSlot("uncommon", builder.Pool("base:uncommon", scope.Rarity("uncommon")))
            .AddSlot(
                "rare",
                builder.Pool("base:rare", scope.Rarity("rare")),
                new SlotUpgrade(1, 8, ChasePool(catalogue), new PityRule(Key(MythicCounter), threshold: 12)))
            .Build();
    }

    private static CardPool ChasePool(Catalogue catalogue)
    {
        var scope = CardFilter.Any.FromSet(TestContent.SetId);

        // "1 in 4 of this slot is the mythic, the rest are rares". A filter picks the cards and
        // odds set their shares.
        return new CardPoolBuilder(catalogue, "base:chase")
            .Add("mewtwo", Odds.OneIn(4))
            .Rest(scope.RarityAtLeast("rare"))
            .Build();
    }

    private static OpeningContext Fresh() =>
        new OpeningContext(CardCollections.Empty, PityCounters.None, DuplicateProtection.None);
}
