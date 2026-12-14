using Fortuitous.Cards;

// ---------------------------------------------------------------------------------------------
// 02 — The catalogue, and what identity means
//
// Covers: CatalogueBuilder / SetBuilder, the five id value types, variants as separate
// printings, abstract cards, tags, the rarity ladder, card id aliases, and the difference
// between a load-time ERROR and a load-time SUSPICION.
// ---------------------------------------------------------------------------------------------

Section("A card is a PRINTING, not a design");

// A printing is 1:1 with a set. A foil is not a flag on a card — it is its own CardDefinition,
// with its own id, linked to its sibling by an optional abstract card id. The matrix of
// card x treatment is sparse in every real product, which is why there is no such axis.
var catalogue = new CatalogueBuilder()
    .WithRarityLadder("common", "uncommon", "rare", "mythic")
    .AddSet("emberfall", "Emberfall", set => set
        .AddCard("ember-001", "Ember Moth", "common", tags: new[] { "insect" })
        .AddCard("ember-002", "Cinder Vole", "common", tags: new[] { "beast" })
        .AddCard("ember-010", "Kiln Warden", "uncommon", tags: new[] { "construct" })

        // Renamed printing: the collection your players saved before the rename still resolves.
        .AddCard(
            "ember-020",
            "Obsidian Colossus",
            "rare",
            tags: new[] { "construct" },
            previousIds: new[] { "obsidian-giant" })

        // Two printings of one card, told apart by variant and joined by abstractCard.
        .AddCard("ember-030", "Ignis, the First Flame", "mythic", abstractCard: "ignis")
        .AddCard("ember-030f", "Ignis, the First Flame", "mythic", variant: "foil", abstractCard: "ignis")

        // A tier deliberately left off the ladder. It exists, it can be owned, and no
        // comparison filter will ever reach it.
        .AddCard("ember-promo", "Emberfall Promo", "promo"))
    .AddSet("tidebreak", "Tidebreak", set => set
        .AddCard("tide-001", "Reef Moth", "common")
        .AddCard("tide-020", "Reef Herald", "rare"))
    .Build();

Console.WriteLine($"  {catalogue.Sets.Count} sets, {catalogue.Cards.Count} printings");

foreach (SetDefinition set in catalogue.Sets)
{
    Console.WriteLine($"    {set.Id.Value,-10} {set.Name,-12} {set.Cards.Count} printings");
}

Console.WriteLine();

var regular = Card("ember-030");
var foil = Card("ember-030f");

Console.WriteLine($"  regular : {regular}");
Console.WriteLine($"  foil    : {foil}");
Console.WriteLine($"  same abstract card? {regular.AbstractCard == foil.AbstractCard} " +
                  $"({regular.AbstractCard?.Value})");
Console.WriteLine($"  same id?            {regular.Id == foil.Id}");
Console.WriteLine();
Console.WriteLine("  A foil INHERITS its base card's rarity, so a rarity-only filter reaches it");
Console.WriteLine("  too. 03-filters-and-pools shows the axis that excludes it.");

Section("Ids are value types, compared ordinally");

// CardId, SetId, Rarity, VariantDescriptor and AbstractCardId are all validated structs. They
// exist so a string cannot be passed where an id was meant, and so comparison is never
// culture-sensitive — "I" and "i" differ in a Turkish locale under the default comparer, and a
// pool ordered that way would produce different packs on different machines.
var id = new CardId("ember-001");

Console.WriteLine($"  CardId            {id}  HasValue={id.HasValue}");
Console.WriteLine($"  equality          {id == new CardId("ember-001")}");
Console.WriteLine($"  case sensitivity  {id == new CardId("EMBER-001")}  (ids are ordinal)");
Console.WriteLine($"  SetId             {regular.Set}");
Console.WriteLine($"  Rarity            {regular.Rarity}");
Console.WriteLine($"  VariantDescriptor {foil.Variant}  (base printings have none: " +
                  $"HasValue={regular.Variant?.HasValue ?? false})");

try
{
    _ = new CardId("  ");
}
catch (ArgumentException error)
{
    Console.WriteLine($"  blank id refused  {error.GetType().Name}");
}

Section("The rarity ladder ranks; it does not have to rank everything");

var ladder = catalogue.RarityLadder;

Console.WriteLine($"  ranked, low to high : {string.Join(" < ", ladder.Ranked.Select(r => r.Value))}");
Console.WriteLine($"  IsRanked(mythic)    : {ladder.IsRanked(new Rarity("mythic"))}");
Console.WriteLine($"  IsRanked(promo)     : {ladder.IsRanked(new Rarity("promo"))}   <- off the ladder");
Console.WriteLine($"  rare >= uncommon    : {ladder.IsAtLeast(new Rarity("rare"), new Rarity("uncommon"))}");
Console.WriteLine($"  promo >= common     : {ladder.IsAtLeast(new Rarity("promo"), new Rarity("common"))}" +
                  "   <- unranked never satisfies a comparison");

if (ladder.TryGetRank(new Rarity("rare"), out var rank))
{
    Console.WriteLine($"  rank of rare        : {rank}");
}

Console.WriteLine($"  an empty ladder     : {RarityLadder.Empty.Ranked.Count} tiers " +
                  "(legitimate — a game with no ordering)");

Section("Aliases: a renamed id keeps working");

// Lookup falls back to aliases silently, so nothing a player owns is lost by a rename.
Console.WriteLine($"  TryGetCard(\"obsidian-giant\") -> {(catalogue.TryGetCard(new CardId("obsidian-giant"), out var renamed) ? renamed.Name : "not found")}");

// Resolve says the same thing out loud, which is what a migration tool wants: it can rewrite
// the stored id instead of paying for the redirect on every future lookup.
CardResolution resolution = catalogue.Resolve(new CardId("obsidian-giant"));

Console.WriteLine($"  Resolve(...).Found         : {resolution.Found}");
Console.WriteLine($"  Resolve(...).WasRedirected : {resolution.WasRedirected}");
Console.WriteLine($"  Resolve(...).CanonicalId   : {resolution.CanonicalId}");
Console.WriteLine();
Console.WriteLine("  Ids are the one thing core cannot fix for you: a collection is stored as ids,");
Console.WriteLine("  so reusing a retired id silently rewrites what a player owns. See below.");

Section("Load-time ERRORS throw; the content does not load at all");

// Reusing a retired id is the failure mode that corrupts a persisted collection without ever
// looking like a bug, so it is an error rather than a warning.
try
{
    _ = new CatalogueBuilder()
        .WithRarityLadder("common")
        .AddSet("emberfall", "Emberfall", set => set
            .AddCard("obsidian-giant", "Some New Card", "common")
            .AddCard("ember-020", "Obsidian Colossus", "common", previousIds: new[] { "obsidian-giant" }))
        .Build();
}
catch (CatalogueValidationException error)
{
    Console.WriteLine($"  CatalogueValidationException:");
    Console.WriteLine($"    {Wrap(error.Message)}");
}

Section("Load-time SUSPICIONS surface as diagnostics; the content still loads");

// Things that are probably a mistake but legitimately might not be. Core reports them and gets
// out of the way — refusing to load would make an opinion into a rule.
var suspicious = new CatalogueBuilder()
    .WithRarityLadder("common", "rare")
    .AddSet("emberfall", "Emberfall", set => set
        .AddCard("ember-001", "Ember Moth", "common")
        .AddCard("Ember-001b", "Ember Moth B", "common")
        .AddCard("ember-002", "Cinder Vole", "commmon")   // typo: not on the ladder
        .AddCard("EMBER-001B", "Ember Moth C", "common"))
    .Build();

Console.WriteLine($"  loaded {suspicious.Cards.Count} printings, with {suspicious.Diagnostics.Count} diagnostic(s):");

foreach (CatalogueDiagnostic diagnostic in suspicious.Diagnostics)
{
    Console.WriteLine($"    [{diagnostic.Code}]");
    Console.WriteLine($"      {Wrap(diagnostic.Message)}");
}

Console.WriteLine();
Console.WriteLine("Next: 03-filters-and-pools.");

CardDefinition Card(string cardId)
{
    catalogue.TryGetCard(new CardId(cardId), out var found);
    return found!;
}

static void Section(string title)
{
    Console.WriteLine();
    Console.WriteLine($"== {title} ".PadRight(95, '='));
    Console.WriteLine();
}

// Keeps a long validation message readable in a terminal without depending on its width.
static string Wrap(string text)
{
    var lines = new List<string>();
    var line = string.Empty;

    foreach (var word in text.Split(' '))
    {
        if (line.Length + word.Length > 84)
        {
            lines.Add(line);
            line = string.Empty;
        }

        line = line.Length == 0 ? word : $"{line} {word}";
    }

    lines.Add(line);
    return string.Join("\n      ", lines);
}
