using BenchmarkDotNet.Attributes;
using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;

namespace Fortuitous.Benchmarks;

/// <summary>
/// What opening a pack costs, in time and memory (ARCHITECTURE §10).
/// </summary>
/// <remarks>
/// <b>What is being asked:</b>
/// <list type="number">
/// <item>What an ordinary opening costs, in time and bytes, with no context at all.</item>
/// <item>What the context costs on top — pity counters and duplicate protection.</item>
/// <item>That slots sharing a protected pool share its cost, because it is reshaped once.</item>
/// <item>What a pool without replacement costs. It changes after every draw, so it cannot be
/// reused between slots.</item>
/// <item>What a booster like a physical product's costs, opened the way a game should.</item>
/// </list>
/// <para>
/// All but the realistic cases advance one generator across invocations, so that they measure
/// opening and not seeding. A game must not: it makes a generator for each opening, as the
/// realistic cases do.
/// </para>
/// </remarks>
[MemoryDiagnoser]
public class OpeningBenchmarks
{
    private Catalogue _catalogue = null!;
    private PackDefinition _standardBooster = null!;
    private PackDefinition _oneCommonSlot = null!;
    private PackDefinition _sevenCommonSlots = null!;
    private PackDefinition _withoutRepeats = null!;
    private PackDefinition _realisticBooster = null!;
    private OpeningContext _empty = null!;
    private OpeningContext _protectedContext = null!;
    private OpeningContext _pityOnly = null!;
    private OpeningContext _realisticContext = null!;
    private OpeningContext _realisticProtectedContext = null!;
    private IRandomSource _random = null!;
    private SeedSource _seeds = null!;

    [GlobalSetup]
    public void Setup()
    {
        _catalogue = BenchmarkContent.Catalogue();
        _standardBooster = BenchmarkContent.Booster(_catalogue, commonSlots: 7);
        _oneCommonSlot = BenchmarkContent.Booster(_catalogue, commonSlots: 1);
        _sevenCommonSlots = _standardBooster;
        _withoutRepeats = BenchmarkContent.Booster(_catalogue, commonSlots: 7, repeatCommons: false);
        _realisticBooster = BenchmarkContent.RealisticBooster(BenchmarkContent.CatalogueWithFoils());

        var collection = BenchmarkContent.HalfOwned();
        var counters = PityCounters.From((BenchmarkContent.MythicCounter, 5u));

        _empty = OpeningContext.Empty;
        _pityOnly = new OpeningContext(pityCounters: counters);
        _protectedContext = new OpeningContext(collection, counters, DuplicateProtection.PreferNew(3));
        _realisticContext = new OpeningContext(BenchmarkContent.HalfOwned(foils: true), counters);
        _realisticProtectedContext = new OpeningContext(
            BenchmarkContent.HalfOwned(foils: true), counters, DuplicateProtection.PreferNew(3));
        _random = new Xoshiro256StarStar(20260830);
        _seeds = new SeedSource();
    }

    /// <summary>The floor: eleven slots, no collection, no counters, no protection.</summary>
    [Benchmark(Baseline = true)]
    public OpeningResult Open_with_no_context() =>
        PackOpener.Open(_standardBooster, _empty, _random);

    /// <summary>Counters but no collection — the cost of pity alone, which consumes no draws.</summary>
    [Benchmark]
    public OpeningResult Open_with_pity_counters() =>
        PackOpener.Open(_standardBooster, _pityOnly, _random);

    /// <summary>
    /// The full context: half-owned collection, counters, and duplicate protection on every slot.
    /// </summary>
    [Benchmark]
    public OpeningResult Open_with_duplicate_protection() =>
        PackOpener.Open(_standardBooster, _protectedContext, _random);

    /// <summary>
    /// One slot drawing from the protected common pool.
    /// </summary>
    /// <remarks>
    /// Paired with <see cref="Open_seven_slots_sharing_a_protected_pool"/>. The reshaped pool is
    /// cached for the opening, so the two should differ by six ordinary draws and nothing else.
    /// </remarks>
    [Benchmark]
    public OpeningResult Open_one_slot_from_a_protected_pool() =>
        PackOpener.Open(_oneCommonSlot, _protectedContext, _random);

    /// <summary>Seven slots drawing from the same protected pool.</summary>
    [Benchmark]
    public OpeningResult Open_seven_slots_sharing_a_protected_pool() =>
        PackOpener.Open(_sevenCommonSlots, _protectedContext, _random);

    /// <summary>The standard booster, with commons that never repeat within a pack.</summary>
    [Benchmark]
    public OpeningResult Open_without_repeated_commons() =>
        PackOpener.Open(_withoutRepeats, _empty, _random);

    /// <summary>
    /// The same with duplicate protection, so each common slot reshapes the pool for both.
    /// </summary>
    [Benchmark]
    public OpeningResult Open_without_repeated_commons_with_protection() =>
        PackOpener.Open(_withoutRepeats, _protectedContext, _random);

    /// <summary>
    /// A booster like a physical product's: no repeated commons, a foil slot, a player with a
    /// collection and counters, and a new seed and generator for each opening.
    /// </summary>
    [Benchmark]
    public OpeningResult Open_realistic_booster() =>
        PackOpener.Open(_realisticBooster, _realisticContext, new Xoshiro256StarStar(_seeds.Next()));

    /// <summary>The realistic booster with duplicate protection on every slot.</summary>
    [Benchmark]
    public OpeningResult Open_realistic_booster_with_protection() =>
        PackOpener.Open(_realisticBooster, _realisticProtectedContext, new Xoshiro256StarStar(_seeds.Next()));
}
