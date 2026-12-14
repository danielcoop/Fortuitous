using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;

// ---------------------------------------------------------------------------------------------
// 01 — Hello, pack
//
// The whole library in one file: define some cards, define a pack, open it.
// Everything else in examples/ is this, with one idea at a time added to it.
// ---------------------------------------------------------------------------------------------

// 1. A CATALOGUE is the content: sets of printings, and a ladder saying which rarity outranks
//    which. A card carries a rarity *label*. It does not carry a pull probability — that lives
//    in the pack, which is what lets you rebalance an economy without touching card data.
var catalogue = new CatalogueBuilder()
    .WithRarityLadder("common", "uncommon", "rare", "mythic")
    .AddSet("emberfall", "Emberfall", set => set
        .AddCard("ember-001", "Ember Moth", "common")
        .AddCard("ember-002", "Cinder Vole", "common")
        .AddCard("ember-003", "Ash Newt", "common")
        .AddCard("ember-010", "Kiln Warden", "uncommon")
        .AddCard("ember-011", "Flue Serpent", "uncommon")
        .AddCard("ember-020", "Forge Herald", "rare")
        .AddCard("ember-021", "Slag Colossus", "rare")
        .AddCard("ember-030", "Ignis, the First Flame", "mythic"))
    .Build();

// 2. A PACK is an ordered list of slots. Each slot draws from a pool, and a pool is built by
//    filtering the catalogue. Scope every filter to a set: a catalogue holds every set your game
//    has ever shipped, and an unscoped filter would quietly reach into all of them.
var builder = new PackDefinitionBuilder(catalogue, "Emberfall Booster");
var emberfall = CardFilter.Any.FromSet("emberfall");

var pack = builder
    .AddSlots(3, "common", builder.Pool("commons", emberfall.Rarity("common")))
    .AddSlot("uncommon", builder.Pool("uncommons", emberfall.Rarity("uncommon")))
    .AddSlot(
        "rare",
        builder.Pool("rares", emberfall.Rarity("rare")),

        // "1 in 4 rare slots is a mythic instead." The odds live here, on the slot.
        new SlotUpgrade(1, 4, builder.Pool("mythics", emberfall.Rarity("mythic"))))
    .Build();

// 3. OPENING is a pure function of (pack, context, generator). There is no hidden state: the
//    player arrives on the context, and anything that changed leaves on the result.
var result = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed: 2));

Console.WriteLine($"{result.Pack.Name}, seed 2");
Console.WriteLine();

foreach (var opened in result.Cards)
{
    // Every card knows where it came from: which slot, which pool, and whether the slot's
    // upgrade fired. That is what a reveal sequence, an analytics event, or a "why did I get
    // this?" support ticket is built from.
    var mark = opened.WasUpgraded ? "  <- upgraded!" : string.Empty;

    Console.WriteLine(
        $"  [{opened.SlotIndex}] {opened.SlotName,-9} {opened.Card.Rarity.Value,-9} " +
        $"{opened.Card.Name}{mark}");
}

Console.WriteLine();
Console.WriteLine("Same seed, same content, same cards - on any machine, in any process.");
Console.WriteLine("Run it again: the output above will not change.");
Console.WriteLine();

// Slots are independent by design, so two common slots CAN deal the same card. That is a
// deliberate decision rather than an oversight — 03-filters-and-pools shows the opt-in pool
// property that turns it off the way a physical booster does.
Console.WriteLine("Next: 02-catalogue-and-identity.");
