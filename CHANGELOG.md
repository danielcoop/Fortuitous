# Changelog

All notable changes to Fortuitous are recorded here. The format follows [Keep a
Changelog](https://keepachangelog.com/en/1.1.0/), and the versioning rules are in
[docs/VERSIONING.md](docs/VERSIONING.md).

> **Read this line first on every release.** If a release changes
> `Xoshiro256StarStar.AlgorithmId`, it is stated at the top of that release's entry and the version
> is a major, whatever else changed. An algorithm change breaks no compilation and invalidates every
> persisted seed, so it cannot be left for a reader to find further down.

---

## [1.1.0] — unreleased

The generator is still `xoshiro256**/1`. No existing seed opens a different pack.

### Added

- **`ContentManifest` checks that released card ids still mean the same cards.** Keep the file it writes beside
  your content, and compare the two in a test. It finds ids that were lost, changed or reused, before players
  lose cards. It is optional, and is in `Fortuitous.Json` ([guide](docs/MANIFEST.md)).
- **`Fortuitous.Trading` is a new package: two players swap cards, or one gives the other a gift.** A numbered
  copy keeps its number. `TradeStore`, in `Fortuitous.Storage`, moves both sides or neither, and a trade sent
  twice happens once. It needs `AddFortuitousTrading` and a migration, and only if you use it
  ([guide](docs/TRADING.md)).

### Changed

- **`MintedCopy.PlayerId` is the player who has the copy**, which a trade can change. Without trades it is still
  the player who pulled it.

---

## [1.0.1] — 2027-01-02

The generator is still `xoshiro256**/1`. No existing seed opens a different pack.

### Fixed

- **The replay record left out pity counters in packs that have more than one.** Only the first counter a
  pack read was sure to be in `OpeningReplayRecord.PityCountersRead`; a later one with misses against it was
  missing. `PlayerSnapshot.Apply` then refused the opening with an `ArgumentException`, and a replay from the
  record could give different cards. The cards drawn and `UpdatedPityCounters` were always right. Records
  saved by earlier versions still lack those counters.

---

## [1.0.0] — 2026-12-31

The first stable release. The generator is still `xoshiro256**/1`, and no existing seed opens a different
pack.

The packages behave exactly as they did in `1.0.0-rc.4`. From here the public API follows
[the versioning rules](docs/VERSIONING.md): nothing public is removed or changed before `2.0.0`.

### Tested

- `Fortuitous.Generators`, `Fortuitous.Json`, `Fortuitous.Minting` and `Fortuitous.Economy` in Unity
  6000.7.0f1, in the editor and in a Windows IL2CPP build ([docs/PLATFORMS.md](docs/PLATFORMS.md)). Phones
  and Godot have not been tested.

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
- **`CopyLedger`**, in `Fortuitous.Minting`, numbers copies with no database, for a game that keeps its
  own save file. It counts to 500 in that save, not in the world
  ([docs/MINTING.md](docs/MINTING.md)).
- **Shuffled numbers.** With `NumberOrder.Shuffled`, or a random source passed to `CopyLedger.Mint`, the
  first copy of a limited card can be any number, not always #1. Each still comes up once. In
  order remains the default.
- **`Fortuitous.Economy`** is a new package for what a pack costs: prices in your game's own currencies,
  bundle prices, and free packs that come back on a timer or at a daily reset. `ShortenWait` and
  `SkipWait` bring the next one sooner, and charge nothing. It targets `netstandard2.1`, needs no
  database, and handles no real money ([docs/ECONOMY.md](docs/ECONOMY.md)).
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

- **`PrintRun`** lets a card say that its copies are told apart, and how many exist:
  `PrintRun.Limited(500)` or `PrintRun.Unlimited`, through a new overload of `SetBuilder.AddCard`.
  Generated variants state their own and never inherit one.
- **Duplicate protection leaves limited cards alone.** Owning `#47` does not make `#48` a duplicate, so
  an owned limited card stays in the pool while something new remains there. Once a player owns
  everything in the pool, it is drawn at its normal odds.
- **Schema version 3**: `"printRun": { "size": 500 }` or `{ "unlimited": true }` on a card or a
  variant. Versions 1 and 2 are read unchanged. Documents are now written as version 3, which `rc.2`
  and earlier refuse to read.
- **`Fortuitous.Minting`** is a new package that numbers the copies of a card with a print run, such as
  #47 of 500, in your own EF Core `DbContext`. No number is issued twice, a limited card stops at its
  limit, and an opening sent twice is granted once. It is tested on SQLite, PostgreSQL and MySQL, and
  needs .NET 10 ([docs/MINTING.md](docs/MINTING.md)).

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

- **`Fortuitous.Storage`** saves players in your own EF Core `DbContext`. It loads card counts and pity
  counters as an immutable snapshot, and saves them in one transaction with your own changes. A save
  that would overwrite another one is refused with `PlayerConflictException`. It is tested on SQLite,
  PostgreSQL and MySQL. It needs .NET 10, so it is for servers and desktop apps, not Unity or Godot
  ([docs/STORAGE.md](docs/STORAGE.md)).

### Known limitations

- **Storage holds a count per printing.** Numbered copies are planned (ROADMAP M12), and storing them
  may need a migration when they arrive.

---

## [1.0.0-rc.1] — 2026-12-30

**The generator is `xoshiro256**/1`. This is its first published version, so no persisted seed
predates it.**

The first public release, as a release candidate. The engine is complete, and the public API is frozen and
checked on every build. [Why a release candidate](#why-a-release-candidate) is explained below.

### Namespaces

Core has one namespace per component, matching its source folders: `Fortuitous.Cards`, `Fortuitous.Packs`,
`Fortuitous.Opening`, `Fortuitous.Collections` and `Fortuitous.Randomness`. `Fortuitous.Json` and
`Fortuitous.Scenarios` keep their own. [ARCHITECTURE §8.1](docs/ARCHITECTURE.md) lists which type lives
where.

### Content authoring

- **Every authoring method takes a typed value, and none takes a string**: `CardId`, `SetId`, `Rarity`,
  `VariantDescriptor`, `AbstractCardId`, `Tag` and `PityCounterKey`. Text enters only through their
  constructors or a JSON document. All seven check their value and compare ordinally.
- **A pool refuses to build if its filter names something the catalogue does not hold**, and says which
  name. This includes one misspelt name among several, which would otherwise build a pool missing a tier.
- `Catalogue.GetCard` and `GetSet` are for names your code expects to exist. `TryGetCard` and `TryGetSet`
  are for ids that come from storage.
- `CardDefinition` is a **printing**, and belongs to exactly one set. Variants such as foil and alternate
  art are separate printings, linked by an optional `AbstractCardId`.
- `Catalogue` validates content when it is built. Duplicate ids, cards in the wrong set and alias
  collisions throw `CatalogueValidationException`. Anything merely suspicious appears on `Diagnostics`.
- **Card id aliases** (`previousIds`): an ordinary lookup finds a card by its old id, and `Resolve` says
  when that happened. Reusing an old id for a different card is an error at load time, because it would
  silently corrupt saved collections.
- `RarityLadder` declares the order of rarities. Tiers left off it have no rank and never match a
  comparison filter.
- Three diagnostics cover mistakes that are hard to see: `CaseOnlyIdCollision`,
  `CaseOnlyAbstractCardCollision` and `RarityNotOnLadder`. The last catches a misspelt rarity, which would
  otherwise become an unranked tier that is never drawn.

### Packs and opening

- `CardPool` uses **integer** weights. `Odds` lets you write `1 in N`, which converts exactly and reads
  back in the form you wrote.
- `CardFilter` has four axes: set, rarity (exact or by ladder), variant and tag. Each method adds an
  alternative within its axis, and the axes are ANDed.
- `PackDefinition`, `PackSlot` and `SlotUpgrade` describe a pack. An upgrade such as "the rare slot
  becomes a mythic 1 in 8" is an exact integer ratio.
- **Multi-tier upgrades.** A `SlotUpgrade` may carry an upgrade of its own, so one slot can read
  `rare -> mythic -> secret`. Each tier's odds are relative to the tier below, and each has **its own pity
  rule**. A slot takes one upgrade roll for each tier it reaches, so a slot with a single upgrade takes
  exactly one.
- `PityRule` protects against bad luck by counting attempts. Your game keeps the counters, and the result
  returns the updated ones. On a chain, each tier counts attempts at *that* tier, so a guarantee on the
  second tier counts mythics, not packs.
- `DuplicateProtection` offers `ExcludeOwned` and `PreferNew(factor)`. Both reshape the pool before the
  single selection roll, and never reject a card and draw again.
- `CardPool.DrawsWithoutReplacement` stops one pack giving the same printing twice. It is off unless you
  ask for it.
- `PackOpener.Open(pack, context, rng)` is a pure function. State arrives on `OpeningContext` and leaves on
  `OpeningResult`.
- Every card says where it came from: slot index and name, pool name, `UpgradeSource`, `UpgradeTier` and
  `DuplicateProtectionOutcome`.

### Determinism

- `Xoshiro256StarStar` is xoshiro256\*\* seeded via SplitMix64. It is checked against an independently
  computed reference sequence, and its `AlgorithmId` is `xoshiro256**/1`.
- `IRandomSource` asks only for a bounded draw, so the unbiased reduction is part of the contract.
- `SeedSource` supplies unpredictable seeds and is safe to share between threads, for example as a
  singleton. Build a new `Xoshiro256StarStar` for each opening from the seed it gives you. Generators are
  not thread-safe and must not be shared.
- `OpeningReplayRecord` carries the algorithm id, the ownership read per pool, and the pity counters as
  read. If you supply a content id through `OpeningContext.WithContentId`, it carries that too, so a replay
  can refuse after a content patch instead of giving different cards.
- `PackDefinition.PityCounterKeys` lets you check counter keys against your storage at load time.
- Golden-file tests pin whole pack outcomes under a non-empty context, on x64 and ARM64.

### Content loading

- `Fortuitous.Json` reads and writes a versioned schema with source-generated, AOT-safe serialization. It
  rejects unknown properties, and every document error names the path that failed.
- Writing turns pools into explicit entries. The written document opens the same packs, but may not look
  like the one you wrote.
- **Schema version 2**: an `upgrade` may contain an `upgrade`, for multi-tier slots. The field is optional
  and nothing else changed, so version 1 documents are read unchanged. A document that uses the field while
  declaring version 1 is refused, with the path and the version it needs, because a build that reads only
  version 1 would misread it. `JsonContent.SchemaVersion` is the version this build writes and the newest it
  reads.

### Compile-time constants

- `Fortuitous.Generators` is a source generator that turns a JSON content document into typed constants:
  `Content.Cards.Mewtwo`, `Content.Sets.Base`, `Content.PityCounters.Mythic`. A misspelt or deleted name is
  a compile error. It ships as an analyzer and adds nothing to the build output. It has not yet been run in
  a Unity editor ([docs/CONSTANTS.md](docs/CONSTANTS.md)).

### Test support

- `Fortuitous.Scenarios` lets a test state the outcome it wants, so you do not have to search for a seed. It
  has `ScriptedRandomSource`, `RandomSources.AlwaysLowest` and `AlwaysHighest`, `RecordingCardCollection`,
  and `OpeningResultAssert`, which includes `UpgradedToTier` for chained slots.

### Platform

- The three runtime packages target `netstandard2.1` for Unity and Godot. Core has **no** package
  dependencies.
- Every test run compiles a `netstandard2.1` project at `LangVersion 8.0` against the whole public API.

### Known limitations

- **Core cannot identify content for you.** The replay record carries a content id only if you supply one
  through `OpeningContext.WithContentId`.
- **`Xoshiro256StarStar` holds state and is not thread-safe.** Use one generator per opening, and never
  share one between openings that run at the same time.
- **`AbstractCardId` has no stability guarantee**, on purpose. The reason is under
  [Decisions worth knowing about](#decisions-worth-knowing-about).

### Privacy

- **Fortuitous collects and transmits nothing.** It has no telemetry, analytics or network access in any
  configuration, so there is no setting to turn off. If you are filling in an app-store privacy
  declaration or a console networking questionnaire, this library adds nothing to it.

### Why a release candidate

Two things had not been tested: no Unity device build had run, and nothing outside this repository had used
the library. The first is now done. A Unity 6000.7.0f1 IL2CPP player with stripping at High passed every
check on 2026-12-14 ([docs/PLATFORMS.md](docs/PLATFORMS.md)). It mattered because an earlier serialization
bug, since fixed, would have failed only on a device. The second is still true.

### Decisions worth knowing about

- **`AbstractCardId` has no stability guarantee**, and no aliases (ARCHITECTURE §2.3). Aliases protect
  `CardId` because collections are stored under it. An abstract card id is never used that way: core carries
  it and never reads it. `CaseOnlyAbstractCardCollision` reports two that differ only by case.
- **Duplicate protection reshapes a pool once per opening**, however many slots share it. That cut the time
  of a protected opening by 58% and its allocation by 49%, with every golden file byte-identical.
- **Turning duplicate protection off for one slot was decided against** for v1, because protection
  describes the player, not the pack. It could be added later without breaking anyone.
- **Individual copies are not tracked.** In v1 a collection is a count per printing.

[1.0.0]: https://github.com/danielcoop/Fortuitous/releases/tag/v1.0.0
[1.0.0-rc.4]: https://github.com/danielcoop/Fortuitous/releases/tag/v1.0.0-rc.4
[1.0.0-rc.3]: https://github.com/danielcoop/Fortuitous/releases/tag/v1.0.0-rc.3
[1.0.0-rc.2]: https://github.com/danielcoop/Fortuitous/releases/tag/v1.0.0-rc.2
[1.0.0-rc.1]: https://github.com/danielcoop/Fortuitous/releases/tag/v1.0.0-rc.1
