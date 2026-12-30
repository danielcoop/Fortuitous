# Fortuitous

An open-source .NET library for building collectible card experiences: authoring cards and sets, defining packs, and opening them deterministically.

## Status

**`1.0.0-rc.3` — release candidate.** The pack engine is real — set-scoped pools, filters across four axes, `1 in N` odds authoring, multi-tier upgrade slots (`rare → mythic → secret`, a guarantee on each tier), bad-luck protection, duplicate protection, and draw-without-replacement all work, and every card reports where it came from. Pack outcomes are pinned against golden files, the suite runs on x64 and ARM64, and **the public API is frozen and pinned to a checked-in listing** — anything added or removed is a deliberate edit to a reviewed file.

Why a release candidate rather than `1.0.0`: nothing outside this repository has consumed the library yet. The other reason, a Unity device build, was settled on 2026-12-14. An IL2CPP player with stripping at High opened every pack identically to the desktop golden files. A serialization regression between M4 and M6 passed every test and would have failed first on a device, which is why that build mattered. See [PLATFORMS.md](docs/PLATFORMS.md).

- [Getting started](docs/GETTING-STARTED.md) — modelling a real product, and the places the obvious move is the wrong one
- [Typed constants](docs/CONSTANTS.md) — generating `Content.Cards.Mewtwo` from a content document, in .NET and in Unity
- [Glossary](docs/GLOSSARY.md) — every term the library uses, what it means here, and the type that carries it
- [The determinism guarantee](docs/DETERMINISM.md) — what it covers, what to persist to replay, what breaks it
- [Unity and Godot](docs/PLATFORMS.md) — what CI checks, the Unity device build it cannot, and why Godot is unverified
- [Benchmarks](docs/BENCHMARKS.md) — the performance baseline and what it decided
- [Versioning](docs/VERSIONING.md) — what a version number is allowed to mean, including the change SemVer cannot express
- [Coverage](docs/COVERAGE.md) — what is measured, and why this repository's worst bug was in fully covered code
- [Changelog](CHANGELOG.md) · [Releasing](docs/RELEASING.md)

## Getting started

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download) to build. The library targets `netstandard2.1` so it can be consumed from Unity and Godot.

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

Every name is a typed value, so a set id cannot land where a rarity belongs, and a pool whose filter
names something the catalogue does not hold refuses to build rather than quietly missing a tier.
Author your content in JSON and [the constants write themselves](docs/CONSTANTS.md).

Pity counters and the player's collection are inputs, never hidden state:

```csharp
var context = new OpeningContext(
    collection,                          // your ICardCollection, asked once per pool
    savedCounters,                       // from the last opening's UpdatedPityCounters
    DuplicateProtection.PreferNew(4));   // unowned cards four times as likely

var result = PackOpener.Open(pack, context, new Xoshiro256StarStar(seed));

Save(result.UpdatedPityCounters); // the engine keeps nothing between openings
```

## Authoring content in JSON

`Fortuitous.Json` loads the same model from a versioned document, with source-generated converters so it stays AOT-safe on IL2CPP:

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

Reference `Fortuitous.Generators` and the same file becomes compile-time constants, with nothing added to your build output:

```csharp
[FortuitousContent("content.json")]
internal static partial class Content { }

CardFilter.Any.FromSet(Content.Sets.Base).RarityAtLeast(Content.Rarities.Rare)
catalogue.GetCard(Content.Cards.Mewtwo)   // delete the card from the file, and this stops compiling
```

See [Typed constants](docs/CONSTANTS.md).

A card declares its variants and the loader expands them into separate printings — the runtime model never grows a Card × Variant axis. Unknown properties are **rejected**, not ignored: a document with `"rarties"` in it would otherwise load with every rarity silently defaulted.

## Validated against a real product

Fortuitous is checked against a real Magic: The Gathering Play Booster — real card data from Scryfall, real pack structure, and the odds Wizards published for it. Every published figure reproduces within tolerance:

```
[ok ] The List replaces a common           1.531%   published   1.500%  (official)
[ok ] Land is spring                      39.880%   published  40.000%  (official)
[ok ]   ...and foil                        8.003%   published   8.000%  (official)
[ok ] Rare slot upgrades to mythic        14.394%   published  14.286%  (reported)
```

One structural property did not, and the write-up says so plainly: a real booster cannot deal the same common twice, while Fortuitous draws each slot independently and produced one in **23.2%** of packs. That divergence fired a decision trigger recorded long before the evidence arrived — and the escape hatch it authorised is now built, so the same simulation reports **0.000%** with every published figure still reproduced:

```
[ok ] Packs with a duplicate common        0.000%   published   0.000%  (collation)
```

It is an opt-in pool property, because turning it on changes results for every seed drawing from that pool:

```csharp
builder.PoolBuilder("commons").AddAll(commons).WithoutReplacement().Build()
```

See [`examples/10-real-product-validation`](examples/10-real-product-validation) and [docs/M5-FINDINGS.md](docs/M5-FINDINGS.md).

## Try it

[`examples/`](examples/) holds fifteen example programs, numbered in the order they are worth reading. Between them they demonstrate every public type in the shipped runtime assemblies — the index has a feature-to-example map.

```
dotnet run --project examples/01-hello-pack
```

| # | Example | What it teaches |
|---|---|---|
| 01 | [`01-hello-pack`](examples/01-hello-pack) | The whole library in one file: cards, a pack, an opening |
| 02 | [`02-catalogue-and-identity`](examples/02-catalogue-and-identity) | Printings, variants, ids, the rarity ladder, aliases, load-time validation |
| 03 | [`03-filters-and-pools`](examples/03-filters-and-pools) | Every filter axis, three ways to author a pool, exact odds, without-replacement |
| 04 | [`04-slots-and-upgrades`](examples/04-slots-and-upgrades) | Slots, multi-tier upgrade chains, a pity rule per tier, provenance |
| 05 | [`05-collections-and-duplicates`](examples/05-collections-and-duplicates) | `ICardCollection`, owned cards, the three duplicate-protection policies |
| 06 | [`06-determinism-and-replay`](examples/06-determinism-and-replay) | The contract's four terms, the replay record, server-side verification, your own PRNG |
| 07 | [`07-json-content`](examples/07-json-content) | The whole document schema, generated constants, error paths, round-tripping, schema versions |
| 08 | [`08-testing-with-scenarios`](examples/08-testing-with-scenarios) | Scripted draws, provenance assertions, N+1 detection |
| 09 | [`09-interactive-console`](examples/09-interactive-console) | An app you drive yourself |
| 10 | [`10-real-product-validation`](examples/10-real-product-validation) | A real product, checked against its published odds |
| 11 | [`11-blazor-pack-opening`](examples/11-blazor-pack-opening) | A Blazor web app: 3D pack opening, server-side openings |
| 12 | [`12-unity-pack-opening`](examples/12-unity-pack-opening) | A Unity game: the library as plugin DLLs, an animated opening, an IL2CPP build |
| 13 | [`13-saving-a-player`](examples/13-saving-a-player) | `Fortuitous.Storage`: a player in a database, and two requests at once |
| 14 | [`14-numbered-copies`](examples/14-numbered-copies) | Ignis #1 of 3: selling out, a request sent twice, and numbering without a database |
| 15 | [`15-paying-for-packs`](examples/15-paying-for-packs) | `Fortuitous.Economy`: free packs on a timer, two currencies, bundles, prices in JSON, and a history |

The interactive one is worth five minutes by hand:

```
dotnet run --project examples/09-interactive-console
```

Then `open emberfall`, or `open emberfall 12345` twice to watch the same seed reproduce the same pack exactly. `collection` shows what you own, and `protection` turns duplicate protection on — open that same seed again and the pack is different, because your collection is part of the context the opening reads.

## Design

Three decisions shape everything else:

**Opening is a pure function.** `Open(pack, context, rng)` has no hidden state — pity counters and player collections arrive as explicit inputs, and updated counters leave on the result. Openings are replayable, parallelisable, and verifiable server-side. The flip side is that the context is part of what a replay must reproduce: the same seed under a different collection is a different opening.

**Determinism is a contract, not a convenience.** The same seed, content, algorithm version, and context produce the same result across processes, platforms, and machines. Fortuitous ships its own specified PRNG rather than using `System.Random`, whose seeded sequence Microsoft explicitly declines to guarantee across .NET versions.

**Rarity is a label; probability lives in packs.** A card isn't rare because it carries a low weight — it's rare because the pack has one rare slot and ten common ones. Rebalancing pack maths never touches card data, and the same card can be common in one product and rare in another.

**Upgrades chain, so a slot can be several tiers deep.** `rare → mythic → secret` is authored as nested `SlotUpgrade`s, which keeps each tier's odds relative to the tier below — "1 in 25" means one in twenty-five mythics, the way an odds sheet writes it — and lets **every tier carry its own guarantee**. A tier is only reached when the tier below it fires, so a guarantee on the second tier counts mythics rather than packs.

Results carry **per-slot provenance**: which slot produced each card, which pool it was drawn from, whether an upgrade fired, how far up the chain it went, whether that was luck or bad-luck protection, and whether duplicate protection reshaped the draw. That serves reveal sequencing, analytics, and audit — without the library taking any position on presentation.

Duplicate protection **reweights the pool; it never rejects and redraws**. Rejection sampling would quietly skew the odds you authored, so an owned card is either excluded or weighted down before the single selection roll — and when a player owns everything a slot could offer, the result says so rather than failing.

Every result also carries a **replay record**: the algorithm version that produced it, the ownership it read, and the pity counters as they stood. Replaying an opening naively would mean reproducing the player's entire collection; the engine only ever asks about the pools it touched, so what actually influenced the outcome is small enough to store per opening.

```csharp
var record = result.ReplayRecord!;

if (record.AlgorithmId != "xoshiro256**/1")
{
    // Refuse rather than replay: the same seed against a different generator is a
    // different opening wearing the same number.
}
```

Content authored in JSON is held to a strict standard: it must reproduce the golden files written from code-first content **byte for byte** — every card, slot, pool, upgrade source, counter and replay record.

Determinism is documented as a contract in its own right — [docs/DETERMINISM.md](docs/DETERMINISM.md) covers its four terms, the versioning policy, and exactly what a consumer must persist to replay an opening. See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for the full design, including what is deliberately excluded and why.

## Testing

`Fortuitous.Scenarios` lets tests state the outcome they want instead of hunting for a seed that produces it:

```csharp
// The 1-in-8 upgrade always fires, whatever the pack looks like.
var result = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysLowest);
OpeningResultAssert.Upgraded(result, slotIndex: 4);
```

`RecordingCardCollection` stands in for a player's storage and counts how the engine questioned it, so a test can pin the property that matters: one bulk question per pool, never one per card.

Determinism itself is guarded three ways, because it is the kind of promise that fails silently for somebody else, months later:

- **Golden files** pin whole pack outcomes for known seeds, under a non-empty context. A diff means an opening that already existed now produces different cards.
- **The suite runs on x64 and ARM64** in CI. No amount of testing on one architecture can catch a difference between two.
- **`SelectionPathAuditTests` reads the source** on every build: no floating point, ordinal comparison only, every `foreach` in core justified. A `double` in the selection path gives the right answer on the machine that wrote it, which is exactly why a behavioural test cannot find it.

The same posture covers two other promises that fail silently. The **public API** of each shipped assembly is pinned to a checked-in listing, so widening the surface is an edit to a reviewed file rather than a side effect. And the `netstandard2.1` promise is checked rather than assumed: a `netstandard2.1` consumer at `LangVersion 8.0` compiles against the whole API on every test run, and serialization is asserted to resolve through the source-generated context — a guard added after discovering the loader had silently regressed to reflection, which every test passed and no device build would have.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) — particularly the determinism discipline, which is easy to violate by accident and invisible in local testing.

## License

[MIT](LICENSE)
