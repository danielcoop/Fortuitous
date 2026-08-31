# Changelog

All notable changes to Fortuitous are recorded here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the versioning rules — including the
one SemVer has no vocabulary for — are in [docs/VERSIONING.md](docs/VERSIONING.md).

> **Read this line first on every release.** If a release changes
> `Xoshiro256StarStar.AlgorithmId`, it is stated at the top of that release's entry and the version
> is a major, whatever else changed. An algorithm change breaks no compilation and invalidates every
> persisted seed, so it cannot be left for a reader to find further down.

---

## [1.0.0-rc.1] — unreleased

**The generator is `xoshiro256**/1`. This is its first published version, so no persisted seed
predates it.**

First public release, as a release candidate. The public surface is frozen and pinned; the engine is
complete. See [Why a release candidate](#why-a-release-candidate) below.

### Content authoring

- `CardId`, `SetId`, `Rarity`, `VariantDescriptor`, `AbstractCardId` — validated value types with
  ordinal comparison throughout.
- `CardDefinition` as a **printing**: 1:1 with a set. Variants (foil, alt-art) are separate
  printings linked by an optional `AbstractCardId`, not an orthogonal axis.
- `Catalogue` with load-time validation: duplicate ids, cross-set mismatches and alias collisions
  throw `CatalogueValidationException`; suspicions surface on `Diagnostics`.
- **Card id aliases** (`previousIds`) with silent lookup fallback, explicit `Resolve` reporting
  redirection, and load-time collision detection — the one failure mode that otherwise corrupts a
  persisted collection silently.
- `RarityLadder` for declared ordering, with unranked side tiers that never satisfy a comparison
  filter.

### Packs and opening

- `CardPool` with **integer** weights, and `Odds` authoring sugar: `1 in N` converts exactly through
  a common denominator and reads back out in the form it was written.
- `CardFilter` across four axes — set, rarity (exact and ladder comparison), variant, tag. Each
  method adds an alternative within its axis; the axes are ANDed.
- `PackDefinition`, `PackSlot`, and `SlotUpgrade` — "the rare slot becomes a mythic 1 in 8", as an
  exact integer ratio.
- `PityRule` bad-luck protection, counting attempts, with counters held by the consumer and returned
  on the result.
- `DuplicateProtection` — `ExcludeOwned` and `PreferNew(factor)`, reshaping the pool before the
  single selection roll rather than rejecting and redrawing.
- `CardPool.DrawsWithoutReplacement` — opt-in, so no persisted seed is invalidated by its existence.
- `PackOpener.Open(pack, context, rng)` as a pure function. State arrives on `OpeningContext` and
  leaves on `OpeningResult`.
- Per-card provenance: slot index, slot name, pool name, `UpgradeSource`, `DuplicateProtectionOutcome`.

### Determinism

- `Xoshiro256StarStar` — xoshiro256\*\* seeded via SplitMix64, pinned against an independently
  computed reference sequence, published as `AlgorithmId` `xoshiro256**/1`.
- `IRandomSource` asks only for a bounded draw, keeping the unbiased reduction inside the contract.
- `OpeningReplayRecord` carrying the algorithm id, the ownership read per pool, and the pity counters
  as read.
- `PackDefinition.PityCounterKeys`, so a consumer can validate counter keys against their storage at
  load time.
- Golden-file regression tests pinning whole pack outcomes under a non-empty context, verified on
  x64 and ARM64.

### Content loading

- `Fortuitous.Json` — a versioned schema with source-generated, AOT-safe serialization. Unknown
  properties are rejected rather than ignored, and every document error names the failing path.
- Writing normalises pools to explicit entries: round-tripping preserves behaviour, not authoring
  shape.

### Test support

- `Fortuitous.Scenarios` — `ScriptedRandomSource`, `RandomSources.AlwaysLowest`/`AlwaysHighest`,
  `RecordingCardCollection`, and `OpeningResultAssert`. State the outcome you want instead of
  hunting for a seed that produces it.

### Platform

- All three packages target `netstandard2.1` for Unity and Godot. Core takes **no** package
  dependencies.
- A `netstandard2.1` consumer project at `LangVersion 8.0` compiles against the whole public API on
  every test run, so the promise is checked rather than asserted.

### Known limitations

- **A slot carries at most one upgrade tier.** Three-deep chase slots (rare → mythic → secret) must
  be flattened into a single weighted pool, which costs per-tier provenance and means only one tier
  per slot can carry a `PityRule`.
- **The replay record carries no content identifier.** Three of the contract's four terms are
  recorded; content is the consumer's to persist. See [docs/VERSIONING.md](docs/VERSIONING.md).
- **`Xoshiro256StarStar` is stateful and not thread-safe.** Use one generator per opening; never
  share one across concurrent openings.
- **`AbstractCardId` carries no stability guarantee.** Resolved deliberately — see below.

### Why a release candidate

Two things are genuinely unverified rather than merely unlisted, and both are recorded in
[PLATFORMS.md](PLATFORMS.md): **no Unity or Godot device build has ever run**, and nothing outside
this repository has consumed the library. The M4-to-M6 serialization regression would have failed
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

[1.0.0-rc.1]: https://github.com/danielcoop/Fortuitous/releases/tag/v1.0.0-rc.1
