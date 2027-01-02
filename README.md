# Fortuitous

![Fortuitous icon](https://raw.githubusercontent.com/danielcoop/Fortuitous/main/assets/icon.png)

[![CI](https://github.com/danielcoop/Fortuitous/actions/workflows/ci.yml/badge.svg)](https://github.com/danielcoop/Fortuitous/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/vpre/Fortuitous)](https://www.nuget.org/packages/Fortuitous)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

Fortuitous is an open-source .NET library for collectible card games. Use it to define cards and sets, build booster packs, and open them with repeatable results.

> **Status:** `1.0.1`. The public API is stable: nothing public is removed or changed before `2.0.0`.

## Features

- Build card pools by set, rarity, variant and tag, with odds written as `1 in N`.
- Chain upgrades within a slot, such as `rare → mythic → secret`, with a separate pity guarantee for each tier.
- Reduce or prevent duplicates, both within a pack and against a player's collection.
- Replay past openings. The same seed, content, algorithm version and player context give the same cards on every platform.
- See which slot and pool each card came from, and whether an upgrade or pity produced it.
- Write content in C# or JSON, and generate typed constants from the JSON.
- Add pack prices, free packs, numbered cards and database storage with optional packages.

## Installation

```
dotnet add package Fortuitous
```

Add the other packages as you need them:

| Package | What it adds |
|---|---|
| `Fortuitous` | Cards, sets, packs and the opening engine |
| `Fortuitous.Json` | Loads and writes content as JSON, reads price lists, and [checks card ids](docs/MANIFEST.md) between releases |
| `Fortuitous.Generators` | Generates [typed constants](docs/CONSTANTS.md) from a JSON content file |
| `Fortuitous.Economy` | [Pack prices, bundles and free packs](docs/ECONOMY.md) in your game's own currencies |
| `Fortuitous.Minting` | [Numbered copies](docs/MINTING.md) of limited cards, such as #47 of 500 |
| `Fortuitous.Storage` | [Saves players](docs/STORAGE.md), their currency and numbered copies with EF Core |
| `Fortuitous.Trading` | [Trades](docs/TRADING.md) between two players, numbered copies included |
| `Fortuitous.Scenarios` | Scripted randomness and assertions for your tests |

`Fortuitous.Storage` needs .NET 10. The other runtime libraries target `netstandard2.1`, which Unity and Godot can use. A Windows IL2CPP build has been tested in Unity; Godot has not been tested. See [Unity and Godot](docs/PLATFORMS.md).

## Quick start

This example creates a five-card set, builds a booster pack and opens it:

```csharp
using Fortuitous.Cards;       // catalogue, cards, sets
using Fortuitous.Opening;     // PackOpener, OpeningContext
using Fortuitous.Packs;       // pack definitions, pools, odds
using Fortuitous.Randomness;  // Xoshiro256StarStar

var catalogue = new CatalogueBuilder()
    .WithRarityLadder(Tier.Common, Tier.Uncommon, Tier.Rare, Tier.Mythic)
    .AddSet(Sets.Base, "Base Set", set => set
        .AddCard(new("bulbasaur"), "Bulbasaur", Tier.Common)
        .AddCard(new("charmander"), "Charmander", Tier.Common)
        .AddCard(new("pikachu"), "Pikachu", Tier.Uncommon)
        .AddCard(new("charizard"), "Charizard", Tier.Rare)
        .AddCard(new("mewtwo"), "Mewtwo", Tier.Mythic))
    .Build();

var packs = new PackDefinitionBuilder(catalogue, "Booster");
var baseSet = CardFilter.Any.FromSet(Sets.Base);

// "1 in 8 of this slot is the mythic, the rest are rares" — converted to integer
// weights exactly, and readable back out in the form it was written.
var chase = packs.PoolBuilder("chase")
    .Add(new CardId("mewtwo"), Odds.OneIn(8))
    .Rest(baseSet.RarityAtLeast(Tier.Rare))   // "rare or better", walking the ladder
    .Build();

var pack = packs
    // WithoutVariant() keeps generated foils out — they inherit their base card's rarity,
    // so a filter naming only commons would reach them too.
    .AddSlots(3, "common", packs.Pool("common", baseSet.Rarity(Tier.Common).WithoutVariant()))
    .AddSlot("uncommon", packs.Pool("uncommon", baseSet.Rarity(Tier.Uncommon)))
    .AddSlot("rare", packs.Pool("rare", baseSet.Rarity(Tier.Rare)),
        new SlotUpgrade(1, 8, chase, new PityRule(Pity.Mythic, threshold: 12)))
    .Build();

var result = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed: 12345));

foreach (var card in result.Cards)
{
    Console.WriteLine(card); // charizard from 'rare' (pool 'rare')
}

// Names used more than once are declared once.
static class Sets { public static readonly SetId Base = new("base"); }
static class Pity { public static readonly PityCounterKey Mythic = new("mythic"); }
static class Tier
{
    public static readonly Rarity Common = new("common"), Uncommon = new("uncommon"),
        Rare = new("rare"), Mythic = new("mythic");
}
```

### Pity and duplicate protection

The engine stores nothing between openings. Pass in the player's collection and pity counters, then save the updated counters:

```csharp
var context = new OpeningContext(
    collection,                          // your ICardCollection, asked once per pool
    savedCounters,                       // from the last opening's UpdatedPityCounters
    DuplicateProtection.PreferNew(4));   // unowned cards four times as likely

var result = PackOpener.Open(pack, context, new Xoshiro256StarStar(seed));

Save(result.UpdatedPityCounters); // the engine keeps nothing between openings
```

The collection and counters affect the result, so you need them as well as the seed to replay an opening. Each result includes a `ReplayRecord` with the ownership and counters it used. [The determinism guarantee](docs/DETERMINISM.md) lists everything to save.

## Content in JSON

`Fortuitous.Json` loads the same kind of content from a file:

```jsonc
{
  "schemaVersion": 1,
  "rarityLadder": ["common", "uncommon", "rare", "mythic"],
  "sets": [{
    "id": "base", "name": "Base Set",
    "cards": [
      { "id": "bulbasaur", "name": "Bulbasaur", "rarity": "common" },
      { "id": "charmander", "name": "Charmander", "rarity": "common" },
      { "id": "charizard", "name": "Charizard", "rarity": "rare" },
      { "id": "mewtwo", "name": "Mewtwo", "rarity": "mythic",
        "variants": [{ "variant": "foil" }] }
    ]
  }],
  "packs": [{
    "name": "Booster",
    "pools": [
      { "name": "common", "filter": { "sets": ["base"], "rarities": ["common"] } },
      { "name": "rare", "filter": { "sets": ["base"], "rarities": ["rare"] } },
      // "1 in 8 of this slot is a mythic, the rest are rares" — converted to
      // integer weights exactly, and readable back out in the form written here.
      { "name": "chase",
        "odds": [{ "filter": { "sets": ["base"], "rarities": ["mythic"] }, "oneIn": 8 }],
        "rest": { "sets": ["base"], "rarityAtLeast": "rare" } }
    ],
    "slots": [
      { "name": "common", "pool": "common", "count": 3 },
      { "name": "rare", "pool": "rare",
        "upgrade": { "numerator": 1, "denominator": 8, "pool": "chase",
                     "pity": { "counterKey": "mythic", "threshold": 12 } } }
    ]
  }]
}
```

```csharp
var content = JsonContent.Read(File.ReadAllText("content.json"));
content.TryGetPack("Booster", out var pack);
```

Each variant becomes a separate card, so this file also creates a foil Mewtwo. Unknown properties are rejected, which catches misspelled names when the file loads.

With `Fortuitous.Generators`, you can turn the ids in that file into compile-time constants. [Typed constants](docs/CONSTANTS.md) explains how to add the file to your project.

```csharp
[FortuitousContent("content.json")]
internal static partial class Content { }

CardFilter.Any.FromSet(Content.Sets.Base).RarityAtLeast(Content.Rarities.Rare)
catalogue.GetCard(Content.Cards.Mewtwo)   // delete the card from the file, and this stops compiling
```

## Testing your packs

`Fortuitous.Scenarios` lets a test choose the outcome without searching for a suitable seed:

```csharp
// The 1-in-8 upgrade always fires, whatever the pack looks like.
var result = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysLowest);
OpeningResultAssert.Upgraded(result, slotIndex: 4);
```

## Examples

See the [examples](examples/README.md) for sixteen programs, including a web app and a Unity game.

## Documentation

Read the guides and the API reference on the [documentation website](https://danielcoop.github.io/Fortuitous/), or here:

- [Getting started](docs/GETTING-STARTED.md): modelling a real product, step by step
- [Glossary](docs/GLOSSARY.md): the terms used by the library
- [Determinism](docs/DETERMINISM.md): what is guaranteed, and how to replay an opening
- [Architecture](docs/ARCHITECTURE.md): design decisions, and what is deliberately left out
- [Versioning](docs/VERSIONING.md): what can change between releases
- [Benchmarks](docs/BENCHMARKS.md), [test coverage](docs/COVERAGE.md) and [validation against a real product](docs/REAL-PRODUCT-VALIDATION.md)
- [Roadmap](docs/ROADMAP.md), [changelog](CHANGELOG.md) and [release process](docs/RELEASING.md)

## Building from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
git clone https://github.com/danielcoop/Fortuitous.git
cd Fortuitous
dotnet build
dotnet test
```

## Contributing

Read [CONTRIBUTING.md](CONTRIBUTING.md) before changing the engine. It covers the determinism rules, which are easy to break without a local test failing.

## License

Fortuitous is available under the [MIT License](LICENSE).
