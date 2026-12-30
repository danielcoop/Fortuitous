using System.Collections.Generic;
using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;

// ---------------------------------------------------------------------------------------------
// 06 — Determinism, and replaying an opening you did not run
//
// Covers: the four terms of the determinism contract, the replay record, verifying an opening
// server-side, sharing seeds rather than generators, and plugging in your own generator.
// ---------------------------------------------------------------------------------------------

var catalogue = new CatalogueBuilder()
    .WithRarityLadder(Tiers.Common, Tiers.Uncommon, Tiers.Rare, Tiers.Mythic)
    .AddSet(Sets.Emberfall, "Emberfall", set => set
        .AddCard(new("ember-001"), "Ember Moth", Tiers.Common)
        .AddCard(new("ember-002"), "Cinder Vole", Tiers.Common)
        .AddCard(new("ember-003"), "Ash Newt", Tiers.Common)
        .AddCard(new("ember-004"), "Soot Finch", Tiers.Common)
        .AddCard(new("ember-010"), "Kiln Warden", Tiers.Uncommon)
        .AddCard(new("ember-011"), "Flue Serpent", Tiers.Uncommon)
        .AddCard(new("ember-020"), "Forge Herald", Tiers.Rare)
        .AddCard(new("ember-021"), "Slag Colossus", Tiers.Rare)
        .AddCard(new("ember-030"), "Ignis, the First Flame", Tiers.Mythic))
    .Build();

var builder = new PackDefinitionBuilder(catalogue, "Emberfall Booster");
var emberfall = CardFilter.Any.FromSet(Sets.Emberfall);

var pack = builder
    .AddSlots(3, "common", builder.Pool("commons", emberfall.Rarity(Tiers.Common)))
    .AddSlot("uncommon", builder.Pool("uncommons", emberfall.Rarity(Tiers.Uncommon)))
    .AddSlot(
        "rare",
        builder.Pool("rares", emberfall.Rarity(Tiers.Rare)),
        new SlotUpgrade(1, 4, builder.Pool("mythics", emberfall.Rarity(Tiers.Mythic)),
            new PityRule(Pity.Mythic, threshold: 5)))
    .Build();

Section("The contract has FOUR terms, not one");

// same seed + same content + same algorithm version + same CONTEXT -> same result.
//
// The fourth term is the one people forget. Duplicate protection reshapes a pool before the
// selection roll, which changes the pool's total weight, which changes the bound handed to the
// generator. A seed alone is not enough to replay an opening.
//
// Content is the term nothing can see: patch a pool and every saved seed means something else.
// Core owns no content, so it cannot identify it — but it records an id you supply, the same
// way it records the algorithm id, so a replay can refuse on a mismatch.
const string ContentVersion = "emberfall-2026.08";

var context = new OpeningContext(
    CardCollections.Owning(new CardId("ember-001"), new CardId("ember-020")),
    PityCounters.From((Pity.Mythic, 3u)),
    DuplicateProtection.ExcludeOwned)
    .WithContentId(ContentVersion);

const ulong Seed = 20260831;

var first = PackOpener.Open(pack, context, new Xoshiro256StarStar(Seed));
var again = PackOpener.Open(pack, context, new Xoshiro256StarStar(Seed));

Console.WriteLine($"  seed {Seed}, run once  : {Cards(first)}");
Console.WriteLine($"  seed {Seed}, run twice : {Cards(again)}");
Console.WriteLine($"  identical{new string(' ', 15)}: {Cards(first) == Cards(again)}");
Console.WriteLine();

// Change ONE term of the context and the same seed is a different opening. This is the contract
// working, not an exception to it.
var otherPlayer = new OpeningContext(
    CardCollections.Owning(new CardId("ember-002"), new CardId("ember-020")),
    PityCounters.From((Pity.Mythic, 3u)),
    DuplicateProtection.ExcludeOwned);

Console.WriteLine($"  same seed, other player: {Cards(PackOpener.Open(pack, otherPlayer, new Xoshiro256StarStar(Seed)))}");
Console.WriteLine();
Console.WriteLine("  So: persist the CONTEXT alongside the seed, or you cannot replay.");

Section("The generator is specified, and says which one it is");

// Core ships its own PRNG rather than using System.Random, whose seeded sequence Microsoft
// explicitly declines to guarantee across .NET versions. A seed persisted today has to mean the
// same thing in three years.
var random = new Xoshiro256StarStar(Seed);

Console.WriteLine($"  AlgorithmId  {random.AlgorithmId}");
Console.WriteLine($"  raw draws    {random.Next()}, {random.Next()}, {random.Next()}");
Console.WriteLine($"  bounded      {new Xoshiro256StarStar(Seed).NextBounded(6)} (0..5, unbiased " +
                  "by rejection rather than by modulo)");
Console.WriteLine();
Console.WriteLine("  The algorithm id is stamped onto every result. It exists so a replay can");
Console.WriteLine("  REFUSE rather than silently diverge once the generator has moved on.");

Section("Share seeds, never a generator");

// A generator is mutable: every draw advances it. Share one between openings — the natural move
// when it is registered as a singleton in a web app — and each pack depends on every pack opened
// through it before, in whatever order the requests arrived. The opening still looks fine; it
// just no longer belongs to any seed you could have saved.
var shared = new Xoshiro256StarStar(Seed);
PackOpener.Open(pack, OpeningContext.Empty, shared);
var secondThroughShared = PackOpener.Open(pack, OpeningContext.Empty, shared);
var replayedFromSeed = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(Seed));

Console.WriteLine($"  2nd opening, shared generator : {Cards(secondThroughShared)}");
Console.WriteLine($"  replayed from its seed        : {Cards(replayedFromSeed)}");
Console.WriteLine($"  identical                     : {Cards(secondThroughShared) == Cards(replayedFromSeed)}");
Console.WriteLine();

// What to share instead is a SeedSource: thread-safe, fine as a singleton, and it hands out a
// fresh unpredictable seed per opening. Persist the seed, and build a generator from it for that
// opening alone. (The seed itself is random, so it is not printed: the point is the comparison.)
var seeds = new SeedSource();
var freshSeed = seeds.Next();
var opened = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(freshSeed));
var replayed = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(freshSeed));

Console.WriteLine($"  seed from SeedSource, replayed: identical {Cards(opened) == Cards(replayed)}");
Console.WriteLine();
Console.WriteLine("  Register the SeedSource as a singleton. Never register the generator.");

Section("The replay record: what the engine actually read");

// Naively, replaying an opening means reproducing the player's entire collection as it stood —
// unbounded, and absurd to store per opening for a mature player. But the engine only ever asks
// about the pools it touched, so what actually influenced the outcome is small and bounded by
// pack size.
// Nullable on the type, never null in practice: PackOpener.Open always supplies one, and the
// nullability exists only for a result built by hand rather than by the engine.
OpeningReplayRecord record = first.ReplayRecord!;

Console.WriteLine($"  AlgorithmId       {record.AlgorithmId}");
Console.WriteLine($"  ContentId         {record.ContentId}");
Console.WriteLine($"  PityCountersRead  {Counters(record.PityCountersRead)}   <- as READ, not as updated");
Console.WriteLine($"  UpdatedCounters   {Counters(first.UpdatedPityCounters)}   <- what to store for next time");
Console.WriteLine();
Console.WriteLine("  Ownership the opening read, per pool:");

foreach (PoolOwnership pool in record.Ownership)
{
    var entries = pool.Owned.Count == 0
        ? "(nothing owned)"
        : string.Join(", ", pool.Owned.Select((OwnedEntry e) => $"{e.Card.Value} x{e.Count}"));

    Console.WriteLine($"    {pool.PoolName,-12} {entries}");
}

Console.WriteLine();
Console.WriteLine("  Note the record holds only pools this pack TOUCHED, and only the cards in them");
Console.WriteLine("  the player owned. Replay becomes \"store a handful of ids\" instead of");
Console.WriteLine("  \"snapshot the player\".");

Section("Verifying an opening server-side");

// The shape of a server-side check: the client sends what it claims happened, the server
// re-runs it from the persisted inputs and compares. Everything needed is either the caller's
// by construction (pack, seed) or on the record.
var claim = new StoredOpening(
    PackName: pack.Name,
    Seed: Seed,
    AlgorithmId: record.AlgorithmId,
    ContentId: record.ContentId,
    OwnedIds: new[] { new CardId("ember-001"), new CardId("ember-020") },
    CountersAsRead: new[] { (Pity.Mythic, 3u) },
    Protection: DuplicateProtection.ExcludeOwned,
    Cards: first.Cards.Select(c => c.Card.Id.Value).ToArray());

Console.WriteLine($"  claimed: {string.Join(" ", claim.Cards)}");
Console.WriteLine($"  verdict: {Verify(claim)}");

// Tamper with one card and the verification fails.
var tampered = claim with { Cards = new[] { "ember-030", "ember-030", "ember-030", "ember-011", "ember-021" } };
Console.WriteLine();
Console.WriteLine($"  claimed: {string.Join(" ", tampered.Cards)}");
Console.WriteLine($"  verdict: {Verify(tampered)}");

// A record stamped by a generator the server does not run is refused rather than replayed.
var wrongAlgorithm = claim with { AlgorithmId = "xoshiro256**/2" };
Console.WriteLine();
Console.WriteLine($"  stamped: {wrongAlgorithm.AlgorithmId}");
Console.WriteLine($"  verdict: {Verify(wrongAlgorithm)}");

// So is one opened against content the server no longer serves. Without the id, this replay
// would run against today's pools and report a mismatch — or worse, a coincidental match.
var oldContent = claim with { ContentId = "emberfall-2026.06" };
Console.WriteLine();
Console.WriteLine($"  content: {oldContent.ContentId}");
Console.WriteLine($"  verdict: {Verify(oldContent)}");

Section("Bringing your own generator");

// IRandomSource asks for one thing: a bounded draw. Deriving from RandomSource instead gives
// you the unbiased reduction for free and asks only for raw 64 bits.
//
// Your generator MUST report its own algorithm id. A source that borrowed another's id would
// stamp every opening with a lie, and the failure would surface years later when somebody tried
// to replay one.
var custom = new SplitMix64(Seed);
var fromCustom = PackOpener.Open(pack, context, custom);

Console.WriteLine($"  {custom.AlgorithmId,-16} {Cards(fromCustom)}");
Console.WriteLine($"  {random.AlgorithmId,-16} {Cards(first)}");
Console.WriteLine();
Console.WriteLine("  Same seed, same content, same context, different generator: a different");
Console.WriteLine($"  opening, and the record says so ({fromCustom.ReplayRecord!.AlgorithmId}).");

Console.WriteLine();
Console.WriteLine("Next: 07-json-content.");

string Verify(StoredOpening stored)
{
    // Refuse rather than replay: the same seed against a different generator is a different
    // opening wearing the same number.
    if (stored.AlgorithmId != new Xoshiro256StarStar(0).AlgorithmId)
    {
        return $"REFUSED — recorded under '{stored.AlgorithmId}', this server runs " +
               $"'{new Xoshiro256StarStar(0).AlgorithmId}'";
    }

    // Likewise for content: the same seed against patched pools is a different opening.
    if (stored.ContentId != ContentVersion)
    {
        return $"REFUSED — opened against content '{stored.ContentId}', this server serves " +
               $"'{ContentVersion}'";
    }

    var replayContext = new OpeningContext(
        CardCollections.Owning(stored.OwnedIds),
        PityCounters.From(stored.CountersAsRead),
        stored.Protection);

    var replayed = PackOpener.Open(pack, replayContext, new Xoshiro256StarStar(stored.Seed));
    var actual = replayed.Cards.Select(c => c.Card.Id.Value).ToArray();

    return actual.SequenceEqual(stored.Cards)
        ? "verified"
        : $"MISMATCH — replay produced {string.Join(" ", actual)}";
}

static string Cards(OpeningResult result) =>
    string.Join(" ", result.Cards.Select(c => c.Card.Id.Value.Replace("ember-", string.Empty)));

static string Counters(PityCounters counters) =>
    counters.Keys.Count == 0
        ? "(none)"
        : string.Join(" ", counters.Keys.Select(k => $"{k}={counters.MissesFor(k)}"));

static void Section(string title)
{
    Console.WriteLine();
    Console.WriteLine($"== {title} ".PadRight(95, '='));
    Console.WriteLine();
}

/// <summary>What a consumer would persist in order to replay one opening later.</summary>
/// <remarks>
/// Core deliberately does not define this type. Bundling pack id, seed, context and result into
/// one sealed envelope would require core to have opinions about how packs and players are
/// identified in your system — which is persistence policy, and core owns none. It hands back
/// the pieces; assembling them is yours.
/// </remarks>
internal sealed record StoredOpening(
    string PackName,
    ulong Seed,
    string AlgorithmId,
    string? ContentId,
    CardId[] OwnedIds,
    (PityCounterKey Key, uint Misses)[] CountersAsRead,
    DuplicateProtection Protection,
    string[] Cards);

/// <summary>
/// A second generator, to show that the seam is real: derive from <see cref="RandomSource"/> and
/// supply raw 64-bit output.
/// </summary>
/// <remarks>
/// SplitMix64, which core also uses to seed xoshiro. Note the distinct algorithm id — that is
/// not decoration. Every result this produces is stamped with it, so an opening from this
/// generator can never be mistaken for one that replays under xoshiro.
/// </remarks>
internal sealed class SplitMix64 : RandomSource
{
    private ulong _state;

    internal SplitMix64(ulong seed) => _state = seed;

    public override string AlgorithmId => "splitmix64/1";

    public override ulong Next()
    {
        unchecked
        {
            _state += 0x9E3779B97F4A7C15UL;
            var z = _state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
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
}

/// <summary>Persisted counter keys: rename a field freely, never its text.</summary>
static class Pity
{
    public static readonly PityCounterKey Mythic = new("mythic");
}
