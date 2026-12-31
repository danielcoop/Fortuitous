using BenchmarkDotNet.Attributes;
using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;

namespace Fortuitous.Benchmarks;

/// <summary>
/// The baseline ARCHITECTURE §10 has been asking for.
/// </summary>
/// <remarks>
/// §10's posture is that a low-allocation path is added only if measurement justifies it, and
/// that the redundant pool rebuilding M2 introduced is "recorded as a benchmark target so the
/// first measurement has something to confirm". This is that measurement.
/// <para>
/// <b>What is being asked.</b> Three things, in order of how much they would change:
/// </para>
/// <list type="number">
/// <item>What an ordinary opening costs, in time and bytes, with no context at all.</item>
/// <item>What the context costs on top — pity counters and duplicate protection.</item>
/// <item>Whether the redundant rebuild is visible: slots sharing a protected pool each rebuild
/// the same reshaped pool, so cost should rise with slot count if it matters.</item>
/// </list>
/// <para>
/// Every case opens the same content with the same generator, so the numbers are comparable
/// down the column. A fresh <see cref="Xoshiro256StarStar"/> per invocation would measure seeding
/// as well as opening; one generator advanced across invocations is what a real caller does.
/// </para>
/// </remarks>
[MemoryDiagnoser]
public class OpeningBenchmarks
{
    private Catalogue _catalogue = null!;
    private PackDefinition _standardBooster = null!;
    private PackDefinition _oneCommonSlot = null!;
    private PackDefinition _sevenCommonSlots = null!;
    private OpeningContext _empty = null!;
    private OpeningContext _protectedContext = null!;
    private OpeningContext _pityOnly = null!;
    private IRandomSource _random = null!;

    [GlobalSetup]
    public void Setup()
    {
        _catalogue = BenchmarkContent.Catalogue();
        _standardBooster = BenchmarkContent.Booster(_catalogue, commonSlots: 7);
        _oneCommonSlot = BenchmarkContent.Booster(_catalogue, commonSlots: 1);
        _sevenCommonSlots = _standardBooster;

        var collection = BenchmarkContent.HalfOwned();
        var counters = PityCounters.From((BenchmarkContent.MythicCounter, 5u));

        _empty = OpeningContext.Empty;
        _pityOnly = new OpeningContext(pityCounters: counters);
        _protectedContext = new OpeningContext(collection, counters, DuplicateProtection.PreferNew(3));
        _random = new Xoshiro256StarStar(20260830);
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
    /// Paired with <see cref="Open_seven_slots_sharing_a_protected_pool"/>. The difference between
    /// them is what the redundant rebuild costs: if reshaping were cached per pool, the two would
    /// differ by six ordinary draws and nothing else.
    /// </remarks>
    [Benchmark]
    public OpeningResult Open_one_slot_from_a_protected_pool() =>
        PackOpener.Open(_oneCommonSlot, _protectedContext, _random);

    /// <summary>Seven slots drawing from the same protected pool — the §10 redundancy.</summary>
    [Benchmark]
    public OpeningResult Open_seven_slots_sharing_a_protected_pool() =>
        PackOpener.Open(_sevenCommonSlots, _protectedContext, _random);
}
