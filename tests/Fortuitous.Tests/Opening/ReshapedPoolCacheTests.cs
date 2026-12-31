using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests.Opening;

/// <summary>
/// Duplicate protection reshapes each pool once per opening and reuses the result (ARCHITECTURE
/// §10).
/// </summary>
/// <remarks>
/// <b>These tests check that the cache cannot change which cards are drawn.</b> The golden files do
/// that over whole packs. These check two things on their own: that a shared pool draws the same
/// cards as separate copies of it, and that a pool without replacement is never cached.
/// </remarks>
public class ReshapedPoolCacheTests
{
    private const string SetId = "base";

    /// <summary>
    /// Cached and uncached reshaping give the same cards.
    /// </summary>
    /// <remarks>
    /// The cache finds a pool by <i>identity</i>. A pack whose slots each have their own copy of
    /// the pool never uses it, so comparing the two packs for the same seed compares cached with
    /// uncached.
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
    /// A pool without replacement is never cached.
    /// </summary>
    /// <remarks>
    /// It changes after every draw. A cached copy would still hold the card that an earlier slot
    /// took.
    /// <para>
    /// With <see cref="RandomSources.AlwaysLowest"/>, every roll takes the first card left. A
    /// correct opening goes through the unowned commons in authoring order, and one that used a
    /// cached pool would give the first of them four times.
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

    /// <summary>The same, over many seeds.</summary>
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
    /// The outcome is cached with its pool, so every slot that shares the pool reports the same
    /// one.
    /// </summary>
    /// <remarks>
    /// <c>Exhausted</c> depends only on the pool and the collection, so slots cannot disagree about
    /// it. A pool that still holds something unowned reports <c>Applied</c> for every slot.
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
    /// The collection is asked once for each pool the opening drew from (§6).
    /// </summary>
    [Fact]
    public void The_collection_is_still_asked_once_per_pool()
    {
        var catalogue = Catalogue();
        var pack = SharedPoolBooster(catalogue, commonSlots: 7);
        var collection = new RecordingCardCollection(Id("base-c1"));
        var context = new OpeningContext(collection, duplicateProtection: DuplicateProtection.ExcludeOwned);

        PackOpener.Open(pack, context, RandomSources.AlwaysLowest);

        // Two pools: commons, drawn from seven times, and rares, once.
        Assert.Equal(2, collection.Calls);
        Assert.Equal(new[] { 6, 2 }, collection.BatchSizes);
    }

    /// <summary>
    /// An opening with no protection draws from the authored pools and caches nothing.
    /// </summary>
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

    /// <summary>Both policies reshape the pool, so both are tested.</summary>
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

    /// <summary>Every common slot draws from one pool object, so the cache is used.</summary>
    private static PackDefinition SharedPoolBooster(Catalogue catalogue, int commonSlots)
    {
        var builder = new PackDefinitionBuilder(catalogue, "Booster");

        return builder
            .AddSlots(commonSlots, "common", Commons(builder))
            .AddSlot("rare", Rares(builder))
            .Build();
    }

    /// <summary>
    /// The same pack, except that every common slot has its own copy of the pool.
    /// </summary>
    /// <remarks>
    /// The content, names and weights are identical, so the draws are too. The cache looks at
    /// identity, so this pack reshapes once per slot.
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
