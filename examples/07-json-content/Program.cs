using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Json;
using Fortuitous.Opening;
using Fortuitous.Randomness;

// ---------------------------------------------------------------------------------------------
// 07 — Authoring content in JSON
//
// Covers: the whole document schema, loading, the difference between a DOCUMENT error and a
// CONTENT error, generated variants, multi-tier upgrades (schema version 2), and what writing
// normalises.
// ---------------------------------------------------------------------------------------------

Section($"A complete document — schema version {JsonContent.SchemaVersion}");

// Every authoring form the schema has, in one document. Pack pools may be written as explicit
// entries, as a filter at a flat weight, or as exact odds with a remainder — the same three
// ways the code-first builders offer, deliberately rather than a fourth way to say the same
// thing.
const string Document = """
{
  "schemaVersion": 2,
  "rarityLadder": ["common", "uncommon", "rare", "mythic"],

  "sets": [
    {
      "id": "emberfall",
      "name": "Emberfall",
      "cards": [
        { "id": "ember-001", "name": "Ember Moth",   "rarity": "common", "tags": ["insect"] },
        { "id": "ember-002", "name": "Cinder Vole",  "rarity": "common", "tags": ["beast"] },
        { "id": "ember-003", "name": "Ash Newt",     "rarity": "common", "tags": ["beast"] },
        { "id": "ember-010", "name": "Kiln Warden",  "rarity": "uncommon" },
        { "id": "ember-011", "name": "Flue Serpent", "rarity": "uncommon" },

        // A renamed printing: collections saved under the old id keep resolving.
        { "id": "ember-020", "name": "Obsidian Colossus", "rarity": "rare",
          "previousIds": ["obsidian-giant"] },

        // Variants are GENERATED here rather than written out by hand. Each becomes a separate
        // printing sitting immediately after its base card, inheriting name, rarity, tags and
        // abstract card — and never previousIds, which would make two printings claim one
        // retired id.
        { "id": "ember-030", "name": "Ignis, the First Flame", "rarity": "mythic",
          "abstractCard": "ignis",
          "variants": [
            { "variant": "foil" },
            { "variant": "alt-art", "idSuffix": "-showcase", "name": "Ignis, Showcase" }
          ] },

        { "id": "ember-090", "name": "Ignis, Unbound", "rarity": "secret" }
      ]
    }
  ],

  "packs": [
    {
      "name": "Emberfall Booster",
      "pools": [
        // (a) a filter at a flat weight
        { "name": "commons",
          "filter": { "sets": ["emberfall"], "rarities": ["common"] } },

        // ...and the same, drawing without replacement, so one pack never repeats a common
        { "name": "commons-distinct",
          "filter": { "sets": ["emberfall"], "rarities": ["common"] },
          "withoutReplacement": true },

        // (b) explicit entries and integer weights
        { "name": "uncommons",
          "entries": [
            { "card": "ember-010", "weight": 3 },
            { "card": "ember-011" }
          ] },

        { "name": "rares",
          "filter": { "sets": ["emberfall"], "rarities": ["rare"] } },

        // (c) exact odds with a remainder: the foil is 1 in 6 of this pool, and the base
        //     printings share what is left
        { "name": "mythics",
          "odds": [ { "card": "ember-030-foil", "oneIn": 6 } ],
          "rest": { "sets": ["emberfall"], "rarities": ["mythic"], "withoutVariant": true } },

        { "name": "secrets",
          "filter": { "sets": ["emberfall"], "rarities": ["secret"] } }
      ],

      "slots": [
        { "name": "common", "pool": "commons-distinct", "count": 3 },
        { "name": "uncommon", "pool": "uncommons" },
        { "name": "rare", "pool": "rares",

          // Schema version 2: an upgrade may nest an upgrade. Each tier's odds are relative to
          // the tier below, and each carries its own guarantee.
          "upgrade": {
            "numerator": 1, "denominator": 4, "pool": "mythics",
            "pity": { "counterKey": "mythic", "threshold": 5 },
            "upgrade": {
              "numerator": 1, "denominator": 3, "pool": "secrets",
              "pity": { "counterKey": "secret", "threshold": 4 }
            }
          } }
      ]
    }
  ]
}
""";

LoadedContent loaded = JsonContent.Read(Document);

Console.WriteLine($"  {loaded}");
Console.WriteLine($"    catalogue   {loaded.Catalogue.Sets.Count} set(s), {loaded.Catalogue.Cards.Count} printings");
Console.WriteLine($"    packs       {string.Join(", ", loaded.Packs.Select(p => p.Name))}");
Console.WriteLine($"    diagnostics {(loaded.Diagnostics.Count == 0 ? "(none)" : string.Join("; ", loaded.Diagnostics.Select(d => d.Code)))}");

Section("Variants were expanded into real printings at load");

// Nothing downstream knows a variant was generated rather than declared.
foreach (var card in loaded.Catalogue.Cards.Where(c => c.AbstractCard?.Value == "ignis"))
{
    Console.WriteLine($"  {card.Id.Value,-22} {card.Name,-24} {card.Rarity.Value,-8} " +
                      $"variant={card.Variant?.Value ?? "(base)"}");
}

Console.WriteLine();
Console.WriteLine("  The generated ids are 'base + suffix', defaulting to '-' + the variant name.");
Console.WriteLine("  Each sits immediately after its base card, so document order still decides");
Console.WriteLine("  pool order — and pool order feeds selection.");

Section("Opening the JSON-authored pack");

if (!loaded.TryGetPack("Emberfall Booster", out var pack))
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

// JsonContentException means the document is wrong — an unknown version, a missing field, a
// reference to something it does not define. A document with several hundred cards is
// undebuggable without the path, so every message carries one.
Fails("a dangling pool reference", Document.Replace("\"pool\": \"secrets\"", "\"pool\": \"nope\""));
Fails("a missing required field", Document.Replace("\"name\": \"Ash Newt\",", string.Empty));
Fails("an unknown property", Document.Replace("\"rarity\": \"common\", \"tags\"", "\"rarties\": \"common\", \"tags\""));
Fails("a domain rule broken inside a tier", Document.Replace("\"threshold\": 4", "\"threshold\": 1"));

Console.WriteLine("  Unknown properties are REJECTED rather than ignored. A document with");
Console.WriteLine("  \"rarties\" in it would otherwise load with every rarity silently defaulted,");
Console.WriteLine("  which is exactly the quiet wrongness the loader exists to prevent.");

Section("A CONTENT error is the catalogue's job, not the schema's");

// The document below is perfectly well-formed JSON matching the schema. What is wrong is the
// content, and it is caught by the very same code that catches it for code-first content —
// the loader never re-implements a domain rule.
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

// Version 2 added one optional field — the nested upgrade tier — and changed the meaning of
// nothing else, so version 1 documents are read unchanged.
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

// But a document may not use a field newer than the version it declares. Without this check it
// would load correctly here and lose a whole tier of the pack on the version-1 build it claims
// to target — which is precisely what the version number exists to prevent.
Fails("version 1 using a version-2 field", Document.Replace("\"schemaVersion\": 2", "\"schemaVersion\": 1"));
Fails("a version this build does not know", Document.Replace("\"schemaVersion\": 2", "\"schemaVersion\": 99"));

Section("Writing NORMALISES: behaviour is preserved, authoring shape is not");

// A built CardPool holds resolved entries and no longer knows whether a filter, a set of odds
// or an explicit list produced it — that information was consumed at authoring time and
// deliberately not retained. So the writer emits the explicit form. The weights are exactly
// those the authored form produced, so the normalised document opens identically for every
// seed.
var written = JsonContent.Write(loaded);
var reloaded = JsonContent.Read(written);
reloaded.TryGetPack("Emberfall Booster", out var reloadedPack);

Console.WriteLine($"  the written document declares schemaVersion {JsonContent.SchemaVersion}");
Console.WriteLine($"  contains \"oneIn\"?           {written.Contains("\"oneIn\"", StringComparison.Ordinal)}");
Console.WriteLine($"  contains \"entries\"?         {written.Contains("\"entries\"", StringComparison.Ordinal)}");
Console.WriteLine($"  keeps the nested upgrade?   {written.Split("\"upgrade\"").Length - 1 == 2}");
Console.WriteLine($"  writing it again is byte-identical: {JsonContent.Write(reloaded) == written}");
Console.WriteLine();

// The claim that matters is behavioural, so check it behaviourally.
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
