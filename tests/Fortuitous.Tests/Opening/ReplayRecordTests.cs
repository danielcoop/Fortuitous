using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests.Opening;

/// <summary>
/// The replay record (ARCHITECTURE §5.4) and the pack-declared pity keys that go with it (§4.2).
/// </summary>
public class ReplayRecordTests
{
    private const string CounterKey = "mythic";

    [Fact]
    public void Every_opening_is_stamped_with_the_algorithm_that_produced_it()
    {
        var pack = TestContent.Booster(TestContent.Catalogue());

        var result = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed: 1));

        // Without this, §5.1's promise that the algorithm version travels with persisted seeds
        // is true of nothing: a replay against a changed generator would produce different cards
        // rather than refusing.
        Assert.Equal("xoshiro256**/1", result.ReplayRecord!.AlgorithmId);
    }

    [Fact]
    public void A_scripted_opening_is_visibly_not_replayable()
    {
        var pack = TestContent.Booster(TestContent.Catalogue());

        var result = PackOpener.Open(pack, OpeningContext.Empty, new ScriptedRandomSource(0, 0, 0, 0, 7, 0));

        // The id says what made it. An opening stamped 'scripted/1' did not come from a seed and
        // cannot be replayed from one, and that should be obvious from the record alone.
        Assert.Equal("scripted/1", result.ReplayRecord!.AlgorithmId);
    }

    [Fact]
    public void Forced_sources_report_themselves_too()
    {
        var pack = TestContent.Booster(TestContent.Catalogue());

        Assert.Equal(
            "always-lowest/1",
            PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysLowest).ReplayRecord!.AlgorithmId);

        Assert.Equal(
            "always-highest/1",
            PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysHighest).ReplayRecord!.AlgorithmId);
    }

    [Fact]
    public void No_policy_means_no_ownership_was_read()
    {
        var pack = TestContent.Booster(TestContent.Catalogue());
        var collection = new RecordingCardCollection(Id("bulbasaur"));

        var result = PackOpener.Open(pack, new OpeningContext(collection), RandomSources.AlwaysLowest);

        // The record reports what was read, and with no duplicate protection nothing was.
        Assert.Empty(result.ReplayRecord!.Ownership);
        Assert.Equal(0, collection.Calls);
    }

    [Fact]
    public void The_record_holds_the_snapshot_that_influenced_the_draw()
    {
        var catalogue = TestContent.Catalogue();
        var pack = TestContent.Booster(catalogue);

        var context = new OpeningContext(
            CardCollections.Owning(Id("bulbasaur"), Id("bulbasaur"), Id("charizard")),
            duplicateProtection: DuplicateProtection.ExcludeOwned);

        var record = PackOpener.Open(pack, context, RandomSources.AlwaysHighest).ReplayRecord!;

        // Three distinct pools were drawn from, so three snapshots, in the order asked.
        Assert.Equal(new[] { "common", "uncommon", "rare" }, record.Ownership.Select(o => o.PoolName));

        var commons = record.Ownership[0];
        Assert.Equal(new[] { "bulbasaur" }, commons.Owned.Select(o => o.Card.Value));
        Assert.Equal(2, commons.Owned[0].Count);

        // Only what the pool contains: charizard is owned but is not a common, so it is absent
        // from the commons snapshot and present in the rare one.
        Assert.Equal(new[] { "charizard" }, record.Ownership[2].Owned.Select(o => o.Card.Value));
    }

    [Fact]
    public void The_snapshot_is_bounded_by_the_pack_not_by_the_collection()
    {
        var catalogue = TestContent.Catalogue();
        var pack = TestContent.Booster(catalogue);

        // A player who owns everything in a much larger catalogue than this pack touches.
        var context = new OpeningContext(
            CardCollections.Owning(catalogue.Cards.Select(c => c.Id).ToArray()),
            duplicateProtection: DuplicateProtection.ExcludeOwned);

        var record = PackOpener.Open(pack, context, RandomSources.AlwaysHighest).ReplayRecord!;

        var recorded = record.Ownership.Sum(o => o.Owned.Count);

        // This is what makes replay storable at all: the record is the size of the pools the
        // pack touched, not the size of the player.
        Assert.Equal(7, recorded);
        Assert.True(recorded < catalogue.Cards.Count + 1);
    }

    [Fact]
    public void Snapshot_entries_follow_pool_order_not_collection_order()
    {
        var catalogue = TestContent.Catalogue();
        var pack = TestContent.Booster(catalogue);

        // Named in an order deliberately unlike the pool's.
        var context = new OpeningContext(
            CardCollections.Owning(Id("squirtle"), Id("bulbasaur")),
            duplicateProtection: DuplicateProtection.ExcludeOwned);

        var record = PackOpener.Open(pack, context, RandomSources.AlwaysHighest).ReplayRecord!;

        // The pool's own entry order, so two machines produce identical records (§5.3).
        Assert.Equal(new[] { "bulbasaur", "squirtle" }, record.Ownership[0].Owned.Select(o => o.Card.Value));
    }

    [Fact]
    public void The_record_holds_the_counters_read_not_the_counters_written()
    {
        var pack = ProtectedBooster();
        var context = new OpeningContext(pityCounters: PityCounters.From((Key(CounterKey), 2u)));

        var result = PackOpener.Open(pack, context, RandomSources.AlwaysHighest);

        // Inputs on the record, outputs on the result. Replaying needs the former.
        Assert.Equal(2u, result.ReplayRecord!.PityCountersRead.MissesFor(Key(CounterKey)));
        Assert.Equal(3u, result.UpdatedPityCounters.MissesFor(Key(CounterKey)));
    }

    [Fact]
    public void Counters_standing_at_zero_are_omitted_rather_than_recorded()
    {
        var pack = ProtectedBooster();

        var result = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysHighest);

        // Absent and zero mean the same thing to MissesFor, so recording zeroes would only make
        // the record bigger. PackDefinition.PityCounterKeys is what names the keys a pack reads.
        Assert.Empty(result.ReplayRecord!.PityCountersRead.Keys);
        Assert.Equal(0u, result.ReplayRecord.PityCountersRead.MissesFor(Key(CounterKey)));
    }

    [Fact]
    public void A_pack_declares_the_counter_keys_it_advances()
    {
        var pack = ProtectedBooster();

        // The point of exposing these: a consumer can check at load time that the keys a pack
        // expects are the keys their storage holds. A typo reads as zero misses forever, and a
        // guarantee that never arrives is indistinguishable from bad luck.
        Assert.Equal(new[] { Key(CounterKey) }, pack.PityCounterKeys);
    }

    [Fact]
    public void A_pack_with_no_pity_rules_declares_no_keys()
    {
        Assert.Empty(TestContent.Booster(TestContent.Catalogue()).PityCounterKeys);
    }

    [Fact]
    public void Slots_sharing_a_key_declare_it_once()
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Two Rare Slots");
        var scope = CardFilter.Any.FromSet(TestContent.SetId);
        var upgrade = new SlotUpgrade(
            1, 8,
            builder.Pool("mythic", scope.Rarity("mythic")),
            new PityRule(Key(CounterKey), threshold: 4));

        var pack = builder.AddSlots(2, "rare", builder.Pool("rare", scope.Rarity("rare")), upgrade).Build();

        Assert.Equal(new[] { Key(CounterKey) }, pack.PityCounterKeys);
    }

    [Fact]
    public void Declared_keys_follow_slot_order()
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Two Guarantees");
        var scope = CardFilter.Any.FromSet(TestContent.SetId);
        var mythics = builder.Pool("mythic", scope.Rarity("mythic"));
        var rares = builder.Pool("rare", scope.Rarity("rare"));

        var pack = builder
            .AddSlot("uncommon", builder.Pool("uncommon", scope.Rarity("uncommon")),
                new SlotUpgrade(1, 4, rares, new PityRule(Key("zzz-first-slot"), threshold: 3)))
            .AddSlot("rare", rares, new SlotUpgrade(1, 8, mythics, new PityRule(Key("aaa-second-slot"), threshold: 5)))
            .Build();

        // Slot order, not sorted order: it is the order an author reading the pack expects, and
        // nothing selects on it.
        Assert.Equal(new[] { Key("zzz-first-slot"), Key("aaa-second-slot") }, pack.PityCounterKeys);
    }

    [Fact]
    public void A_consumer_can_detect_a_mismatched_counter_key()
    {
        var pack = ProtectedBooster();

        // The validation the exposure exists to enable, as a consumer would write it.
        var stored = PityCounters.From((Key("mythics"), 4u));
        var unknown = pack.PityCounterKeys.Where(k => !stored.Keys.Contains(k)).ToArray();

        Assert.Equal(new[] { Key("mythic") }, unknown);
    }

    private static PackDefinition ProtectedBooster()
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Protected Booster");
        var scope = CardFilter.Any.FromSet(TestContent.SetId);

        return builder
            .AddSlot("rare", builder.Pool("rare", scope.Rarity("rare")),
                new SlotUpgrade(1, 8, builder.Pool("mythic", scope.Rarity("mythic")),
                    new PityRule(Key(CounterKey), threshold: 6)))
            .Build();
    }
}
