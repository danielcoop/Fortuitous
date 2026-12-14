using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Packs;

namespace Fortuitous.Benchmarks;

/// <summary>
/// Content sized like a real product, so the numbers mean something.
/// </summary>
/// <remarks>
/// Deliberately not the test suite's eight-card catalogue. The cost §10 asks about scales with
/// pool size — duplicate protection walks a pool and rebuilds it — and a pool of three commons
/// would report that the cost is nothing.
/// <para>
/// The shape is M5's: 81 commons, 100 uncommons, 60 rares, 20 mythics, seven common slots, three
/// uncommon slots and a rare slot that upgrades. Those seven common slots sharing one pool are
/// the redundancy §10 records — each rebuilds the same reshaped pool from the same ownership
/// snapshot.
/// </para>
/// </remarks>
internal static class BenchmarkContent
{
    internal const string SetId = "blb";

    internal const string MythicCounter = "mythic";

    internal static Catalogue Catalogue()
    {
        return new CatalogueBuilder()
            .WithRarityLadder("common", "uncommon", "rare", "mythic")
            .AddSet(SetId, "Benchmark Set", set =>
            {
                Add(set, "c", "common", 81);
                Add(set, "u", "uncommon", 100);
                Add(set, "r", "rare", 60);
                Add(set, "m", "mythic", 20);
            })
            .Build();
    }

    /// <summary>A booster with <paramref name="commonSlots"/> slots sharing one common pool.</summary>
    /// <remarks>
    /// The slot count is a parameter because it is the axis the §10 question turns on: if the
    /// redundant rebuild matters, cost per pack rises with slots sharing a pool rather than
    /// staying flat.
    /// </remarks>
    internal static PackDefinition Booster(Catalogue catalogue, int commonSlots)
    {
        var builder = new PackDefinitionBuilder(catalogue, "Booster");

        var commons = builder.Pool("commons", CardFilter.Any.FromSet(SetId).Rarity("common"));
        var uncommons = builder.Pool("uncommons", CardFilter.Any.FromSet(SetId).Rarity("uncommon"));
        var rares = builder.Pool("rares", CardFilter.Any.FromSet(SetId).Rarity("rare"));
        var mythics = builder.Pool("mythics", CardFilter.Any.FromSet(SetId).Rarity("mythic"));

        return builder
            .AddSlots(commonSlots, "common", commons)
            .AddSlots(3, "uncommon", uncommons)
            .AddSlot("rare", rares, new SlotUpgrade(1, 7, mythics, new PityRule(MythicCounter, 20)))
            .Build();
    }

    /// <summary>A collection owning a share of every rarity, so protection has work to do.</summary>
    /// <remarks>
    /// An empty collection makes duplicate protection cost almost nothing — there is nothing to
    /// exclude — and a complete one makes it exhaust immediately. Half-owned is where it does the
    /// most work, which is the honest place to measure it.
    /// </remarks>
    internal static ICardCollection HalfOwned()
    {
        var owned = new List<KeyValuePair<CardId, int>>();

        Own(owned, "c", 81);
        Own(owned, "u", 100);
        Own(owned, "r", 60);
        Own(owned, "m", 20);

        return CardCollections.FromCounts(owned);
    }

    private static void Add(SetBuilder set, string prefix, string rarity, int count)
    {
        for (var i = 1; i <= count; i++)
        {
            set.AddCard($"{SetId}-{prefix}{i}", $"Card {prefix}{i}", rarity);
        }
    }

    private static void Own(List<KeyValuePair<CardId, int>> owned, string prefix, int count)
    {
        for (var i = 1; i <= count; i += 2)
        {
            owned.Add(new KeyValuePair<CardId, int>(new CardId($"{SetId}-{prefix}{i}"), 1));
        }
    }
}
