using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;

// ---------------------------------------------------------------------------------------------
// 08 — Testing your content, without hunting for seeds
//
// Covers all of Fortuitous.Scenarios: scripted and extreme random sources, the provenance
// assertions, and the recording collection that is the only way to see an N+1 regression.
//
// Everything below is written the way a real xUnit test would be, minus the attributes.
// ---------------------------------------------------------------------------------------------

var catalogue = new CatalogueBuilder()
    .WithRarityLadder(Tiers.Common, Tiers.Uncommon, Tiers.Rare, Tiers.Mythic)
    .AddSet(Sets.Emberfall, "Emberfall", set => set
        .AddCard(new("ember-001"), "Ember Moth", Tiers.Common)
        .AddCard(new("ember-002"), "Cinder Vole", Tiers.Common)
        .AddCard(new("ember-003"), "Ash Newt", Tiers.Common)
        .AddCard(new("ember-010"), "Kiln Warden", Tiers.Uncommon)
        .AddCard(new("ember-011"), "Flue Serpent", Tiers.Uncommon)
        .AddCard(new("ember-020"), "Forge Herald", Tiers.Rare)
        .AddCard(new("ember-021"), "Slag Colossus", Tiers.Rare)
        .AddCard(new("ember-030"), "Ignis, the First Flame", Tiers.Mythic)
        .AddCard(new("ember-090"), "Ignis, Unbound", Tiers.Secret))
    .Build();

var builder = new PackDefinitionBuilder(catalogue, "Emberfall Booster");
var emberfall = CardFilter.Any.FromSet(Sets.Emberfall);

var commons = builder.Pool("commons", emberfall.Rarity(Tiers.Common));
var secrets = new SlotUpgrade(1, 3, builder.Pool("secrets", emberfall.Rarity(Tiers.Secret)), null, null);
var mythics = new SlotUpgrade(
    1,
    8,
    builder.Pool("mythics", emberfall.Rarity(Tiers.Mythic)),
    new PityRule(Pity.Mythic, threshold: 4),
    secrets);

var pack = builder
    .AddSlots(2, "common", commons)
    .AddSlot("uncommon", builder.Pool("uncommons", emberfall.Rarity(Tiers.Uncommon)))
    .AddSlot("rare", builder.Pool("rares", emberfall.Rarity(Tiers.Rare)), mythics)
    .Build();

Section("Force a mechanic without caring which card results");

// A test that hard-codes "seed 48291 produces a mythic" is unreadable, and breaks the moment
// anybody adds a card. State the OUTCOME you want instead.
Test("the upgrade fires when every roll comes in lowest", () =>
{
    var result = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysLowest);

    OpeningResultAssert.Upgraded(result, slotIndex: 3);
    OpeningResultAssert.UpgradedToTier(result, slotIndex: 3, tier: 2);   // all the way up the chain
});

Test("the upgrade never fires when every roll comes in highest", () =>
{
    var result = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysHighest);

    OpeningResultAssert.NotUpgraded(result, slotIndex: 3);
    OpeningResultAssert.Provenance(result, slotIndex: 3, slotName: "rare", poolName: "rares");
});

Section("Script the draws directly, in the engine's draw order");

// Per slot: one upgrade roll per tier of the chain that is REACHED, then the selection roll.
Test("a scripted opening produces exactly the pack the script describes", () =>
{
    //                                    v-- slot 0 selection (3 commons)
    //                                       v-- slot 1 selection
    //                                          v-- slot 2 selection (2 uncommons)
    //                                             v-- slot 3, tier 1 roll: 0 of 8 fires
    //                                                v-- slot 3, tier 2 roll: 2 of 3 misses
    //                                                   v-- slot 3 selection (1 mythic)
    var script = new ScriptedRandomSource(0, 1, 0, 0, 2, 0);
    var result = PackOpener.Open(pack, OpeningContext.Empty, script);

    OpeningResultAssert.CardCount(result, 4);
    OpeningResultAssert.CardIdsInSlotOrder(
        result,
        new CardId("ember-001"),
        new CardId("ember-002"),
        new CardId("ember-010"),
        new CardId("ember-030"));
    OpeningResultAssert.UpgradedToTier(result, 3, tier: 1);

    Note($"the script was consumed exactly: {script.Consumed} draws");
});

Test("a missed first tier means the second is never rolled", () =>
{
    // Only three draws for the last slot's worth of work: the tier-1 roll misses, so there is
    // no tier-2 roll at all, and the slot takes its selection from its own pool.
    var script = new ScriptedRandomSource(0, 0, 0, 7, 1);
    var result = PackOpener.Open(pack, OpeningContext.Empty, script);

    OpeningResultAssert.UpgradedToTier(result, 3, tier: 0);
    Note($"{script.Consumed} draws, not 6 — the chain stopped at the first miss");
});

Test("a script out of step with the engine fails LOUDLY", () =>
{
    // Two values where the engine needs five. A silent zero-fill would quietly test something
    // else, and would keep passing after a change to the draw order.
    var script = new ScriptedRandomSource(0, 0);

    try
    {
        PackOpener.Open(pack, OpeningContext.Empty, script);
        throw new OpeningAssertionException("expected the exhausted script to throw");
    }
    catch (InvalidOperationException error)
    {
        Note(error.Message);
    }
});

Test("an out-of-range scripted value fails LOUDLY too", () =>
{
    // 9 is not a legal answer to a 1-in-8 roll, so the script has drifted.
    var script = new ScriptedRandomSource(0, 0, 0, 9, 0);

    try
    {
        PackOpener.Open(pack, OpeningContext.Empty, script);
        throw new OpeningAssertionException("expected the out-of-range value to throw");
    }
    catch (InvalidOperationException error)
    {
        Note(error.Message);
    }
});

Section("Assertions phrased in domain terms, not indices");

Test("bad-luck protection pays out on the fourth attempt", () =>
{
    // Three misses stand; the threshold is four. AlwaysHighest guarantees the roll misses, so
    // the only thing that can produce an upgrade here is the guarantee.
    var context = new OpeningContext(CardCollections.Empty, PityCounters.From((Pity.Mythic, 3u)));
    var result = PackOpener.Open(pack, context, RandomSources.AlwaysHighest);

    OpeningResultAssert.UpgradedByPity(result, slotIndex: 3);
    OpeningResultAssert.PityMisses(result, Pity.Mythic, 0);   // firing resets it
});

Test("duplicate protection is reported on the card it touched", () =>
{
    var context = new OpeningContext(
        CardCollections.Owning(new CardId("ember-001"), new CardId("ember-002")),
        PityCounters.None,
        DuplicateProtection.ExcludeOwned);

    var result = PackOpener.Open(pack, context, RandomSources.AlwaysLowest);

    OpeningResultAssert.DuplicateProtection(result, 0, DuplicateProtectionOutcome.Applied);
    OpeningResultAssert.NoDuplicatesOf(result, new CardId("ember-001"), new CardId("ember-002"));
});

Test("two openings from the same inputs match on cards AND provenance", () =>
{
    var context = new OpeningContext(
        CardCollections.Owning(new CardId("ember-001")),
        PityCounters.From((Pity.Mythic, 2u)),
        DuplicateProtection.PreferNew(3));

    // Matches compares the cards, the pool each came from, the upgrade source and the tier —
    // so two openings that reached the same pool by different routes are NOT equal.
    OpeningResultAssert.Matches(
        PackOpener.Open(pack, context, new Xoshiro256StarStar(99)),
        PackOpener.Open(pack, context, new Xoshiro256StarStar(99)));
});

Test("an assertion that does not hold explains itself", () =>
{
    try
    {
        var result = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysHighest);
        OpeningResultAssert.Upgraded(result, slotIndex: 3);
        throw new InvalidOperationException("expected the assertion to fail");
    }
    catch (OpeningAssertionException error)
    {
        Note(error.Message);
    }
});

Section("Measuring a rate over many openings");

// The check worth running against a published odds sheet: open a lot of packs and compare.
var results = new List<OpeningResult>();
var random = new Xoshiro256StarStar(seed: 20260831);
var upgrades = 0;
var deepUpgrades = 0;

// Carry the counters forward, exactly as a product would. Measuring with OpeningContext.Empty
// would restart every guarantee at zero misses and report the roll's rate alone — a simulation
// that quietly answers a different question than the one asked.
var running = PityCounters.None;

for (var i = 0; i < 20000; i++)
{
    var result = PackOpener.Open(pack, new OpeningContext(CardCollections.Empty, running), random);
    running = result.UpdatedPityCounters;
    results.Add(result);

    if (result.Cards[3].UpgradeTier >= 1)
    {
        upgrades++;
    }

    if (result.Cards[3].UpgradeTier == 2)
    {
        deepUpgrades++;
    }
}

// Authored as 1 in 8, but a pity rule at 4 makes the observed rate HIGHER than the roll alone
// — which is exactly what a guarantee is for, and exactly the sort of thing worth measuring
// rather than assuming.
Console.WriteLine($"  tier 1 or better : {upgrades,6} / 20000  = 1 in {20000.0 / upgrades:F2}");
Console.WriteLine("                     authored as 1 in 8, but guaranteed by the 4th attempt —");
Console.WriteLine("                     so the guarantee, not the roll, sets the observed rate.");
Console.WriteLine();
Console.WriteLine($"  tier 2           : {deepUpgrades,6} / 20000  = 1 in {20000.0 / deepUpgrades:F2}");
Console.WriteLine($"                     1 in 3 OF THOSE ({(double)upgrades / deepUpgrades:F2} measured), not 1 in 3 of all packs.");
Console.WriteLine();

var counts = OpeningResultAssert.CountByCardId(results);

Console.WriteLine("  CountByCardId over the same 20,000 openings:");

foreach (var card in catalogue.Cards)
{
    if (counts.TryGetValue(card.Id, out var count))
    {
        Console.WriteLine($"    {card.Id.Value,-12} {count,7}");
    }
}

Section("RecordingCardCollection: seeing an N+1 that no result would reveal");

// The engine must ask a collection about a POOL, once, rather than about each candidate card.
// Nothing in an OpeningResult would ever show the difference — but against a real database it
// is the difference between one query and hundreds per pack.
var recording = new RecordingCardCollection(new CardId("ember-001"), new CardId("ember-020"));
recording.Add(new CardId("ember-002"), count: 3);

var protectedContext = new OpeningContext(recording, PityCounters.None, DuplicateProtection.ExcludeOwned);
PackOpener.Open(pack, protectedContext, RandomSources.AlwaysLowest);

Console.WriteLine($"  collection questioned {recording.Calls} time(s) for a 4-slot pack");
Console.WriteLine($"  batch sizes: {string.Join(", ", recording.BatchSizes)}  <- pool sizes, not 1s");
Console.WriteLine();
Console.WriteLine("  Two of the four slots share the commons pool, and the pack touched three");
Console.WriteLine("  pools in total. One question per POOL per opening, asked outside the");
Console.WriteLine("  selection loop — a run of 1s here would be the N+1 this exists to catch.");

recording.ResetCalls();

// AddOpening grows the collection with what a pack dealt, which is the loop a real product runs.
var box = new RecordingCardCollection();

for (var i = 0; i < 5; i++)
{
    var result = PackOpener.Open(
        pack,
        new OpeningContext(box, PityCounters.None, DuplicateProtection.ExcludeOwned),
        random);

    box.AddOpening(result);
}

Console.WriteLine();
Console.WriteLine($"  after 5 packs added back: {box}");
Console.WriteLine($"  calls since ResetCalls on the other collection: {recording.Calls}");

Console.WriteLine();
Console.WriteLine($"{Passed} passed, {Failed} failed.");
Console.WriteLine();
Console.WriteLine("Next: 09-interactive-console (an app you can drive), then");
Console.WriteLine("      10-real-product-validation (a real product, checked against published odds).");

return Failed == 0 ? 0 : 1;

void Test(string name, Action body)
{
    Notes.Clear();

    try
    {
        body();
        Passed++;
        Console.WriteLine($"  PASS  {name}");
    }
    catch (Exception error)
    {
        Failed++;
        Console.WriteLine($"  FAIL  {name}");
        Console.WriteLine($"        {error.Message}");
    }

    foreach (var note in Notes)
    {
        Console.WriteLine($"        -> {Wrap(note)}");
    }
}

// Buffered rather than written straight out, so the verdict for a test always precedes
// whatever that test wanted to show.
static void Note(string text) => Notes.Add(text);

static void Section(string title)
{
    Console.WriteLine();
    Console.WriteLine($"== {title} ".PadRight(95, '='));
    Console.WriteLine();
}

static string Wrap(string text)
{
    var lines = new List<string>();
    var line = string.Empty;

    foreach (var word in text.Split(' '))
    {
        if (line.Length + word.Length > 78)
        {
            lines.Add(line);
            line = string.Empty;
        }

        line = line.Length == 0 ? word : $"{line} {word}";
    }

    lines.Add(line);
    return string.Join("\n           ", lines);
}

internal partial class Program
{
    private static int Passed { get; set; }

    private static int Failed { get; set; }

    private static List<string> Notes { get; } = new();
}

/// <summary>Every set, named once.</summary>
static class Sets
{
    public static readonly SetId Emberfall = new("emberfall");
}

/// <summary>Every rarity tier, named once.</summary>
static class Tiers
{
    public static readonly Rarity Common = new("common");
    public static readonly Rarity Uncommon = new("uncommon");
    public static readonly Rarity Rare = new("rare");
    public static readonly Rarity Mythic = new("mythic");
    public static readonly Rarity Secret = new("secret");
}

/// <summary>Persisted counter keys: rename a field freely, never its text.</summary>
static class Pity
{
    public static readonly PityCounterKey Mythic = new("mythic");
}
