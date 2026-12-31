namespace Fortuitous.Tests.Json;

/// <summary>
/// Content documents used by the JSON tests.
/// </summary>
/// <remarks>
/// <see cref="GoldenEquivalent"/> is <c>Golden.GoldenContent</c> written in JSON: the same sets,
/// the same cards in the same order, and the same pack. If you edit one, edit the other, or the
/// tests fail.
/// </remarks>
internal static class JsonContentSamples
{
    /// <summary>
    /// A small product with foils and tags, whose pools use the variant and tag axes.
    /// </summary>
    internal const string VariantsAndTags = """
    {
      "schemaVersion": 1,
      "rarityLadder": ["common", "rare"],
      "sets": [
        {
          "id": "blb",
          "name": "Variant Set",
          "cards": [
            { "id": "blb-c1", "name": "Ember Moth", "rarity": "common",
              "variants": [ { "variant": "foil", "idSuffix": "-foil" } ] },
            { "id": "blb-c2", "name": "Cinder Vole", "rarity": "common",
              "variants": [ { "variant": "foil", "idSuffix": "-foil" } ] },
            { "id": "blb-r1", "name": "Forge Herald", "rarity": "rare",
              "variants": [ { "variant": "foil", "idSuffix": "-foil" } ] },
            { "id": "blb-l1", "name": "Plains", "rarity": "land", "tags": ["land", "spring"] },
            { "id": "blb-l2", "name": "Island", "rarity": "land", "tags": ["land", "winter"] }
          ]
        }
      ],
      "packs": [
        {
          "name": "Booster",
          "pools": [
            { "name": "commons", "filter": { "sets": ["blb"], "rarities": ["common"], "withoutVariant": true } },
            { "name": "foils",   "filter": { "sets": ["blb"], "variants": ["foil"] } },
            { "name": "spring",  "filter": { "sets": ["blb"], "tags": ["spring"] } }
          ],
          "slots": [
            { "name": "common", "pool": "commons" },
            { "name": "foil",   "pool": "foils" },
            { "name": "land",   "pool": "spring" }
          ]
        }
      ]
    }
    """;

    /// <summary>A pool that draws without replacement, authored in JSON.</summary>
    internal const string WithoutReplacement = """
    {
      "schemaVersion": 1,
      "rarityLadder": ["common"],
      "sets": [ { "id": "alpha", "name": "Alpha", "cards": [
        { "id": "alpha-c1", "name": "Ember Moth", "rarity": "common" },
        { "id": "alpha-c2", "name": "Cinder Vole", "rarity": "common" },
        { "id": "alpha-c3", "name": "Ash Newt", "rarity": "common" } ] } ],
      "packs": [ {
        "name": "Booster",
        "pools": [ { "name": "commons", "filter": { "sets": ["alpha"] }, "withoutReplacement": true } ],
        "slots": [ { "name": "common", "pool": "commons", "count": 3 } ]
      } ]
    }
    """;

    /// <summary>The same pool asking to draw *with* replacement, which is refused.</summary>
    internal const string WithReplacementExplicit = """
    {
      "schemaVersion": 1,
      "rarityLadder": ["common"],
      "sets": [ { "id": "alpha", "name": "Alpha", "cards": [
        { "id": "alpha-c1", "name": "Ember Moth", "rarity": "common" } ] } ],
      "packs": [ {
        "name": "Booster",
        "pools": [ { "name": "commons", "filter": { "sets": ["alpha"] }, "withoutReplacement": false } ],
        "slots": [ { "name": "common", "pool": "commons" } ]
      } ]
    }
    """;

    /// <summary>A filter with <c>withoutVariant: false</c>, which is refused.</summary>
    internal const string WithoutVariantFalse = """
    {
      "schemaVersion": 1,
      "rarityLadder": ["common"],
      "sets": [ { "id": "alpha", "name": "Alpha", "cards": [
        { "id": "alpha-c1", "name": "Ember Moth", "rarity": "common" } ] } ],
      "packs": [ {
        "name": "Booster",
        "pools": [ { "name": "commons", "filter": { "sets": ["alpha"], "withoutVariant": false } } ],
        "slots": [ { "name": "common", "pool": "commons" } ]
      } ]
    }
    """;

    /// <summary>
    /// The frozen golden content, in JSON. It uses every way of authoring that the schema has
    /// (filters, odds with a remainder, a slot count, and an upgrade with a pity rule), so that the
    /// comparison covers most of the loader.
    /// </summary>
    internal const string GoldenEquivalent = """
    {
      "schemaVersion": 1,
      "rarityLadder": ["common", "uncommon", "rare", "mythic"],
      "sets": [
        {
          "id": "alpha",
          "name": "Alpha Set",
          "cards": [
            { "id": "alpha-c1", "name": "Ember Moth", "rarity": "common" },
            { "id": "alpha-c2", "name": "Cinder Vole", "rarity": "common" },
            { "id": "alpha-c3", "name": "Ash Newt", "rarity": "common" },
            { "id": "alpha-c4", "name": "Soot Finch", "rarity": "common" },
            { "id": "alpha-u1", "name": "Kiln Warden", "rarity": "uncommon" },
            { "id": "alpha-u2", "name": "Flue Serpent", "rarity": "uncommon" },
            { "id": "alpha-r1", "name": "Forge Herald", "rarity": "rare" },
            { "id": "alpha-r2", "name": "Slag Colossus", "rarity": "rare" },
            { "id": "alpha-m1", "name": "Pyre, the Unspent", "rarity": "mythic" },
            { "id": "alpha-p1", "name": "Alpha Promo", "rarity": "promo" }
          ]
        },
        {
          "id": "beta",
          "name": "Beta Set",
          "cards": [
            { "id": "beta-c1", "name": "Tide Moth", "rarity": "common" },
            { "id": "beta-c2", "name": "Silt Vole", "rarity": "common" },
            { "id": "beta-r1", "name": "Reef Herald", "rarity": "rare" },
            { "id": "beta-m1", "name": "Nerath, the Unspent", "rarity": "mythic" }
          ]
        }
      ],
      "packs": [
        {
          "name": "Alpha Booster",
          "pools": [
            { "name": "alpha:common",   "filter": { "sets": ["alpha"], "rarities": ["common"] } },
            { "name": "alpha:uncommon", "filter": { "sets": ["alpha"], "rarities": ["uncommon"] } },
            { "name": "alpha:rare",     "filter": { "sets": ["alpha"], "rarities": ["rare"] } },
            {
              "name": "alpha:chase",
              "odds": [ { "card": "alpha-m1", "oneIn": 4 } ],
              "rest": { "sets": ["alpha"], "rarityAtLeast": "rare" }
            }
          ],
          "slots": [
            { "name": "common", "pool": "alpha:common", "count": 3 },
            { "name": "uncommon", "pool": "alpha:uncommon" },
            {
              "name": "rare",
              "pool": "alpha:rare",
              "upgrade": {
                "numerator": 1,
                "denominator": 8,
                "pool": "alpha:chase",
                "pity": { "counterKey": "alpha:mythic", "threshold": 6 }
              }
            }
          ]
        }
      ]
    }
    """;

    /// <summary>A minimal document whose single pool lists two commons in the given order.</summary>
    internal static string TwoCommons(string firstId, string secondId) => $$"""
    {
      "schemaVersion": 1,
      "rarityLadder": ["common"],
      "sets": [
        {
          "id": "alpha",
          "name": "Alpha",
          "cards": [
            { "id": "{{firstId}}", "name": "First", "rarity": "common" },
            { "id": "{{secondId}}", "name": "Second", "rarity": "common" }
          ]
        }
      ],
      "packs": [
        {
          "name": "Tiny",
          "pools": [
            {
              "name": "alpha:common",
              "entries": [ { "card": "{{firstId}}" }, { "card": "{{secondId}}" } ]
            }
          ],
          "slots": [ { "name": "common", "pool": "alpha:common" } ]
        }
      ]
    }
    """;

    internal static string SlotReferringToPool(string poolName) => $$"""
    {
      "schemaVersion": 1,
      "rarityLadder": ["common"],
      "sets": [ { "id": "alpha", "name": "Alpha", "cards": [
          { "id": "a-one", "name": "One", "rarity": "common" } ] } ],
      "packs": [ {
        "name": "Tiny",
        "pools": [ { "name": "alpha:common", "entries": [ { "card": "a-one" } ] } ],
        "slots": [ { "name": "common", "pool": "{{poolName}}" } ] } ]
    }
    """;

    internal const string PoolWithEntriesAndFilter = """
    {
      "schemaVersion": 1,
      "rarityLadder": ["common"],
      "sets": [ { "id": "alpha", "name": "Alpha", "cards": [
          { "id": "a-one", "name": "One", "rarity": "common" } ] } ],
      "packs": [ {
        "name": "Tiny",
        "pools": [ {
          "name": "alpha:common",
          "entries": [ { "card": "a-one" } ],
          "filter": { "sets": ["alpha"] } } ],
        "slots": [ { "name": "common", "pool": "alpha:common" } ] } ]
    }
    """;

    internal const string PoolWithEmptyFilter = """
    {
      "schemaVersion": 1,
      "rarityLadder": ["common"],
      "sets": [ { "id": "alpha", "name": "Alpha", "cards": [
          { "id": "a-one", "name": "One", "rarity": "common" } ] } ],
      "packs": [ {
        "name": "Tiny",
        "pools": [ { "name": "alpha:common", "filter": { } } ],
        "slots": [ { "name": "common", "pool": "alpha:common" } ] } ]
    }
    """;

    internal static string PityThreshold(uint threshold) => $$"""
    {
      "schemaVersion": 1,
      "rarityLadder": ["common", "rare"],
      "sets": [ { "id": "alpha", "name": "Alpha", "cards": [
          { "id": "a-one", "name": "One", "rarity": "common" },
          { "id": "a-rare", "name": "Rare", "rarity": "rare" } ] } ],
      "packs": [ {
        "name": "Tiny",
        "pools": [
          { "name": "alpha:common", "entries": [ { "card": "a-one" } ] },
          { "name": "alpha:rare", "entries": [ { "card": "a-rare" } ] } ],
        "slots": [ {
          "name": "common",
          "pool": "alpha:common",
          "upgrade": {
            "numerator": 1, "denominator": 8, "pool": "alpha:rare",
            "pity": { "counterKey": "k", "threshold": {{threshold}} } } } ] } ]
    }
    """;

    /// <summary>A card declaring variants (§2.2).</summary>
    internal const string WithVariants = """
    {
      "schemaVersion": 1,
      "rarityLadder": ["common", "mythic"],
      "sets": [
        {
          "id": "alpha",
          "name": "Alpha",
          "cards": [
            { "id": "a-one", "name": "One", "rarity": "common" },
            {
              "id": "ignis",
              "name": "Ignis, the First Flame",
              "rarity": "mythic",
              "abstractCard": "ignis",
              "tags": ["chase"],
              "previousIds": ["ignis-old"],
              "variants": [
                { "variant": "foil" },
                { "variant": "alt-art", "idSuffix": "-aa", "name": "Ignis (Alternate Art)" }
              ]
            }
          ]
        }
      ]
    }
    """;
}
