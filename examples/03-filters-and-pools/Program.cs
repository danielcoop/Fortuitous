using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;

// ---------------------------------------------------------------------------------------------
// 03 — Filters and pools
//
// Covers: every CardFilter axis, all three ways to author a pool, exact `1 in N` odds, reading
// the authored odds back out, and drawing without replacement.
// ---------------------------------------------------------------------------------------------

var catalogue = new CatalogueBuilder()
    .WithRarityLadder("common", "uncommon", "rare", "mythic")
    .AddSet("emberfall", "Emberfall", set => set
        .AddCard("ember-001", "Ember Moth", "common", tags: new[] { "insect" })
        .AddCard("ember-001f", "Ember Moth", "common", variant: "foil", tags: new[] { "insect" })
        .AddCard("ember-002", "Cinder Vole", "common", tags: new[] { "beast" })
        .AddCard("ember-003", "Ash Newt", "common", tags: new[] { "beast" })
        .AddCard("ember-004", "Soot Finch", "common", tags: new[] { "bird" })
        .AddCard("ember-010", "Kiln Warden", "uncommon", tags: new[] { "construct" })
        .AddCard("ember-011", "Flue Serpent", "uncommon", tags: new[] { "beast" })
        .AddCard("ember-020", "Forge Herald", "rare", tags: new[] { "construct", "chase" })
        .AddCard("ember-021", "Slag Colossus", "rare", tags: new[] { "construct" })
        .AddCard("ember-030", "Ignis, the First Flame", "mythic", abstractCard: "ignis")
        .AddCard("ember-030f", "Ignis, the First Flame", "mythic", variant: "foil", abstractCard: "ignis")
        .AddCard("ember-promo", "Emberfall Promo", "promo"))
    .AddSet("tidebreak", "Tidebreak", set => set
        .AddCard("tide-001", "Reef Moth", "common", tags: new[] { "insect" })
        .AddCard("tide-020", "Reef Herald", "rare", tags: new[] { "chase" }))
    .Build();

var emberfall = CardFilter.Any.FromSet("emberfall");

Section("Four filter axes. Within an axis, alternatives. Between axes, AND");

Show("everything", CardFilter.Any);
Show("one set", emberfall);
Show("one rarity", emberfall.Rarity("common"));
Show("two rarities (an alternative on one axis)", emberfall.Rarity("rare", "mythic"));
Show("a ladder comparison", emberfall.RarityAtLeast("rare"));
Show("an inclusive ladder range", emberfall.RarityBetween("uncommon", "rare"));
Show("only foils", emberfall.Variant("foil"));
Show("only base printings", emberfall.WithoutVariant());
Show("commons, foils excluded", emberfall.Rarity("common").WithoutVariant());
Show("by tag, across sets", CardFilter.Any.Tagged("chase"));
Show("two axes, ANDed", emberfall.Rarity("rare").Tagged("chase"));
Show("an unranked tier, reachable only by name", emberfall.Rarity("promo"));
Show("unranked never satisfies a comparison", emberfall.RarityAtLeast("common"));

Console.WriteLine();
Console.WriteLine("  A generated foil inherits its base card's rarity, so \"commons\" reaches");
Console.WriteLine("  ember-001f as well. WithoutVariant() is what a base-printing pool needs.");
Console.WriteLine();

// Matches answers the same question about a single card — useful when validating content
// rather than building a pool.
var mothFoil = Find("ember-001f");
Console.WriteLine($"  Matches(ember-001f, commons-without-foils) = " +
                  $"{emberfall.Rarity("common").WithoutVariant().Matches(mothFoil, catalogue.RarityLadder)}");
Console.WriteLine();

// Every rarity method also takes a Rarity, so tier names can live as constants in one place
// (Tiers, at the bottom of this file). A typo becomes a compile error rather than an empty pool,
// and unlike a C# enum, renaming a constant cannot silently stop it matching JSON content.
Show("typed: Rarity(Tiers.Rare, Tiers.Mythic)", emberfall.Rarity(Tiers.Rare, Tiers.Mythic));
Show("typed: RarityAtLeast(Tiers.Rare)", emberfall.RarityAtLeast(Tiers.Rare));
Show("typed: RarityBetween(Uncommon, Rare)", emberfall.RarityBetween(Tiers.Uncommon, Tiers.Rare));

// The authoring side takes the same constants, so content and filters cannot disagree on spelling.
var typedCatalogue = new CatalogueBuilder()
    .WithRarityLadder(Tiers.Uncommon, Tiers.Rare, Tiers.Mythic)
    .AddSet("typed", "Typed", set => set
        .AddCard("typed-001", "Lantern Keeper", Tiers.Rare)
        .AddCard("typed-002", "Cinder Crown", Tiers.Mythic))
    .Build();
Console.WriteLine($"  typed catalogue, RarityAtLeast(Tiers.Mythic): " +
                  string.Join(" ", CardFilter.Any.RarityAtLeast(Tiers.Mythic).SelectFrom(typedCatalogue).Select(c => c.Id.Value)));

Section("Three ways to author a pool");

var builder = new PackDefinitionBuilder(catalogue, "Emberfall Booster");

// (a) Filter, flat weight. Every match is equally likely.
var commons = builder.Pool("commons", emberfall.Rarity("common").WithoutVariant());
Describe("filter, flat weight", commons);

// (b) Explicit printings and weights, when the pool is small and hand-tuned.
var handTuned = builder.Pool(
    "hand-tuned",
    ("ember-020", 3u),
    ("ember-021", 1u));
Describe("explicit entries", handTuned);

// (c) Entry by entry, mixing named cards, filters and exact odds. PoolBuilder hands back a
//     CardPoolBuilder, which is the only authoring path that can express odds and a remainder.
CardPoolBuilder chaseEntries = builder.PoolBuilder("chase");

var chase = chaseEntries
    .Add("ember-030f", Odds.OneIn(24))                  // the foil mythic, exactly 1 in 24
    .Add("ember-030", Odds.OneIn(8))                    // the regular mythic, exactly 1 in 8
    .Rest(emberfall.Rarity("rare"))                     // rares share whatever is left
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
    .AddAll(emberfall.Rarity("common").WithoutVariant(), Odds.OneIn(5))
    .Rest(emberfall.Rarity("uncommon"))
    .Build();

Console.WriteLine();
Console.WriteLine($"  AddAll(filter, Odds.OneIn(5)): the four commons SHARE one fifth of the pool,");
Console.WriteLine($"  total weight {seasonal.TotalWeight}, first entry weight {seasonal.Entries[0].Weight}.");

Section("Drawing without replacement: what a physical booster does");

// Slots are independent, so three common slots over one pool can legitimately deal the same
// card three times. A real booster cannot: commons come off a print sheet. This is an opt-in
// POOL property, not a cross-slot rule — it reshapes the pool before the single selection roll,
// so it takes no extra draws and skews no authored weight.
var repeatable = builder.Pool("commons-repeatable", emberfall.Rarity("common").WithoutVariant());

var distinct = builder.PoolBuilder("commons-distinct")
    .AddAll(emberfall.Rarity("common").WithoutVariant())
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

CardDefinition Find(string cardId)
{
    catalogue.TryGetCard(new CardId(cardId), out var card);
    return card!;
}

static void Section(string title)
{
    Console.WriteLine();
    Console.WriteLine($"== {title} ".PadRight(95, '='));
    Console.WriteLine();
}

/// <summary>Tier names kept in one place; WithRarityLadder and AddCard take them too.</summary>
static class Tiers
{
    public static readonly Rarity Uncommon = new("uncommon");
    public static readonly Rarity Rare = new("rare");
    public static readonly Rarity Mythic = new("mythic");
}
