using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;

// ---------------------------------------------------------------------------------------------
// 03 — Filters and pools
//
// Covers: every CardFilter axis, all three ways to author a pool, exact `1 in N` odds, reading
// the authored odds back out, and drawing without replacement.
//
// Names used more than once - sets, tiers, counter keys - are declared once, at the bottom of this
// file. Every authoring method takes a typed value, so a set id cannot land where a rarity belongs.
// ---------------------------------------------------------------------------------------------

var catalogue = new CatalogueBuilder()
    .WithRarityLadder(Tiers.Common, Tiers.Uncommon, Tiers.Rare, Tiers.Mythic)
    .AddSet(Sets.Emberfall, "Emberfall", set => set
        .AddCard(new("ember-001"), "Ember Moth", Tiers.Common, tags: [Tags.Insect])
        .AddCard(new("ember-001f"), "Ember Moth", Tiers.Common, variant: Variants.Foil, tags: [Tags.Insect])
        .AddCard(new("ember-002"), "Cinder Vole", Tiers.Common, tags: [Tags.Beast])
        .AddCard(new("ember-003"), "Ash Newt", Tiers.Common, tags: [Tags.Beast])
        .AddCard(new("ember-004"), "Soot Finch", Tiers.Common, tags: [Tags.Bird])
        .AddCard(new("ember-010"), "Kiln Warden", Tiers.Uncommon, tags: [Tags.Construct])
        .AddCard(new("ember-011"), "Flue Serpent", Tiers.Uncommon, tags: [Tags.Beast])
        .AddCard(new("ember-020"), "Forge Herald", Tiers.Rare, tags: [Tags.Construct, Tags.Chase])
        .AddCard(new("ember-021"), "Slag Colossus", Tiers.Rare, tags: [Tags.Construct])
        .AddCard(new("ember-030"), "Ignis, the First Flame", Tiers.Mythic, abstractCard: new("ignis"))
        .AddCard(new("ember-030f"), "Ignis, the First Flame", Tiers.Mythic, variant: Variants.Foil, abstractCard: new("ignis"))
        .AddCard(new("ember-promo"), "Emberfall Promo", Tiers.Promo))
    .AddSet(Sets.Tidebreak, "Tidebreak", set => set
        .AddCard(new("tide-001"), "Reef Moth", Tiers.Common, tags: [Tags.Insect])
        .AddCard(new("tide-020"), "Reef Herald", Tiers.Rare, tags: [Tags.Chase]))
    .Build();

var emberfall = CardFilter.Any.FromSet(Sets.Emberfall);

Section("Four filter axes. Within an axis, alternatives. Between axes, AND");

Show("everything", CardFilter.Any);
Show("one set", emberfall);
Show("one rarity", emberfall.Rarity(Tiers.Common));
Show("two rarities (an alternative on one axis)", emberfall.Rarity(Tiers.Rare, Tiers.Mythic));
Show("a ladder comparison", emberfall.RarityAtLeast(Tiers.Rare));
Show("an inclusive ladder range", emberfall.RarityBetween(Tiers.Uncommon, Tiers.Rare));
Show("only foils", emberfall.Variant(Variants.Foil));
Show("only base printings", emberfall.WithoutVariant());
Show("commons, foils excluded", emberfall.Rarity(Tiers.Common).WithoutVariant());
Show("by tag, across sets", CardFilter.Any.Tagged(Tags.Chase));
Show("two axes, ANDed", emberfall.Rarity(Tiers.Rare).Tagged(Tags.Chase));
Show("an unranked tier, reachable only by name", emberfall.Rarity(Tiers.Promo));
Show("unranked never satisfies a comparison", emberfall.RarityAtLeast(Tiers.Common));

Console.WriteLine();
Console.WriteLine("  A generated foil inherits its base card's rarity, so \"commons\" reaches");
Console.WriteLine("  ember-001f as well. WithoutVariant() is what a base-printing pool needs.");
Console.WriteLine();

// Matches answers the same question about a single card — useful when validating content
// rather than building a pool.
var mothFoil = catalogue.GetCard(new CardId("ember-001f"));
Console.WriteLine($"  Matches(ember-001f, commons-without-foils) = " +
                  $"{emberfall.Rarity(Tiers.Common).WithoutVariant().Matches(mothFoil, catalogue.RarityLadder)}");
Console.WriteLine();

// A type stops a set id being passed as a rarity. It cannot stop a rarity being misspelt, and a
// misspelt alternative is the quiet kind of wrong: the others still match, and the pool is simply
// missing a tier. So building a pool checks every name in its filter against the catalogue.
try
{
    new CardPoolBuilder(catalogue, "chase").AddAll(emberfall.Rarity(Tiers.Rare, new Rarity("mythc")));
}
catch (ArgumentException error)
{
    Console.WriteLine($"  a misspelt tier    {error.Message.Split(" (Parameter")[0]}");
}

Section("Three ways to author a pool");

var builder = new PackDefinitionBuilder(catalogue, "Emberfall Booster");

// (a) Filter, flat weight. Every match is equally likely.
var commons = builder.Pool("commons", emberfall.Rarity(Tiers.Common).WithoutVariant());
Describe("filter, flat weight", commons);

// (b) Explicit printings and weights, when the pool is small and hand-tuned.
var handTuned = builder.Pool(
    "hand-tuned",
    (new CardId("ember-020"), 3u),
    (new CardId("ember-021"), 1u));
Describe("explicit entries", handTuned);

// (c) Entry by entry, mixing named cards, filters and exact odds. PoolBuilder hands back a
//     CardPoolBuilder, which is the only authoring path that can express odds and a remainder.
CardPoolBuilder chaseEntries = builder.PoolBuilder("chase");

var chase = chaseEntries
    .Add(new CardId("ember-030f"), Odds.OneIn(24))      // the foil mythic, exactly 1 in 24
    .Add(new CardId("ember-030"), Odds.OneIn(8))        // the regular mythic, exactly 1 in 8
    .Rest(emberfall.Rarity(Tiers.Rare))                 // rares share whatever is left
    .Build();

Describe("odds, with a remainder", chase);

Section("Odds convert to integer weights EXACTLY, and read back out");

// No floating point anywhere: shares go over a common denominator and stay integers. That is
// what lets a pool report the odds it was authored with rather than an approximation of them.
for (var i = 0; i < chase.Entries.Count; i++)
{
    PoolEntry entry = chase.Entries[i];
    var authored = chase.TryGetOdds(i, out var odds) ? odds.ToString() : "(remainder)";

    Console.WriteLine($"  {entry.Card.Id.Value,-12} weight {entry.Weight,4} / {chase.TotalWeight}" +
                      $"   authored as {authored}");
}

Console.WriteLine();

var oneIn8 = Odds.OneIn(8);
var threeIn20 = Odds.Ratio(3, 20);

Console.WriteLine($"  Odds.OneIn(8)        -> {oneIn8}  numerator {oneIn8.Numerator}, denominator {oneIn8.Denominator}");
Console.WriteLine($"  Odds.Ratio(3, 20)    -> {threeIn20}  (not every share is a unit fraction)");
Console.WriteLine($"  TryGetOneIn on 1/8   -> {oneIn8.TryGetOneIn(out var n)}, n = {n}");
Console.WriteLine($"  TryGetOneIn on 3/20  -> {threeIn20.TryGetOneIn(out _)}");

// A filter can also take a *combined* share: "these four together are 1 in 5".
var seasonal = builder.PoolBuilder("seasonal")
    .AddAll(emberfall.Rarity(Tiers.Common).WithoutVariant(), Odds.OneIn(5))
    .Rest(emberfall.Rarity(Tiers.Uncommon))
    .Build();

Console.WriteLine();
Console.WriteLine($"  AddAll(filter, Odds.OneIn(5)): the four commons SHARE one fifth of the pool,");
Console.WriteLine($"  total weight {seasonal.TotalWeight}, first entry weight {seasonal.Entries[0].Weight}.");

Section("Drawing without replacement: what a physical booster does");

// Slots are independent, so three common slots over one pool can legitimately deal the same
// card three times. A real booster cannot: commons come off a print sheet. This is an opt-in
// POOL property, not a cross-slot rule — it reshapes the pool before the single selection roll,
// so it takes no extra draws and skews no authored weight.
var repeatable = builder.Pool("commons-repeatable", emberfall.Rarity(Tiers.Common).WithoutVariant());

var distinct = builder.PoolBuilder("commons-distinct")
    .AddAll(emberfall.Rarity(Tiers.Common).WithoutVariant())
    .WithoutReplacement()
    .Build();

Console.WriteLine($"  repeatable.DrawsWithoutReplacement = {repeatable.DrawsWithoutReplacement}");
Console.WriteLine($"  distinct.DrawsWithoutReplacement   = {distinct.DrawsWithoutReplacement}");
Console.WriteLine();

Console.WriteLine($"  {"seed",-6}{"with replacement",-34}without replacement");

for (ulong seed = 0; seed < 6; seed++)
{
    var withRepeats = Open(repeatable, seed);
    var withoutRepeats = Open(distinct, seed);

    Console.WriteLine($"  {seed,-6}{withRepeats,-34}{withoutRepeats}");
}

Console.WriteLine();
Console.WriteLine("  Turning it on changes the pool's total weight, and therefore the bound handed");
Console.WriteLine("  to the generator, so the same seed produces a different pack. That is why it is");
Console.WriteLine("  opt-in: leaving it off invalidates nothing anybody has already persisted.");

Console.WriteLine();
Console.WriteLine("Next: 04-slots-and-upgrades.");

string Open(CardPool pool, ulong seed)
{
    var pack = new PackDefinitionBuilder(catalogue, "Three commons")
        .AddSlots(3, "common", pool)
        .Build();

    var result = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed));

    return string.Join(" ", result.Cards.Select(c => c.Card.Id.Value.Replace("ember-", string.Empty)));
}

void Show(string label, CardFilter filter)
{
    var matched = filter.SelectFrom(catalogue);
    var names = matched.Count == 0
        ? "(nothing)"
        : string.Join(" ", matched.Select(c => c.Id.Value));

    Console.WriteLine($"  {label,-44}{matched.Count,3}  {names}");
}

static void Describe(string label, CardPool pool)
{
    Console.WriteLine($"  {label}");
    Console.WriteLine($"    {pool}");
    Console.WriteLine($"    {pool.Entries.Count} entries, total weight {pool.TotalWeight}, " +
                      $"{pool.CardIds.Count} card ids");
    Console.WriteLine();
}

static void Section(string title)
{
    Console.WriteLine();
    Console.WriteLine($"== {title} ".PadRight(95, '='));
    Console.WriteLine();
}

/// <summary>Every set, named once.</summary>
static class Sets
{
    public static readonly SetId Emberfall = new("emberfall");
    public static readonly SetId Tidebreak = new("tidebreak");
}

/// <summary>Every rarity tier, named once.</summary>
static class Tiers
{
    public static readonly Rarity Common = new("common");
    public static readonly Rarity Uncommon = new("uncommon");
    public static readonly Rarity Rare = new("rare");
    public static readonly Rarity Mythic = new("mythic");
    public static readonly Rarity Promo = new("promo");
}

/// <summary>Every finish, named once.</summary>
static class Variants
{
    public static readonly VariantDescriptor Foil = new("foil");
}

/// <summary>Every tag, named once.</summary>
static class Tags
{
    public static readonly Tag Insect = new("insect");
    public static readonly Tag Beast = new("beast");
    public static readonly Tag Bird = new("bird");
    public static readonly Tag Construct = new("construct");
    public static readonly Tag Chase = new("chase");
}
