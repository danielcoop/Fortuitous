# Changelog

All notable changes to Fortuitous are recorded here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the versioning rules — including the
one SemVer has no vocabulary for — are in [docs/VERSIONING.md](docs/VERSIONING.md).

> **Read this line first on every release.** If a release changes
> `Xoshiro256StarStar.AlgorithmId`, it is stated at the top of that release's entry and the version
> is a major, whatever else changed. An algorithm change breaks no compilation and invalidates every
> persisted seed, so it cannot be left for a reader to find further down.

---

## [1.0.0-rc.4] — 2026-12-30

The generator is still `xoshiro256**/1`. No existing seed opens a different pack.

### Changed

- **Breaking, for anyone using `Fortuitous.Minting` from `rc.3`: its EF Core half is now in
  `Fortuitous.Storage`.** To upgrade:
  1. Reference `Fortuitous.Storage`, and add `using Fortuitous.Storage;`.
  2. Replace `Minter` with `CopyStore`. Its methods are unchanged.
  3. Replace `MintingConflictException` with `PlayerConflictException`.
  4. Create a migration. It adds two columns, `ShuffleKey` and `AwaitsNumbers`. Numbers already issued
     stay as they are.
- **`Fortuitous.Minting` no longer needs .NET 10 or EF Core.** It targets `netstandard2.1`.

### Added

- Every package has an icon.
- **`CopyLedger`**, in `Fortuitous.Minting` — numbers copies with no database, for a game that keeps its
  own save file. It counts to 500 in that save, not in the world
  ([docs/MINTING.md](docs/MINTING.md)).
- **Shuffled numbers.** With `NumberOrder.Shuffled`, or a random source passed to `CopyLedger.Mint`, the
  first copy of a limited card can be any number rather than always #1. Each still comes up once. In
  order remains the default.
- **`Fortuitous.Economy`** — a new package for what a pack costs: prices in your game's own currencies,
  bundle prices, and free packs that come back on a timer or at a daily reset. `ShortenWait` and
  `SkipWait` bring the next one sooner, and charge nothing. Targets `netstandard2.1`, needs no database,
  and handles no real money ([docs/ECONOMY.md](docs/ECONOMY.md)).
- **`Fortuitous.Storage` saves it with the player**, after `AddFortuitousEconomy()`: `PlayerSnapshot.Purse`,
  `Pay`, `PayForBundle` and `WithPurse`. `AddFortuitousEconomy(keepHistory: true)` also records every
  change, for `FindPurseHistoryAsync`.
- **`JsonPrices` reads a price list from JSON.** `Fortuitous.Json` now depends on `Fortuitous.Economy`.
- **`SaveAsync` can take an id for the opening**, and saves each one once, so a request sent twice is not
  charged twice. `WasSavedAsync` says whether one is done.

---

## [1.0.0-rc.3] — 2026-12-30

The generator is still `xoshiro256**/1`. No existing seed opens a different pack: only content that
declares a print run can tell the difference.

### Added

- **`PrintRun`** — a card can say its copies are told apart and how many exist:
  `PrintRun.Limited(500)` or `PrintRun.Unlimited`, through a new overload of `SetBuilder.AddCard`.
  Generated variants state their own and never inherit one.
- **Duplicate protection leaves limited cards alone.** Owning `#47` does not make `#48` a duplicate, so
  an owned limited card stays in the pool while something new remains there. Once a player owns
  everything in the pool, it is drawn at its normal odds.
- **Schema version 3**: `"printRun": { "size": 500 }` or `{ "unlimited": true }` on a card or a
  variant. Versions 1 and 2 are read unchanged. Documents are now written as version 3, which `rc.2`
  and earlier refuse to read.
- **`Fortuitous.Minting`** — a new package that numbers the copies of a card with a print run, such as
  #47 of 500, in your own EF Core `DbContext`. No number is issued twice, a limited card stops at its
  limit, and an opening sent twice is granted once. Tested on SQLite, PostgreSQL and MySQL. Needs
  .NET 10 ([docs/MINTING.md](docs/MINTING.md)).

### Fixed

- **`Fortuitous.Storage` on MySQL:** two first saves of the same new player, loaded inside your own
  transaction, could fail with a raw `DbUpdateException`. It is now `PlayerConflictException`.

### Known limitations

- **A pack can still draw a limited card that is sold out.** An opening cannot know, so
  `Fortuitous.Minting` refuses the whole pack and the game opens another.

---

## [1.0.0-rc.2] — 2026-12-30

The generator is still `xoshiro256**/1`. Every seed opens the same pack as it did in `rc.1`, and
nothing in the existing packages changed.

### Added

- **`Fortuitous.Storage`** — saves players in your own EF Core `DbContext`: card counts and pity
  counters, loaded as an immutable snapshot, saved in one transaction with your own changes. A save
  that would overwrite another one is refused with `PlayerConflictException`. Tested on
  SQLite, PostgreSQL and MySQL. Needs .NET 10, so it is
  for servers and desktop apps, not Unity or Godot ([docs/STORAGE.md](docs/STORAGE.md)).

### Known limitations

- **Storage holds a count per printing.** Numbered copies are planned (ROADMAP M12), and storing them
  may need a migration when they arrive.

---

## [1.0.0-rc.1] — 2026-12-30

**The generator is `xoshiro256**/1`. This is its first published version, so no persisted seed
predates it.**

First public release, as a release candidate. The public surface is frozen and pinned; the engine is
complete. See [Why a release candidate](#why-a-release-candidate) below.

### Namespaces

Core is organised into one namespace per component, matching its source folders:
`Fortuitous.Cards`, `Fortuitous.Packs`, `Fortuitous.Opening`, `Fortuitous.Collections` and
`Fortuitous.Randomness`. `Fortuitous.Json` and `Fortuitous.Scenarios`
keep their own. Which type lives where is in [ARCHITECTURE §8.1](docs/ARCHITECTURE.md).

### Content authoring

- **Every authoring method takes a typed value, and none takes a string**: `CardId`, `SetId`,
  `Rarity`, `VariantDescriptor`, `AbstractCardId`, `Tag`, `PityCounterKey`. Text enters through their
  constructors or through a JSON document, and nowhere else.
- **A pool whose filter names something the catalogue does not hold refuses to build**, naming it —
  including one misspelt name among several, which would otherwise build a pool missing a tier.
- `Catalogue.GetCard` and `GetSet` for names your code expects to exist, beside `TryGetCard` and
  `TryGetSet` for ids that arrive from storage.
- All seven are validated value types with ordinal comparison throughout.
- `CardDefinition` as a **printing**: 1:1 with a set. Variants (foil, alt-art) are separate
  printings linked by an optional `AbstractCardId`, not an orthogonal axis.
- `Catalogue` with load-time validation: duplicate ids, cross-set mismatches and alias collisions
  throw `CatalogueValidationException`; suspicions surface on `Diagnostics`.
- **Card id aliases** (`previousIds`) with silent lookup fallback, explicit `Resolve` reporting
  redirection, and load-time collision detection — the one failure mode that otherwise corrupts a
  persisted collection silently.
- `RarityLadder` for declared ordering, with unranked side tiers that never satisfy a comparison
  filter.
- Load-time diagnostics for the mistakes that are otherwise invisible: `CaseOnlyIdCollision`,
  `CaseOnlyAbstractCardCollision`, and `RarityNotOnLadder` — the last catching a rarity typo that
  would otherwise be accepted as an unranked tier and silently never drawn.

### Packs and opening

- `CardPool` with **integer** weights, and `Odds` authoring sugar: `1 in N` converts exactly through
  a common denominator and reads back out in the form it was written.
- `CardFilter` across four axes — set, rarity (exact and ladder comparison), variant, tag. Each
  method adds an alternative within its axis; the axes are ANDed.
- `PackDefinition`, `PackSlot`, and `SlotUpgrade` — "the rare slot becomes a mythic 1 in 8", as an
  exact integer ratio.
- **Multi-tier upgrades.** A `SlotUpgrade` may carry an upgrade of its own, so one slot can read
  `rare -> mythic -> secret` with each tier's odds relative to the tier below and **its own pity
  rule**. A slot with a single upgrade consumes exactly the draws it always did, so no persisted
  seed is affected; a chained slot consumes one upgrade roll per tier it reaches.
- `PityRule` bad-luck protection, counting attempts, with counters held by the consumer and returned
  on the result. On a chain, each tier counts attempts at *that* tier — a guarantee on the second
  tier counts mythics, not packs.
- `DuplicateProtection` — `ExcludeOwned` and `PreferNew(factor)`, reshaping the pool before the
  single selection roll rather than rejecting and redrawing.
- `CardPool.DrawsWithoutReplacement` — opt-in, so no persisted seed is invalidated by its existence.
- `PackOpener.Open(pack, context, rng)` as a pure function. State arrives on `OpeningContext` and
  leaves on `OpeningResult`.
- Per-card provenance: slot index, slot name, pool name, `UpgradeSource`, `UpgradeTier`,
  `DuplicateProtectionOutcome`.

### Determinism

- `Xoshiro256StarStar` — xoshiro256\*\* seeded via SplitMix64, pinned against an independently
  computed reference sequence, published as `AlgorithmId` `xoshiro256**/1`.
- `IRandomSource` asks only for a bounded draw, keeping the unbiased reduction inside the contract.
- `SeedSource` — a thread-safe, singleton-safe supply of unpredictable seeds. Share it across
  requests; build a new `Xoshiro256StarStar` per opening from the seed it hands out. Generators are
  not thread-safe and must not be shared.
- `OpeningReplayRecord` carrying the algorithm id, the ownership read per pool, the pity counters
  as read, and — when supplied through `OpeningContext.WithContentId` — an id for the content the
  opening ran against, so a replay can refuse after a content patch instead of silently diverging.
- `PackDefinition.PityCounterKeys`, so a consumer can validate counter keys against their storage at
  load time.
- Golden-file regression tests pinning whole pack outcomes under a non-empty context, verified on
  x64 and ARM64.

### Content loading

- `Fortuitous.Json` — a versioned schema with source-generated, AOT-safe serialization. Unknown
  properties are rejected rather than ignored, and every document error names the failing path.
- Writing normalises pools to explicit entries: round-tripping preserves behaviour, not authoring
  shape.
- **Schema version 2**: an `upgrade` may nest an `upgrade`, for multi-tier slots. Version 1
  documents are read unchanged — the field is optional and the meaning of nothing else moved — and
  a document that uses the field while declaring version 1 is refused with the path and the version
  it needs, rather than loading here and being silently misread by the build it claims to target.
  `JsonContent.SchemaVersion` is the version this build writes and the newest it reads.

### Compile-time constants

- `Fortuitous.Generators` — a source generator that turns a JSON content document into typed
  constants: `Content.Cards.Mewtwo`, `Content.Sets.Base`, `Content.PityCounters.Mythic`. A misspelt or
  deleted name is a compile error. Ships as an analyzer and adds nothing to the build output. Not yet
  run in a Unity editor ([docs/CONSTANTS.md](docs/CONSTANTS.md)).

### Test support

- `Fortuitous.Scenarios` — `ScriptedRandomSource`, `RandomSources.AlwaysLowest`/`AlwaysHighest`,
  `RecordingCardCollection`, and `OpeningResultAssert` (including `UpgradedToTier`, for chained
  slots). State the outcome you want instead of hunting for a seed that produces it.

### Platform

- The three runtime packages target `netstandard2.1` for Unity and Godot. Core takes **no** package
  dependencies.
- A `netstandard2.1` consumer project at `LangVersion 8.0` compiles against the whole public API on
  every test run, so the promise is checked rather than asserted.

### Known limitations

- **Core cannot identify content for you.** The replay record carries a content id only if you supply
  one through `OpeningContext.WithContentId`.
- **`Xoshiro256StarStar` is stateful and not thread-safe.** Use one generator per opening; never
  share one across concurrent openings.
- **`AbstractCardId` carries no stability guarantee.** Resolved deliberately — see below.

### Privacy

- **Fortuitous collects and transmits nothing.** No telemetry, no network access, no analytics, in
  any configuration — there is no flag because there is nothing to switch off. Core takes no package
  dependencies at all. If you are filling in an app-store privacy declaration or a console
  networking questionnaire, this library contributes nothing to it.

### Why a release candidate

Two things were genuinely unverified rather than merely unlisted: no Unity device build had run, and
nothing outside this repository had consumed the library. The first is now done. A Unity 6000.7.0f1
IL2CPP player with stripping at High passed every check on 2026-12-14
([docs/PLATFORMS.md](docs/PLATFORMS.md)). The second still stands. The M4-to-M6 serialization regression would have failed
first on a device and nowhere else, which is the standing argument for not calling this `1.0.0`
until a device has run it.

### Decisions worth knowing about

- **`AbstractCardId` has an explicit documented non-guarantee** rather than alias machinery
  (ARCHITECTURE §12 Q1). Aliases protect `CardId` because it is the key a collection is stored
  under; an abstract card id is never that key — core carries it and never consults it. A new
  `CaseOnlyAbstractCardCollision` diagnostic reports the one hazard that is identical in kind.
- **Duplicate protection reshapes a pool once per pool per opening**, not once per slot — 58% of the
  time and 49% of the allocation of a protected opening, with every golden file byte-identical.
- **Per-slot duplicate-protection opt-out was decided against** for v1: protection describes the
  player, not the pack. Additive if a consumer ever needs it.
- **Individually identifiable instances are deferred**: v1 is fungible-only, a collection is a count
  per printing.

[1.0.0-rc.4]: https://github.com/danielcoop/Fortuitous/releases/tag/v1.0.0-rc.4
[1.0.0-rc.3]: https://github.com/danielcoop/Fortuitous/releases/tag/v1.0.0-rc.3
[1.0.0-rc.2]: https://github.com/danielcoop/Fortuitous/releases/tag/v1.0.0-rc.2
[1.0.0-rc.1]: https://github.com/danielcoop/Fortuitous/releases/tag/v1.0.0-rc.1
