using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;

// ---------------------------------------------------------------------------------------------
// 01: Hello, pack
//
// The whole library in one file: define some cards, define a pack, open it. The other examples each
// add to this.
//
// Names used more than once - sets, tiers, counter keys - are declared once, at the bottom of this
// file. Every authoring method takes a typed value, so a set id cannot land where a rarity belongs.
// ---------------------------------------------------------------------------------------------

// 1. A CATALOGUE is the content: sets of printings, and a ladder saying which rarity outranks
//    which. A card carries a rarity *label*. It does not carry a pull probability. That lives
//    in the pack, so you can change the odds without touching card data.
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
        .AddCard(new("ember-030"), "Ignis, the First Flame", Tiers.Mythic))
    .Build();

// 2. A PACK is an ordered list of slots. Each slot draws from a pool, and a pool is built by
//    filtering the catalogue. Scope every filter to a set: a catalogue holds every set your game
//    has ever shipped, and a filter with no set would match cards from all of them.
var builder = new PackDefinitionBuilder(catalogue, "Emberfall Booster");
var emberfall = CardFilter.Any.FromSet(Sets.Emberfall);

var pack = builder
    .AddSlots(3, "common", builder.Pool("commons", emberfall.Rarity(Tiers.Common)))
    .AddSlot("uncommon", builder.Pool("uncommons", emberfall.Rarity(Tiers.Uncommon)))
    .AddSlot(
        "rare",
        builder.Pool("rares", emberfall.Rarity(Tiers.Rare)),

        // "1 in 4 rare slots is a mythic instead." The odds live here, on the slot.
        new SlotUpgrade(1, 4, builder.Pool("mythics", emberfall.Rarity(Tiers.Mythic))))
    .Build();

// 3. OPENING is a pure function of (pack, context, generator). There is no hidden state. The
//    player arrives on the context, and anything that changed leaves on the result.
var result = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed: 2));

Console.WriteLine($"{result.Pack.Name}, seed 2");
Console.WriteLine();

foreach (var opened in result.Cards)
{
    // Every card knows where it came from: which slot, which pool, and whether the slot's upgrade
    // fired. Use that for a reveal sequence, for analytics, or to answer "why did I get this?".
    var mark = opened.WasUpgraded ? "  <- upgraded!" : string.Empty;

    Console.WriteLine(
        $"  [{opened.SlotIndex}] {opened.SlotName,-9} {opened.Card.Rarity.Value,-9} " +
        $"{opened.Card.Name}{mark}");
}

Console.WriteLine();
Console.WriteLine("Same seed, same content, same cards - on any machine, in any process.");
Console.WriteLine("Run it again: the output above will not change.");
Console.WriteLine();

// Slots are independent, so two common slots CAN deal the same card. 03-filters-and-pools shows the
// pool setting that prevents it, as in a physical booster.
Console.WriteLine("Next: 02-catalogue-and-identity.");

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
