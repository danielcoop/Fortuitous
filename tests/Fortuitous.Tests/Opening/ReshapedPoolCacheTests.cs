using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests.Opening;

/// <summary>
/// The reshaped-pool cache of ROADMAP M7 (ARCHITECTURE §10).
/// </summary>
/// <remarks>
/// Duplicate protection used to rebuild an identical reshaped pool once per protected slot, from
/// an ownership snapshot it had already taken — measured in M6 at roughly 38% of the time and
/// 36% of the allocation of a protected opening. The fix builds it once per pool per opening.
/// <para>
/// <b>A performance change in the selection path is a determinism risk</b>, so what these tests
/// pin is that nothing observable moved. The golden files already assert it across whole packs
/// under a protected, non-empty context; these assert the two properties a golden file cannot
/// isolate — that a shared pool draws exactly as unshared copies of it do, and that
/// without-replacement pools are excluded from the cache entirely.
/// </para>
/// </remarks>
public class ReshapedPoolCacheTests
{
    private const string SetId = "base";

    /// <summary>
    /// The differential test: cached and uncached reshaping produce the same cards.
    /// </summary>
    /// <remarks>
    /// The cache is keyed by pool <i>identity</i>, so a pack whose slots each hold their own
    /// equal-but-distinct pool object misses it on every slot and therefore runs exactly the
    /// pre-M7 code path. Opening both packs under the same seed compares the new behaviour
    /// against the old one directly, rather than against a recollection of it.
    /// </remarks>
    [Theory]
    [MemberData(nameof(Policies))]
    public void A_shared_pool_draws_exactly_as_unshared_copies_of_it_do(DuplicateProtection protection)
    {
        var catalogue = Catalogue();
        var shared = SharedPoolBooster(catalogue, commonSlots: 7);
        var copies = UnsharedPoolBooster(catalogue, commonSlots: 7);
        var context = new OpeningContext(HalfOwned(), duplicateProtection: protection);

        for (ulong seed = 0; seed < 250; seed++)
        {
            var cached = PackOpener.Open(shared, context, new Xoshiro256StarStar(seed));
            var uncached = PackOpener.Open(copies, context, new Xoshiro256StarStar(seed));

            Assert.Equal(Ids(uncached), Ids(cached));
            Assert.Equal(Outcomes(uncached), Outcomes(cached));
        }
    }

    /// <summary>
    /// The one place M5.1 and M7 interact, and the bug the cache could have introduced.
    /// </summary>
    /// <remarks>
    /// A without-replacement pool changes after every draw, so its reshaped form is per draw
    /// rather than per opening. Serving slot two the pool slot one drew from would put the card
    /// slot one took back on the table — a correctness bug wearing a performance change's
    /// clothes.
    /// <para>
    /// <see cref="RandomSources.AlwaysLowest"/> makes that visible rather than probable: every
    /// roll takes the first remaining entry, so a correct opening walks the unowned commons in
    /// authoring order and a stale one repeats the first of them four times.
    /// </para>
    /// </remarks>
    [Fact]
    public void A_without_replacement_pool_is_reshaped_per_draw_not_once_per_opening()
    {
        var catalogue = Catalogue();
        var pack = WithoutReplacementBooster(catalogue, commonSlots: 4);

        var context = new OpeningContext(
            new RecordingCardCollection(Id("base-c1"), Id("base-c2")),
            duplicateProtection: DuplicateProtection.ExcludeOwned);

        var result = PackOpener.Open(pack, context, RandomSources.AlwaysLowest);

        Assert.Equal(new[] { "base-c3", "base-c4", "base-c5", "base-c6" }, CommonSlotIds(result));
    }

    /// <summary>The same property over seeds rather than at one forced extreme.</summary>
    [Fact]
    public void A_protected_without_replacement_pool_still_never_repeats_a_card()
    {
        var catalogue = Catalogue();
        var pack = WithoutReplacementBooster(catalogue, commonSlots: 4);

        var context = new OpeningContext(
            new RecordingCardCollection(Id("base-c1"), Id("base-c2")),
            duplicateProtection: DuplicateProtection.PreferNew(4));

        for (ulong seed = 0; seed < 250; seed++)
        {
            var result = PackOpener.Open(pack, context, new Xoshiro256StarStar(seed));

            Assert.Equal(4, CommonSlotIds(result).Distinct(StringComparer.Ordinal).Count());
        }
    }

    /// <summary>
    /// The outcome is cached with the pool it describes, so every slot sharing a pool reports
    /// the same verdict — which is what a per-slot rebuild reported too.
    /// </summary>
    /// <remarks>
    /// Both directions matter. <c>Exhausted</c> is a property of the pool and the collection,
    /// never of the slot, so seven slots cannot disagree about it; and a pool still holding
    /// something unowned reports <c>Applied</c> on every one of them.
    /// </remarks>
    [Fact]
    public void Every_slot_sharing_a_pool_reports_the_same_protection_outcome()
    {
        var catalogue = Catalogue();
        var pack = SharedPoolBooster(catalogue, commonSlots: 7);

        var applied = PackOpener.Open(
            pack,
            new OpeningContext(HalfOwned(), duplicateProtection: DuplicateProtection.ExcludeOwned),
            RandomSources.AlwaysLowest);

        Assert.All(CommonSlotOutcomes(applied), o => Assert.Equal(DuplicateProtectionOutcome.Applied, o));

        var everything = new RecordingCardCollection(
            Id("base-c1"), Id("base-c2"), Id("base-c3"), Id("base-c4"), Id("base-c5"), Id("base-c6"));

        var exhausted = PackOpener.Open(
            pack,
            new OpeningContext(everything, duplicateProtection: DuplicateProtection.ExcludeOwned),
            RandomSources.AlwaysLowest);

        Assert.All(CommonSlotOutcomes(exhausted), o => Assert.Equal(DuplicateProtectionOutcome.Exhausted, o));
    }

    /// <summary>
    /// Caching the reshaped pool did not change how often the collection is questioned.
    /// </summary>
    /// <remarks>
    /// The ownership snapshot was already cached per pool before M7 — the redundancy was the
    /// rebuilding done <i>from</i> it — so this number must be exactly what it was: one bulk
    /// call per pool the opening actually drew from (§6).
    /// </remarks>
    [Fact]
    public void The_collection_is_still_asked_once_per_pool()
    {
        var catalogue = Catalogue();
        var pack = SharedPoolBooster(catalogue, commonSlots: 7);
        var collection = new RecordingCardCollection(Id("base-c1"));
        var context = new OpeningContext(collection, duplicateProtection: DuplicateProtection.ExcludeOwned);

        PackOpener.Open(pack, context, RandomSources.AlwaysLowest);

        // Two pools — commons, drawn from seven times, and rares once.
        Assert.Equal(2, collection.Calls);
        Assert.Equal(new[] { 6, 2 }, collection.BatchSizes);
    }

    /// <summary>An unprotected opening never builds a reshaped pool, so nothing is cached.</summary>
    /// <remarks>
    /// Guards the entry condition rather than the cache: it lives behind the same
    /// <c>Mode != None</c> check the reshaping did, so a pack opened without a policy must draw
    /// from its authored pools exactly as it always has.
    /// </remarks>
    [Fact]
    public void An_unprotected_opening_is_untouched()
    {
        var catalogue = Catalogue();
        var shared = SharedPoolBooster(catalogue, commonSlots: 7);
        var copies = UnsharedPoolBooster(catalogue, commonSlots: 7);

        for (ulong seed = 0; seed < 100; seed++)
        {
            var first = PackOpener.Open(shared, OpeningContext.Empty, new Xoshiro256StarStar(seed));
            var second = PackOpener.Open(copies, OpeningContext.Empty, new Xoshiro256StarStar(seed));

            Assert.Equal(Ids(second), Ids(first));
        }
    }

    /// <summary>Both policies reshape, so both have to survive being cached.</summary>
    public static TheoryData<DuplicateProtection> Policies() =>
        new TheoryData<DuplicateProtection>
        {
            DuplicateProtection.ExcludeOwned,
            DuplicateProtection.PreferNew(3),
        };

    private static string[] Ids(OpeningResult result) =>
        result.Cards.Select(c => c.Card.Id.Value).ToArray();

    private static string[] CommonSlotIds(OpeningResult result) =>
        result.Cards.Where(c => c.PoolName == "commons").Select(c => c.Card.Id.Value).ToArray();

    private static DuplicateProtectionOutcome[] Outcomes(OpeningResult result) =>
        result.Cards.Select(c => c.DuplicateProtection).ToArray();

    private static DuplicateProtectionOutcome[] CommonSlotOutcomes(OpeningResult result) =>
        result.Cards.Where(c => c.PoolName == "commons").Select(c => c.DuplicateProtection).ToArray();

    /// <summary>A collection owning half of the commons, where protection does the most work.</summary>
    private static ICardCollection HalfOwned() =>
        new RecordingCardCollection(Id("base-c1"), Id("base-c3"), Id("base-c5"));

    private static Catalogue Catalogue() =>
        new CatalogueBuilder()
            .WithRarityLadder("common", "rare")
            .AddSet(SetId, "Base Set", set => set
                .AddCard("base-c1", "Ember Moth", "common")
                .AddCard("base-c2", "Cinder Vole", "common")
                .AddCard("base-c3", "Ash Newt", "common")
                .AddCard("base-c4", "Soot Hare", "common")
                .AddCard("base-c5", "Flint Shrew", "common")
                .AddCard("base-c6", "Coal Finch", "common")
                .AddCard("base-r1", "Forge Herald", "rare")
                .AddCard("base-r2", "Kiln Warden", "rare"))
            .Build();

    /// <summary>Every common slot draws from one pool object — the cache path.</summary>
    private static PackDefinition SharedPoolBooster(Catalogue catalogue, int commonSlots)
    {
        var builder = new PackDefinitionBuilder(catalogue, "Booster");

        return builder
            .AddSlots(commonSlots, "common", Commons(builder))
            .AddSlot("rare", Rares(builder))
            .Build();
    }

    /// <summary>
    /// The same pack, except every common slot holds its own equal pool object.
    /// </summary>
    /// <remarks>
    /// Identical content, identical name, identical weights — and therefore identical draws. The
    /// only difference is reference identity, which is what the cache keys on, so this pack
    /// reshapes once per slot exactly as the code did before M7.
    /// </remarks>
    private static PackDefinition UnsharedPoolBooster(Catalogue catalogue, int commonSlots)
    {
        var builder = new PackDefinitionBuilder(catalogue, "Booster");

        for (var i = 0; i < commonSlots; i++)
        {
            builder.AddSlot("common", Commons(builder));
        }

        return builder.AddSlot("rare", Rares(builder)).Build();
    }

    private static PackDefinition WithoutReplacementBooster(Catalogue catalogue, int commonSlots)
    {
        var builder = new PackDefinitionBuilder(catalogue, "Booster");

        var commons = builder.PoolBuilder("commons")
            .AddAll(CardFilter.Any.FromSet(SetId).Rarity("common"))
            .WithoutReplacement()
            .Build();

        return builder
            .AddSlots(commonSlots, "common", commons)
            .AddSlot("rare", Rares(builder))
            .Build();
    }

    private static CardPool Commons(PackDefinitionBuilder builder) =>
        builder.Pool("commons", CardFilter.Any.FromSet(SetId).Rarity("common"));

    private static CardPool Rares(PackDefinitionBuilder builder) =>
        builder.Pool("rares", CardFilter.Any.FromSet(SetId).Rarity("rare"));
}
