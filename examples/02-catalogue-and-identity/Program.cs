using Fortuitous.Cards;

// ---------------------------------------------------------------------------------------------
// 02 — The catalogue, and what identity means
//
// Covers: CatalogueBuilder / SetBuilder, the id value types and the checked lookups, variants as separate
// printings, abstract cards, tags, the rarity ladder, card id aliases, and the difference
// between a load-time ERROR and a load-time SUSPICION.
// ---------------------------------------------------------------------------------------------

Section("A card is a PRINTING, not a design");

// A printing is 1:1 with a set. A foil is not a flag on a card — it is its own CardDefinition,
// with its own id, linked to its sibling by an optional abstract card id. The matrix of
// card x treatment is sparse in every real product, which is why there is no such axis.
var catalogue = new CatalogueBuilder()
    .WithRarityLadder(Tiers.Common, Tiers.Uncommon, Tiers.Rare, Tiers.Mythic)
    .AddSet(Sets.Emberfall, "Emberfall", set => set
        .AddCard(new("ember-001"), "Ember Moth", Tiers.Common, tags: [Tags.Insect])
        .AddCard(new("ember-002"), "Cinder Vole", Tiers.Common, tags: [Tags.Beast])
        .AddCard(new("ember-010"), "Kiln Warden", Tiers.Uncommon, tags: [Tags.Construct])

        // Renamed printing: the collection your players saved before the rename still resolves.
        .AddCard(
            new("ember-020"),
            "Obsidian Colossus",
            Tiers.Rare,
            tags: [Tags.Construct],
            previousIds: [new("obsidian-giant")])

        // Two printings of one card, told apart by variant and joined by abstractCard.
        .AddCard(new("ember-030"), "Ignis, the First Flame", Tiers.Mythic, abstractCard: new("ignis"))
        .AddCard(new("ember-030f"), "Ignis, the First Flame", Tiers.Mythic, variant: Variants.Foil, abstractCard: new("ignis"))

        // A tier deliberately left off the ladder. It exists, it can be owned, and no
        // comparison filter will ever reach it.
        .AddCard(new("ember-promo"), "Emberfall Promo", Tiers.Promo))
    .AddSet(Sets.Tidebreak, "Tidebreak", set => set
        .AddCard(new("tide-001"), "Reef Moth", Tiers.Common)
        .AddCard(new("tide-020"), "Reef Herald", Tiers.Rare))
    .Build();

Console.WriteLine($"  {catalogue.Sets.Count} sets, {catalogue.Cards.Count} printings");

foreach (SetDefinition set in catalogue.Sets)
{
    Console.WriteLine($"    {set.Id.Value,-10} {set.Name,-12} {set.Cards.Count} printings");
}

Console.WriteLine();

var regular = catalogue.GetCard(new CardId("ember-030"));
var foil = catalogue.GetCard(new CardId("ember-030f"));

Console.WriteLine($"  regular : {regular}");
Console.WriteLine($"  foil    : {foil}");
Console.WriteLine($"  same abstract card? {regular.AbstractCard == foil.AbstractCard} " +
                  $"({regular.AbstractCard?.Value})");
Console.WriteLine($"  same id?            {regular.Id == foil.Id}");
Console.WriteLine();
Console.WriteLine("  A foil INHERITS its base card's rarity, so a rarity-only filter reaches it");
Console.WriteLine("  too. 03-filters-and-pools shows the axis that excludes it.");

Section("Ids are value types, compared ordinally");

// CardId, SetId, Rarity, VariantDescriptor, AbstractCardId and Tag are all validated structs, and
// they are the only thing the authoring methods accept: a string has to become one of them first,
// so it cannot be passed where a different kind of name was meant. Comparison is never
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
Console.WriteLine($"  IsRanked(mythic)    : {ladder.IsRanked(Tiers.Mythic)}");
Console.WriteLine($"  IsRanked(promo)     : {ladder.IsRanked(Tiers.Promo)}   <- off the ladder");
Console.WriteLine($"  rare >= uncommon    : {ladder.IsAtLeast(Tiers.Rare, Tiers.Uncommon)}");
Console.WriteLine($"  promo >= common     : {ladder.IsAtLeast(Tiers.Promo, Tiers.Common)}" +
                  "   <- unranked never satisfies a comparison");

if (ladder.TryGetRank(Tiers.Rare, out var rank))
{
    Console.WriteLine($"  rank of rare        : {rank}");
}

Console.WriteLine($"  an empty ladder     : {RarityLadder.Empty.Ranked.Count} tiers " +
                  "(legitimate — a game with no ordering)");

Section("Lookups: Get when it must exist, TryGet when it might not");

// GetCard and GetSet are for names your own code writes, where a miss is a mistake: they throw,
// naming what was missing. TryGetCard and TryGetSet are for ids that arrive from storage.
Console.WriteLine($"  GetSet(emberfall)         {catalogue.GetSet(Sets.Emberfall)}");
Console.WriteLine($"  TryGetSet(\"embrefall\")    {catalogue.TryGetSet(new SetId("embrefall"), out _)}");

try
{
    catalogue.GetCard(new CardId("ember-0o1"));
}
catch (KeyNotFoundException error)
{
    Console.WriteLine($"  GetCard(\"ember-0o1\")      {error.Message}");
}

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
        .WithRarityLadder(Tiers.Common)
        .AddSet(Sets.Emberfall, "Emberfall", set => set
            .AddCard(new("obsidian-giant"), "Some New Card", Tiers.Common)
            .AddCard(new("ember-020"), "Obsidian Colossus", Tiers.Common, previousIds: [new("obsidian-giant")]))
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
    .WithRarityLadder(Tiers.Common, Tiers.Rare)
    .AddSet(Sets.Emberfall, "Emberfall", set => set
        .AddCard(new("ember-001"), "Ember Moth", Tiers.Common)
        .AddCard(new("Ember-001b"), "Ember Moth B", Tiers.Common)
        .AddCard(new("ember-002"), "Cinder Vole", new("commmon"))   // typo: not on the ladder
        .AddCard(new("EMBER-001B"), "Ember Moth C", Tiers.Common))
    .Build();

Console.WriteLine($"  loaded {suspicious.Cards.Count} printings, with {suspicious.Diagnostics.Count} diagnostic(s):");

foreach (CatalogueDiagnostic diagnostic in suspicious.Diagnostics)
{
    Console.WriteLine($"    [{diagnostic.Code}]");
    Console.WriteLine($"      {Wrap(diagnostic.Message)}");
}

Console.WriteLine();
Console.WriteLine("Next: 03-filters-and-pools.");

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

/// <summary>Every set, named once.</summary>
static class Sets
{
    public static readonly SetId Emberfall = new("emberfall");
    public static readonly SetId Tidebreak = new("tidebreak");
    public static readonly SetId Count = new("count");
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
    public static readonly Tag Construct = new("construct");
}
