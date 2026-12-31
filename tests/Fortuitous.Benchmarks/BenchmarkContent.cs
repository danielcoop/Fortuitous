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
/// uncommon slots and a rare slot that upgrades.
/// </para>
/// </remarks>
internal static class BenchmarkContent
{
    internal static readonly SetId Set = new("blb");

    internal static readonly PityCounterKey MythicCounter = new("mythic");

    private static readonly VariantDescriptor Foil = new("foil");

    private const string FoilSuffix = "-foil";

    private static class Tiers
    {
        internal static readonly Rarity Common = new("common");
        internal static readonly Rarity Uncommon = new("uncommon");
        internal static readonly Rarity Rare = new("rare");
        internal static readonly Rarity Mythic = new("mythic");
    }

    internal static Catalogue Catalogue()
    {
        return new CatalogueBuilder()
            .WithRarityLadder(Tiers.Common, Tiers.Uncommon, Tiers.Rare, Tiers.Mythic)
            .AddSet(Set, "Benchmark Set", set =>
            {
                Add(set, "c", Tiers.Common, 81);
                Add(set, "u", Tiers.Uncommon, 100);
                Add(set, "r", Tiers.Rare, 60);
                Add(set, "m", Tiers.Mythic, 20);
            })
            .Build();
    }

    /// <summary>A booster with <paramref name="commonSlots"/> slots sharing one common pool.</summary>
    /// <remarks>
    /// The slot count is a parameter so that a benchmark can show what sharing a pool costs. The
    /// reshaped pool is built once per opening, so extra slots should add almost nothing.
    /// </remarks>
    internal static PackDefinition Booster(Catalogue catalogue, int commonSlots, bool repeatCommons = true)
    {
        var builder = new PackDefinitionBuilder(catalogue, "Booster");

        var commonFilter = CardFilter.Any.FromSet(Set).Rarity(Tiers.Common);
        var commons = repeatCommons
            ? builder.Pool("commons", commonFilter)
            : builder.PoolBuilder("commons").AddAll(commonFilter).WithoutReplacement().Build();
        var uncommons = builder.Pool("uncommons", CardFilter.Any.FromSet(Set).Rarity(Tiers.Uncommon));
        var rares = builder.Pool("rares", CardFilter.Any.FromSet(Set).Rarity(Tiers.Rare));
        var mythics = builder.Pool("mythics", CardFilter.Any.FromSet(Set).Rarity(Tiers.Mythic));

        return builder
            .AddSlots(commonSlots, "common", commons)
            .AddSlots(3, "uncommon", uncommons)
            .AddSlot("rare", rares, new SlotUpgrade(1, 7, mythics, new PityRule(MythicCounter, 20)))
            .Build();
    }

    /// <summary>The same set with a foil of every card, so 522 printings.</summary>
    internal static Catalogue CatalogueWithFoils()
    {
        return new CatalogueBuilder()
            .WithRarityLadder(Tiers.Common, Tiers.Uncommon, Tiers.Rare, Tiers.Mythic)
            .AddSet(Set, "Benchmark Set", set =>
            {
                Add(set, "c", Tiers.Common, 81, foils: true);
                Add(set, "u", Tiers.Uncommon, 100, foils: true);
                Add(set, "r", Tiers.Rare, 60, foils: true);
                Add(set, "m", Tiers.Mythic, 20, foils: true);
            })
            .Build();
    }

    /// <summary>
    /// The booster a physical product would have: commons that never repeat, and a foil slot that
    /// draws from every foil in the set. Twelve slots.
    /// </summary>
    internal static PackDefinition RealisticBooster(Catalogue catalogue)
    {
        var builder = new PackDefinitionBuilder(catalogue, "Realistic Booster");
        var plain = CardFilter.Any.FromSet(Set).WithoutVariant();

        var commons = builder.PoolBuilder("commons").AddAll(plain.Rarity(Tiers.Common)).WithoutReplacement().Build();
        var uncommons = builder.Pool("uncommons", plain.Rarity(Tiers.Uncommon));
        var rares = builder.Pool("rares", plain.Rarity(Tiers.Rare));
        var mythics = builder.Pool("mythics", plain.Rarity(Tiers.Mythic));
        var foils = builder.Pool("foils", CardFilter.Any.FromSet(Set).Variant(Foil));

        return builder
            .AddSlots(7, "common", commons)
            .AddSlots(3, "uncommon", uncommons)
            .AddSlot("rare", rares, new SlotUpgrade(1, 7, mythics, new PityRule(MythicCounter, 20)))
            .AddSlot("foil", foils)
            .Build();
    }

    /// <summary>A collection owning a share of every rarity, so protection has work to do.</summary>
    /// <remarks>
    /// An empty collection makes duplicate protection cost almost nothing — there is nothing to
    /// exclude — and a complete one makes it exhaust immediately. Half-owned is where it does the
    /// most work, which is the honest place to measure it.
    /// </remarks>
    internal static ICardCollection HalfOwned(bool foils = false)
    {
        var owned = new List<KeyValuePair<CardId, int>>();

        Own(owned, "c", 81);
        Own(owned, "u", 100);
        Own(owned, "r", 60);
        Own(owned, "m", 20);

        if (foils)
        {
            Own(owned, "c", 81, FoilSuffix);
            Own(owned, "u", 100, FoilSuffix);
            Own(owned, "r", 60, FoilSuffix);
            Own(owned, "m", 20, FoilSuffix);
        }

        return CardCollections.FromCounts(owned);
    }

    private static void Add(SetBuilder set, string prefix, Rarity rarity, int count, bool foils = false)
    {
        for (var i = 1; i <= count; i++)
        {
            set.AddCard(new CardId($"{Set}-{prefix}{i}"), $"Card {prefix}{i}", rarity);

            if (foils)
            {
                set.AddCard(new CardId($"{Set}-{prefix}{i}{FoilSuffix}"), $"Card {prefix}{i}", rarity, variant: Foil);
            }
        }
    }

    private static void Own(List<KeyValuePair<CardId, int>> owned, string prefix, int count, string suffix = "")
    {
        for (var i = 1; i <= count; i += 2)
        {
            owned.Add(new KeyValuePair<CardId, int>(new CardId($"{Set}-{prefix}{i}{suffix}"), 1));
        }
    }
}
