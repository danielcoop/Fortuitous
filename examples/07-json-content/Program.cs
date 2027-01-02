using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Generators;
using Fortuitous.Json;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;

// ---------------------------------------------------------------------------------------------
// 07: Authoring content in JSON
//
// Covers: the whole document schema, loading, the difference between a DOCUMENT error and a CONTENT
// error, generated variants, multi-tier upgrades (schema version 2), print runs (3), typed
// constants generated from the document, what writing normalises, and checking ids between releases.
// ---------------------------------------------------------------------------------------------

Section($"A complete document — schema version {JsonContent.SchemaVersion}");

// This document uses every way of authoring that the schema has. A pool can be a list of entries, a
// filter with one weight, or exact odds with a remainder, the same three ways as in C#.
//
// It is a file beside this one, emberfall.json, as it would be in a game, and so that the constants
// generator can read it. See "Constants from the document".
var Document = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "emberfall.json"));

LoadedContent loaded = JsonContent.Read(Document);

Console.WriteLine($"  {loaded}");
Console.WriteLine($"    catalogue   {loaded.Catalogue.Sets.Count} set(s), {loaded.Catalogue.Cards.Count} printings");
Console.WriteLine($"    packs       {string.Join(", ", loaded.Packs.Select(p => p.Name))}");
Console.WriteLine($"    diagnostics {(loaded.Diagnostics.Count == 0 ? "(none)" : string.Join("; ", loaded.Diagnostics.Select(d => d.Code)))}");

Section("Variants were expanded into real printings at load");

// Nothing afterwards knows that a variant was generated.
foreach (var card in loaded.Catalogue.Cards.Where(c => c.AbstractCard?.Value == "ignis"))
{
    Console.WriteLine($"  {card.Id.Value,-22} {card.Name,-24} {card.Rarity.Value,-8} " +
                      $"variant={card.Variant?.Value ?? "(base)",-9} {card.PrintRun?.ToString() ?? "(ordinary)"}");
}

Console.WriteLine();
Console.WriteLine("  The generated ids are 'base + suffix', defaulting to '-' + the variant name.");
Console.WriteLine("  Each sits immediately after its base card, so document order still decides");
Console.WriteLine("  pool order — and pool order feeds selection.");

Section("Constants from the document");

// Content, at the bottom of this file, is an empty partial class marked with the document's name.
// Fortuitous.Generators fills it in at compile time: one typed constant per card, set, rarity,
// variant, tag, counter key and pack. Autocomplete lists them, and deleting a card from the
// document breaks the build at every line that still names it.
var showcase = loaded.Catalogue.GetCard(Content.Cards.Ember030Showcase);
var beasts = CardFilter.Any.FromSet(Content.Sets.Emberfall).Tagged(Content.Tags.Beast).SelectFrom(loaded.Catalogue);

Console.WriteLine($"  Content.Cards.Ember030Showcase  {showcase}");
Console.WriteLine($"  Content.Tags.Beast              {string.Join(", ", beasts.Select(c => c.Name))}");
Console.WriteLine($"  Content.PityCounters.Secret     '{Content.PityCounters.Secret}', a persisted key spelt once");
Console.WriteLine();
Console.WriteLine("  Names come from ids, which never change, not from display names, which may.");
Console.WriteLine("  The generator ships as an analyzer: nothing is added to the build output.");

Section("Opening the JSON-authored pack");

if (!loaded.TryGetPack(Content.Packs.EmberfallBooster, out var pack))
{
    throw new InvalidOperationException("The document did not define the pack.");
}

Console.WriteLine($"  {pack}");
Console.WriteLine($"  counter keys: {string.Join(", ", pack.PityCounterKeys)}");
Console.WriteLine();

var counters = PityCounters.None;
var random = new Xoshiro256StarStar(seed: 20260831);

for (var i = 1; i <= 24; i++)
{
    var result = PackOpener.Open(pack, new OpeningContext(CardCollections.Empty, counters), random);
    counters = result.UpdatedPityCounters;

    var rare = result.Cards[4];
    var tier = rare.UpgradeTier == 0 ? "-" : $"tier {rare.UpgradeTier} by {rare.UpgradeSource}";

    Console.WriteLine($"  pack {i,-3}: {string.Join(" ", result.Cards.Select(c => c.Card.Id.Value.Replace("ember-", string.Empty))),-32} {tier}");
}

Console.WriteLine();
Console.WriteLine("  The commons never repeat within a pack: that pool declared withoutReplacement.");

Section("A DOCUMENT error names the path that is wrong");

// JsonContentException means that the document is wrong: an unknown version, a missing field, or a
// reference to something it does not define. Every message says where in the document the problem
// is.
Fails("a dangling pool reference", Document.Replace("\"pool\": \"secrets\"", "\"pool\": \"nope\""));
Fails("a missing required field", Document.Replace("\"name\": \"Ash Newt\",", string.Empty));
Fails("an unknown property", Document.Replace("\"rarity\": \"common\", \"tags\"", "\"rarties\": \"common\", \"tags\""));
Fails("a domain rule broken inside a tier", Document.Replace("\"threshold\": 4", "\"threshold\": 1"));

Console.WriteLine("  Unknown properties are REJECTED rather than ignored. A document with");
Console.WriteLine("  \"rarties\" in it would otherwise load with every rarity silently defaulted,");
Console.WriteLine("  which is exactly the quiet wrongness the loader exists to prevent.");

Section("A CONTENT error is the catalogue's job, not the schema's");

// This document is well formed and matches the schema, but its content is wrong. The same code
// catches this for content written in C#.
const string ReusedId = """
{ "schemaVersion": 1,
  "rarityLadder": ["common"],
  "sets": [ { "id": "emberfall", "name": "Emberfall", "cards": [
      { "id": "obsidian-giant", "name": "Some New Card", "rarity": "common" },
      { "id": "ember-020", "name": "Obsidian Colossus", "rarity": "common",
        "previousIds": ["obsidian-giant"] } ] } ] }
""";

try
{
    JsonContent.Read(ReusedId);
}
catch (CatalogueValidationException error)
{
    Console.WriteLine($"  CatalogueValidationException (not JsonContentException):");
    Console.WriteLine($"    {Wrap(error.Message)}");
}

Section("Schema versions: a document outlives the code that wrote it");

// Version 2 added the nested upgrade tier and version 3 the print run. Both are optional and
// changed nothing else, so older documents still load.
const string VersionOne = """
{ "schemaVersion": 1,
  "rarityLadder": ["common", "rare"],
  "sets": [ { "id": "emberfall", "name": "Emberfall", "cards": [
      { "id": "ember-001", "name": "Ember Moth", "rarity": "common" },
      { "id": "ember-020", "name": "Forge Herald", "rarity": "rare" } ] } ],
  "packs": [ { "name": "Old Booster",
    "pools": [ { "name": "commons", "filter": { "rarities": ["common"] } },
               { "name": "rares",   "filter": { "rarities": ["rare"] } } ],
    "slots": [ { "name": "common", "pool": "commons" },
               { "name": "rare", "pool": "rares",
                 "upgrade": { "numerator": 1, "denominator": 4, "pool": "rares" } } ] } ] }
""";

var old = JsonContent.Read(VersionOne);
Console.WriteLine($"  a version-1 document still loads: {old.Packs.Count} pack, " +
                  $"{old.Catalogue.Cards.Count} printings");

// A document may not use a field newer than the version it declares, because a build that reads
// only that version does not understand the field.
Fails("version 2 using a version-3 field", Document.Replace("\"schemaVersion\": 3", "\"schemaVersion\": 2"));
Fails("a version this build does not know", Document.Replace("\"schemaVersion\": 3", "\"schemaVersion\": 99"));

Section("Writing NORMALISES: behaviour is preserved, authoring shape is not");

// A built CardPool does not remember whether it came from a filter, odds or a list, so the writer
// lists every entry. The weights are the same, so the document opens the same packs for every seed.
var written = JsonContent.Write(loaded);
var reloaded = JsonContent.Read(written);
reloaded.TryGetPack(Content.Packs.EmberfallBooster, out var reloadedPack);

Console.WriteLine($"  the written document declares schemaVersion {JsonContent.SchemaVersion}");
Console.WriteLine($"  contains \"oneIn\"?           {written.Contains("\"oneIn\"", StringComparison.Ordinal)}");
Console.WriteLine($"  contains \"entries\"?         {written.Contains("\"entries\"", StringComparison.Ordinal)}");
Console.WriteLine($"  keeps the nested upgrade?   {written.Split("\"upgrade\"").Length - 1 == 2}");
Console.WriteLine($"  writing it again is byte-identical: {JsonContent.Write(reloaded) == written}");
Console.WriteLine();

// Check that by opening packs from both.
var identical = true;

for (ulong seed = 0; seed < 64; seed++)
{
    var a = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed));
    var b = PackOpener.Open(reloadedPack!, OpeningContext.Empty, new Xoshiro256StarStar(seed));

    identical &= a.Cards.Select(c => c.Card.Id).SequenceEqual(b.Cards.Select(c => c.Card.Id));
}

Console.WriteLine($"  64 seeds through the original and the round-tripped pack: identical = {identical}");
Console.WriteLine();
Console.WriteLine("  Idempotence is what makes the output usable as a baseline to diff a content");
Console.WriteLine("  change against. Here is the mythic pool as the writer normalised it:");
Console.WriteLine();

var extract = written.Split("\"name\": \"mythics\"")[1].Split(']')[0];
Console.WriteLine($"    \"name\": \"mythics\"{extract}]");

Section("Card ids between releases");

// A manifest lists every id you have released. Keep it beside your content, and compare the two in a
// test. Here the next release renames one id without declaring it, and corrects the spelling of another card.
var manifest = ContentManifest.Create(loaded.Catalogue);
var nextRelease = JsonContent.Read(Document
    .Replace("\"id\": \"ember-090\"", "\"id\": \"ember-099\"")
    .Replace("Cinder Vole", "Cinder Voles")).Catalogue;

foreach (ManifestProblem problem in manifest.Compare(nextRelease))
{
    Console.WriteLine($"  {problem.Kind} ({(problem.IsError ? "error" : "check it")})");
    Console.WriteLine($"    {Wrap(problem.Message)}");
}

// Saying that the changes are right gives the manifest to check in. The lost id stays in it as retired.
Console.WriteLine();
Console.WriteLine($"  before: {manifest}");
Console.WriteLine($"  after:  {manifest.Update(nextRelease)}");

Console.WriteLine();
Console.WriteLine("Next: 08-testing-with-scenarios.");

static void Fails(string label, string json)
{
    try
    {
        JsonContent.Read(json);
        Console.WriteLine($"  {label,-38} (unexpectedly loaded)");
    }
    catch (JsonContentException error)
    {
        Console.WriteLine($"  {label}");
        Console.WriteLine($"    {Wrap(error.Message)}");
        Console.WriteLine();
    }
}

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
        if (line.Length + word.Length > 84)
        {
            lines.Add(line);
            line = string.Empty;
        }

        line = line.Length == 0 ? word : $"{line} {word}";
    }

    lines.Add(line);
    return string.Join("\n    ", lines);
}

/// <summary>Filled in at compile time from emberfall.json.</summary>
[FortuitousContent("emberfall.json")]
internal static partial class Content
{
}
