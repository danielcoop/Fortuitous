using System.Collections.Generic;
using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;

// ---------------------------------------------------------------------------------------------
// 05 — The player: collections and duplicate protection
//
// Covers: ICardCollection and why it is bulk-shaped, the built-in collections, OwnedCards, all
// three duplicate-protection policies, what "exhausted" means, and cards limited to a print run.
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
        .AddCard(new("ember-021"), "Slag Colossus", Tiers.Rare))
    .Build();

var builder = new PackDefinitionBuilder(catalogue, "Emberfall Booster");
var emberfall = CardFilter.Any.FromSet(Sets.Emberfall);
var commons = builder.Pool("commons", emberfall.Rarity(Tiers.Common));

var pack = builder
    .AddSlots(3, "common", commons)
    .AddSlot("uncommon", builder.Pool("uncommons", emberfall.Rarity(Tiers.Uncommon)))
    .AddSlot("rare", builder.Pool("rares", emberfall.Rarity(Tiers.Rare)))
    .Build();

Section("ICardCollection is the whole of what the library asks of your storage");

// One method. Given the printings in a pool, which does this player own, and how many?
//
// It is BULK-SHAPED on purpose. If duplicate protection asked "do I own this?" once per
// candidate per slot, that would be an N+1 against your database executed inside the selection
// loop. The engine asks once per pool per opening instead, so a real implementation is a single
// `WHERE card_id IN (...)`.
var saveFile = new SaveFileCollection();
saveFile.Record(new CardId("ember-001"), 3);
saveFile.Record(new CardId("ember-002"), 1);
saveFile.Record(new CardId("ember-020"), 2);

Console.WriteLine("  A save-file-backed collection (see the bottom of this file):");
Console.WriteLine($"    asked about the commons pool ({commons.CardIds.Count} ids) ->");

var owned = saveFile.GetOwned(commons.CardIds);

Console.WriteLine($"      DistinctOwned  {owned.DistinctOwned}");
Console.WriteLine($"      Owns(001)      {owned.Owns(new CardId("ember-001"))}");
Console.WriteLine($"      CountOf(001)   {owned.CountOf(new CardId("ember-001"))}");
Console.WriteLine($"      CountOf(003)   {owned.CountOf(new CardId("ember-003"))}  (unowned reads as zero)");

Section("Collections and owned-card sets you do not have to write");

// For tests, prototypes and the "player owns nothing" case.
var nobody = CardCollections.Empty;
var someone = CardCollections.Owning(new CardId("ember-001"), new CardId("ember-002"));
var counted = CardCollections.FromCounts(new[]
{
    new KeyValuePair<CardId, int>(new CardId("ember-001"), 4),
    new KeyValuePair<CardId, int>(new CardId("ember-003"), 1),
});

Console.WriteLine($"  CardCollections.Empty        owns {nobody.GetOwned(commons.CardIds).DistinctOwned} of the commons");
Console.WriteLine($"  CardCollections.Owning(...)  owns {someone.GetOwned(commons.CardIds).DistinctOwned} of the commons");
Console.WriteLine($"  CardCollections.FromCounts   owns {counted.GetOwned(commons.CardIds).DistinctOwned}, " +
                  $"with {counted.GetOwned(commons.CardIds).CountOf(new CardId("ember-001"))} copies of ember-001");
Console.WriteLine();
Console.WriteLine($"  OwnedCards.None              {OwnedCards.None}");
Console.WriteLine($"  OwnedCards.Of(...)           {OwnedCards.Of(new CardId("ember-001"), new CardId("ember-004"))}");

Section("Three duplicate-protection policies");

// The Mode is a DuplicateProtectionMode, so a consumer can branch on the policy without
// string-matching what ToString() happened to produce.
foreach (var policy in new[] { DuplicateProtection.None, DuplicateProtection.ExcludeOwned, DuplicateProtection.PreferNew(4) })
{
    var explanation = policy.Mode switch
    {
        DuplicateProtectionMode.ExcludeOwned => "owned cards leave the pool entirely",
        DuplicateProtectionMode.PreferNew => $"unowned cards weighted up x{policy.Factor}, owned ones still possible",
        _ => "the pool is used exactly as authored",
    };

    Console.WriteLine($"  {policy,-16} Mode={policy.Mode,-14} {explanation}");
}

Section("The same seed, three policies: the context is an INPUT");

// This is the point most worth internalising. Protection reshapes the pool BEFORE the single
// selection roll, which changes the pool's total weight, which changes the bound handed to the
// generator. So the same seed under a different collection is a legitimately different opening
// — and replaying an opening means replaying the context alongside the seed.
var player = CardCollections.Owning(new CardId("ember-001"), new CardId("ember-002"), new CardId("ember-010"), new CardId("ember-020"));

Console.WriteLine("  player owns: ember-001, ember-002, ember-010, ember-020");
Console.WriteLine();
Console.WriteLine($"  {"policy",-24}{"cards drawn",-38}protection reported");

foreach (var (label, policy) in new (string, DuplicateProtection)[]
{
    ("None", DuplicateProtection.None),
    ("PreferNew(4)", DuplicateProtection.PreferNew(4)),
    ("ExcludeOwned", DuplicateProtection.ExcludeOwned),
})
{
    var context = new OpeningContext(player, PityCounters.None, policy);
    var result = PackOpener.Open(pack, context, new Xoshiro256StarStar(seed: 11));

    var cards = string.Join(" ", result.Cards.Select(c => c.Card.Id.Value.Replace("ember-", string.Empty)));
    var outcomes = string.Join(" ", result.Cards.Select(c => Abbreviate(c.DuplicateProtection)));

    Console.WriteLine($"  {label,-24}{cards,-38}{outcomes}");
}

Console.WriteLine();
Console.WriteLine("  n = NotApplied, A = Applied, X = Exhausted");

Section("Exhausted: the player already owns everything the slot could offer");

// ExcludeOwned cannot exclude everything, so when a pool is fully owned the engine draws
// anyway and SAYS SO on the card. Failing instead would turn a completed collection into an
// error, and silently dropping the protection would be a lie.
var completionist = CardCollections.Owning(new CardId("ember-001"), new CardId("ember-002"), new CardId("ember-003"), new CardId("ember-004"));

var exhausted = PackOpener.Open(
    pack,
    new OpeningContext(completionist, PityCounters.None, DuplicateProtection.ExcludeOwned),
    new Xoshiro256StarStar(seed: 11));

foreach (var opened in exhausted.Cards.Take(3))
{
    Console.WriteLine($"  {opened.Card.Id}  DuplicateProtection={opened.DuplicateProtection}");
}

Console.WriteLine();
Console.WriteLine("  Every common is owned, so the protected pool would be empty. The engine draws");
Console.WriteLine("  from the unreshaped pool and reports Exhausted rather than failing.");

Section("Limited cards: owning #47 does not make #48 a duplicate");

// A printing can say that only so many copies exist. Protection then never treats another one as a
// duplicate. The library does not hand out the numbers: that takes storage shared by every player.
var numbered = new CatalogueBuilder()
    .WithRarityLadder(Tiers.Rare)
    .AddSet(Sets.Emberfall, "Emberfall Gold", set => set
        .AddCard(new("gold-001"), "Forge Herald", Tiers.Rare)
        .AddCard(new("gold-002"), "Slag Colossus", Tiers.Rare)
        .AddCard(new("gold-003"), "Ignis, Numbered", Tiers.Rare, PrintRun.Limited(500))
        .AddCard(new("gold-004"), "Ignis, Signed", Tiers.Rare, PrintRun.Unlimited))
    .Build();

foreach (var card in numbered.Cards)
{
    var run = card.PrintRun is { } declared ? declared.ToString() : "(ordinary)";
    Console.WriteLine($"  {card.Id}  {card.Name,-18}{run}{(card.PrintRun?.Size is { } size ? $", so Size is {size}" : "")}");
}

var goldBuilder = new PackDefinitionBuilder(numbered, "Gold");
var goldPack = goldBuilder.AddSlot("gold", goldBuilder.Pool("gold", CardFilter.Any)).Build();
var allButOne = CardCollections.Owning(new CardId("gold-001"), new CardId("gold-003"), new CardId("gold-004"));
var everything = CardCollections.Owning(numbered.Cards.Select(card => card.Id).ToArray());

Console.WriteLine();
Console.WriteLine("  1000 packs under ExcludeOwned:");

foreach (var (label, collection) in new (string, ICardCollection)[] { ("owns all but 002", allButOne), ("owns everything", everything) })
{
    var context = new OpeningContext(collection, PityCounters.None, DuplicateProtection.ExcludeOwned);
    var tally = Enumerable.Range(0, 1000)
        .Select(seed => PackOpener.Open(goldPack, context, new Xoshiro256StarStar((ulong)seed)).Cards[0].Card.Id)
        .GroupBy(id => id)
        .OrderBy(group => group.Key)
        .Select(group => $"{group.Key.Value.Replace("gold-", string.Empty)}: {group.Count()}");

    Console.WriteLine($"    {label,-18}{string.Join("   ", tally)}");
}

Console.WriteLine();
Console.WriteLine("  The owned limited card stays available beside the new one. Once everything is");
Console.WriteLine("  owned the pool is exhausted, so finishing a set does not make every pack a 1-of-500.");

Section("Protection guards against what you ALREADY owned, not the pack in progress");

// Slots are independent by design. Two commons in one pack can be the same card even under
// ExcludeOwned, because the collection is read once, before the first slot, and is not updated
// with what this pack itself is dealing. Making it otherwise would be a cross-slot constraint —
// deliberately excluded, because it turns generation into constraint satisfaction that can fail
// and whose rejection sampling skews the odds you authored.
//
// If you want "no repeats within a pack", that is the pool property from 03: WithoutReplacement.
var fresh = new OpeningContext(CardCollections.Empty, PityCounters.None, DuplicateProtection.ExcludeOwned);

for (ulong seed = 0; seed < 5; seed++)
{
    var result = PackOpener.Open(pack, fresh, new Xoshiro256StarStar(seed));
    var drawn = result.Cards.Take(3).Select(c => c.Card.Id.Value.Replace("ember-", string.Empty)).ToArray();
    var repeated = drawn.Length != drawn.Distinct().Count() ? "  <- a repeat, and not a bug" : string.Empty;

    Console.WriteLine($"  seed {seed}: {string.Join(" ", drawn)}{repeated}");
}

Section("Growing a collection over a box of packs");

// The realistic loop: open, add what was drawn to storage, open again. Protection tightens as
// the collection fills, with no state held by the library between openings.
var storage = new SaveFileCollection();
var random = new Xoshiro256StarStar(seed: 20260831);

Console.WriteLine($"  {"pack",-6}{"distinct commons owned",-26}{"protection on the 3 commons",-32}drew");

for (var i = 1; i <= 8; i++)
{
    var context = new OpeningContext(storage, PityCounters.None, DuplicateProtection.ExcludeOwned);
    var result = PackOpener.Open(pack, context, random);

    var before = storage.GetOwned(commons.CardIds).DistinctOwned;
    var outcomes = string.Join(" ", result.Cards.Take(3).Select(c => Abbreviate(c.DuplicateProtection)));
    var drew = string.Join(" ", result.Cards.Take(3).Select(c => c.Card.Id.Value.Replace("ember-", string.Empty)));

    Console.WriteLine($"  {i,-6}{$"{before} of {commons.CardIds.Count}",-26}{outcomes,-32}{drew}");

    foreach (var opened in result.Cards)
    {
        storage.Add(opened.Card.Id);
    }
}

Console.WriteLine();
Console.WriteLine("Next: 06-determinism-and-replay.");

static string Abbreviate(DuplicateProtectionOutcome outcome) => outcome switch
{
    DuplicateProtectionOutcome.Applied => "A",
    DuplicateProtectionOutcome.Exhausted => "X",
    _ => "n",
};

static void Section(string title)
{
    Console.WriteLine();
    Console.WriteLine($"== {title} ".PadRight(95, '='));
    Console.WriteLine();
}

/// <summary>
/// A collection over a game's own storage — the one interface a consumer implements.
/// </summary>
/// <remarks>
/// A real one would query a database. The shape is what matters: one question per pool, never
/// one per card, so protection can never become an N+1 inside the selection loop.
/// <para>
/// It must also be a PURE READ during an opening. A collection that changes under a running
/// opening — or answers differently between two calls within one — breaks replayability with no
/// signal at all. Core can document that and cannot enforce it; hand the engine an immutable
/// snapshot if you want a hard guarantee.
/// </para>
/// </remarks>
internal sealed class SaveFileCollection : ICardCollection
{
    private readonly Dictionary<CardId, int> _counts = new();

    internal void Record(CardId cardId, int count) => _counts[cardId] = count;

    internal void Add(CardId id)
    {
        _counts.TryGetValue(id, out var count);
        _counts[id] = count + 1;
    }

    public OwnedCards GetOwned(IReadOnlyList<CardId> ids)
    {
        var owned = new List<KeyValuePair<CardId, int>>();

        // Walks the ids the engine asked about, in the order it asked. Never enumerates the
        // dictionary: its order is not specified, and nothing that feeds an opening may depend
        // on an unspecified order.
        for (var i = 0; i < ids.Count; i++)
        {
            if (_counts.TryGetValue(ids[i], out var count) && count > 0)
            {
                owned.Add(new KeyValuePair<CardId, int>(ids[i], count));
            }
        }

        return OwnedCards.FromCounts(owned);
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
