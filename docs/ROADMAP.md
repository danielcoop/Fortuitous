# Fortuitous — Roadmap

What is done, what is not, and what is next. One list, ordered by milestone number.

Reasoning and retrospectives live in [MILESTONE-NOTES.md](MILESTONE-NOTES.md); binding decisions
live in [ARCHITECTURE.md](ARCHITECTURE.md) §13. This file is deliberately short.

**Status today:** the engine is complete and the public API is frozen. The version is
`1.0.0-rc.4`; `rc.1` was published on 2026-12-30. What stands between here and `1.0.0` is M10 and the
Unity check in M9.1, and neither is code.

| | Milestone | Status |
|---|---|---|
| M0 | Scaffold and blockers | ✅ Done |
| M1 | Walking skeleton | ✅ Done |
| M2 | The pack engine for real | ✅ Done |
| M3 | Determinism hardening | ✅ Done |
| M4 | `Fortuitous.Json` | ✅ Done |
| M5 | Validate against reality | ✅ Done |
| M5.1 | Draw without replacement | ✅ Done |
| M6 | API review and freeze | ✅ Done |
| M7 | Pay off the redundant rebuild | ✅ Done |
| M8 | Release preparation | ✅ Done |
| M9 | Close the windows that are closing | ✅ Done |
| M9.1 | Strongly typed authoring | 🚧 Built; the generator has not been run in Unity |
| M10 | Tag `1.0.0` | ⬜ To do |
| M11 | Multi-tier upgrade slots | ✅ Done — landed early |
| M12 | Individually identifiable instances | ✅ Done — landed early |
| M13 | Content manifest tooling | ⏸ Waiting |
| M14 | `Fortuitous.Storage` | ✅ Done — landed early |
| M15 | Verifiable openings | ⏸ Blocked on M13 |
| M16 | Cheaper pool reshaping | ⏸ Waiting on a measurement |
| M17 | `Fortuitous.Minting` | ✅ Done — landed early |
| M18 | `Fortuitous.Trading` | ⏸ Waiting on somebody asking |
| M19 | `Fortuitous.Play` | ⏸ Waiting |
| M20 | `Fortuitous.Economy` | ✅ Done — landed early |

**Legend.** ✅ Done · 🚧 In progress · ⬜ To do · ⏸ Waiting — not scheduled, and each says what it
is waiting for. A milestone waiting on *a person asking* is waiting on something that arrives by
itself; one waiting on evidence somebody must go and find is not really waiting, it is forgotten,
which is why none of them are written that way.

---

## M0 — Scaffold and blockers ✅

**Goal.** Clear every question that blocks building the core model at all.

- [x] Retarget core to `netstandard2.1` — `net10.0` excludes Unity and Godot
- [x] `IsExternalInit` polyfill so `init` and `record` compile
- [x] Specify the PRNG — xoshiro256\*\* seeded via SplitMix64, published as `xoshiro256**/1`
- [x] Verify `System.Text.Json` source generation on `netstandard2.1` — works, but needs `LangVersion` 9+
- [x] Write the determinism discipline into [CONTRIBUTING.md](../CONTRIBUTING.md)

**Done when:** core builds on `netstandard2.1` and no open question blocks the model. ✅

## M1 — Walking skeleton ✅

**Goal.** Define a set, open a pack, assert the result — the thinnest end-to-end path.

- [x] Id value types: `CardId`, `SetId`, `Rarity`, `VariantDescriptor`, `AbstractCardId`
- [x] `CardDefinition`, `SetDefinition`, `Catalogue` with stable ordering
- [x] Alias resolution, with load-time id-reuse detection
- [x] Rarity ladder, with unranked side tiers
- [x] `IRandomSource`, `RandomSource`, `Xoshiro256StarStar`
- [x] Slots, pools, integer weights
- [x] `PackOpener.Open` with per-slot provenance
- [x] Code-first builders
- [x] `Fortuitous.Scenarios` — scripted randomness and provenance assertions

**Done when:** a test opens a pack from a fixed seed and asserts its exact contents. ✅ *47 tests.*

## M2 — The pack engine for real ✅

**Goal.** Everything a real product's pack needs, rather than the minimum that demonstrates one.

- [x] Upgrade / replacement mechanic *(pulled forward into M1)*
- [x] `1 in N` odds authoring, converting to integer weights losslessly and reading back out
- [x] `OpeningContext` — pity counters, bad-luck protection, duplicate-protection policies
- [x] Bulk-shaped `ICardCollection`, asked once per pool per opening
- [x] Rarity comparison filters, and explicit tier naming
- [x] Set-scoped pool filters

**Done when:** a set-scoped booster with a chase slot, pity and duplicate protection behaves as
authored. ✅ *108 tests.*

## M3 — Determinism hardening ✅

**Goal.** Make the determinism promise checkable, while changing internals is still cheap.

- [x] Golden-file regression tests, under a **non-empty** context
- [x] Cross-platform CI matrix — linux-x64, linux-arm64, windows-x64, macos-arm64
- [x] Replay record: algorithm id, ownership snapshot, pity counters *as read*
- [x] `PackDefinition.PityCounterKeys`, so consumers can validate against storage
- [x] `SelectionPathAuditTests` — the audit as a test, not an afternoon

**Done when:** pack outcomes are pinned against golden files on two architectures. ✅ *135 tests.*

## M4 — `Fortuitous.Json` ✅

**Goal.** Author content in a versioned document, without core taking a serialization dependency.

- [x] Versioned schema; unknown properties rejected rather than ignored
- [x] Source-generated serialization, with no reflection path
- [x] Domain errors raised by the same code that raises them for code-first content
- [x] Writer that normalises to explicit entries, idempotently
- [x] Variant generation at load time

**Done when:** JSON-authored content reproduces `booster-fresh.golden.txt` **byte for byte**.
✅ *176 tests.*

## M5 — Validate against reality ✅

**Goal.** Model a real product end to end and find where the model breaks.

- [x] Import a real set — *Bloomburrow*, 261 playable printings plus 20 seasonal basics
- [x] Reconstruct its actual pack structure — the Play Booster
- [x] Compare simulated pull rates against published odds — 200,000 packs
- [x] Record every place the model resisted — [M5-FINDINGS.md](M5-FINDINGS.md)
- [x] Settle three questions against triggers written *before* the evidence arrived:
  - [x] Within-pack duplicates — **trigger fired, adopt** → M5.1
  - [x] Per-slot duplicate protection — **not evaluable**, trigger was defective; later settled by argument
  - [x] Individually identifiable instances — **no evidence either way**, deferral stands → M12

**Done when:** one real product is modelled end to end and every published figure reproduces within
tolerance, or the gap is explained. ✅

## M5.1 — Draw without replacement ✅

**Goal.** Build the escape hatch M5's evidence triggered.

- [x] Opt-in pool property — `CardPool.DrawsWithoutReplacement`
- [x] Composition with duplicate protection decided: removal, then protection, then one roll
- [x] Exhaustion refused when the pack is built, not degraded at runtime
- [x] Golden file under a non-empty context

**Done when:** the duplicate-common rate falls to 0.000% with every published figure still
reproduced, and no existing seed changes. ✅ *221 tests.*

## M6 — API review and freeze ✅

**Goal.** Everything shipped is permanent, so review it while `internal` is still free.

- [x] Public API review — `Next()` off the interface, engine outputs given internal constructors,
      `CardFilter` gained variant and tag axes, the JSON schema DTOs made internal
- [x] Public surface pinned to a checked-in listing per assembly
- [x] `netstandard2.1` consumer smoke test at `LangVersion 8.0`
- [x] Determinism contract documented — [DETERMINISM.md](DETERMINISM.md)
- [x] Getting-started guide, samples, XML docs validated by the compiler
- [x] Benchmarks establishing a baseline — [BENCHMARKS.md](BENCHMARKS.md)

**Done when:** the surface is reviewed, frozen and pinned, and the `netstandard2.1` promise is
checked on every build rather than assumed. ✅ *208 tests.*

> Found here: `Fortuitous.Json` had been serializing **by reflection** since M4. Every test passed;
> it would have failed on the first device build. See [MILESTONE-NOTES.md](MILESTONE-NOTES.md).

## M7 — Pay off the redundant rebuild ✅

**Goal.** Fix the redundancy M6 measured, and prove it changed no behaviour.

- [x] Cache the reshaped pool per pool, per opening
- [x] Exclude without-replacement pools from the cache — theirs legitimately differs per draw
- [x] Golden files byte-identical
- [x] Benchmarks re-run into a fresh dated section

**Done when:** a protected opening costs measurably less with every golden file unchanged.
✅ *14.5 µs / 28.7 KB against 34.5 µs / 56.5 KB — 58% of time and 49% of allocation recovered.
228 tests.*

## M8 — Release preparation ✅

**Goal.** Make the library something a person can depend on by name.

- [x] Settle the last open question — `AbstractCardId` stability, resolved as an explicit
      non-guarantee plus a `CaseOnlyAbstractCardCollision` diagnostic
- [x] Package metadata, README inside each package
- [x] Source Link, deterministic builds, symbol packages
- [x] XML documentation files confirmed present in each `.nupkg`
- [x] [VERSIONING.md](VERSIONING.md) — including the change SemVer has no vocabulary for
- [x] [CHANGELOG.md](../CHANGELOG.md) and [RELEASING.md](RELEASING.md)
- [x] **Publish.** `1.0.0-rc.1`, 2026-12-30, by `.github/workflows/publish.yml`

**Done when:** `dotnet add package Fortuitous` works.

> **Publishing cannot be undone,** so every release waits for the owner's approval
> ([RELEASING.md](RELEASING.md)).

## M9 — Close the windows that are closing ✅

**Goal.** `1.0.0-rc.1` carries no compatibility promise, so this is the last point at which a
breaking change costs nothing. Exactly one item below is breaking.

Ordered by how much is lost by skipping it.

- [x] **Namespaces: flat, or one per domain area.** *Breaking — expired at the 1.0 tag.* Decided
      2026-12-14: one namespace per component, matching the folders (ARCHITECTURE §8.1)
- [x] **Document the generator's thread-safety contract.** Documented, and `SeedSource` added as
      the thread-safe thing to share instead (ARCHITECTURE §5.2)
- [x] **A content identifier on `OpeningReplayRecord`.** `OpeningContext.WithContentId` carries a
      caller-supplied id onto `OpeningReplayRecord.ContentId` (ARCHITECTURE §5.4)
- [x] **`Rarity`-typed overloads on the authoring surface.** `WithRarityLadder`, `AddCard`,
      `CardFilter.Rarity`/`RarityAtLeast`/`RarityBetween`; a default tier is refused
- [x] **Error-path tests for `PoolReader`.** `PoolReaderTests` covers every error branch, each
      asserting its document path; 66% to 100% line and branch
- [x] **A structure audit test.** `StructureAuditTests` enforces namespace = folder and the
      dependency direction between components, with an allowlist for exceptions
- [x] **A glossary, and name `Catalogue` as the aggregate root.** [GLOSSARY.md](GLOSSARY.md);
      ARCHITECTURE §2.0 lists its invariants
- [x] **Frame `RecordingCardCollection.AddOpening` explicitly.** Documented as a test-fixture
      convenience, not the write side (STRUCTURE-REVIEW D3, option A)

**Done when:** the namespace question is answered either way, and nothing that would be harder after
a 1.0 tag remains undone.

## M9.1 — Strongly typed authoring 🚧

**Goal.** No raw string where a typed value belongs, decided while removing one is still free.

- [x] String overloads removed from core and `Fortuitous.Scenarios`; `Tag` and `PityCounterKey` added
- [x] A pool whose filter names something the catalogue does not hold refuses to build
- [x] `Catalogue.GetCard` / `GetSet` / `TryGetSet`
- [x] `Fortuitous.Generators` — typed constants from a content document ([CONSTANTS.md](CONSTANTS.md))
- [x] README, guide and examples author with declared constants
- [ ] Load the generator in a Unity editor

**Done when:** a misspelt or deleted name is a compile error for JSON content and a load-time error
for everything else, and no golden file has moved. *Reasoning in ARCHITECTURE §3.1 and §7.1.*

## M10 — Tag `1.0.0` ⬜

**Goal.** Nothing here is a feature. Every item is a form of *has this actually run somewhere that
is not this machine?* — which is the entire content of the `-rc` suffix.

- [ ] **CI green on the release commit.** The ARM64 legs have never seen M5.1 or M7, and the
      coverage job has never run
- [x] **A Unity IL2CPP device build.** Passed 2026-12-14: Unity 6000.7.0f1, IL2CPP, stripping
      High, Windows x64; every opening matches the golden file. No phone run yet
      ([platforms/unity-smoke](../platforms/unity-smoke/README.md))
- [ ] **One real consumer shipping something.** Not tickable alone — but most of the ⏸ entries below
      wait on *a consumer asking*, and that cannot happen with no consumers
- [ ] **Tag `1.0.0`** and clear `VersionSuffix`

**Done when:** the Unity device build has happened, CI is green on the tagged commit, and the `-rc`
suffix has nothing left to mean. Godot is not a 1.0 gate: supported by target, not verified
(ARCHITECTURE §9).

> **2026-08-31 — one cause of the CI failures found and fixed.** `ContinuousIntegrationBuild`
> applied to the test project too, normalising `[CallerFilePath]` to a synthetic `/_/` root, so all
> 21 tests that read the working tree failed on CI and passed everywhere else. Nothing was wrong
> with the library. Fixed by locating the repository from the test binary and scoping the property
> to `src/`.

## M11 — Multi-tier upgrade slots ✅

**Goal.** A slot could carry exactly one two-way branch, so the ordinary shape of a modern product —
`rare → mythic → secret`, a guarantee on each tier — could not be expressed.

- [x] `SlotUpgrade` chains, each tier's odds relative to the tier below
- [x] A `PityRule` per tier, counting attempts at that tier
- [x] `OpenedCard.UpgradeTier` reporting how far up the chain a card came from
- [x] Content schema version 2 — nested tiers, with version 1 still read
- [x] Golden file pinning a three-deep chain across twenty packs

**Done when:** it is expressible, additive, and no existing seed changes. ✅ *Four public members
added, none removed; all six pre-existing golden files byte-identical. 273 tests.*

> **Landed ahead of M9 and M10.** This list is ordered by priority, not gated on the tag, and an
> additive change is cheapest while the release is still a candidate. Nothing in it changes
> `AlgorithmId`.

## M12 — Individually identifiable instances ✅

**Goal.** A printing can declare that there are only 500 of it and that its copies are told apart.

- [x] `CardDefinition` declares its print run — fungible, tracked-unlimited, or tracked and limited
- [x] Duplicate protection stops suppressing printings whose copies are genuinely distinct
- [x] Content schema version 3, so documents can express both
- [x] Golden file pinning the protection rule; the seven existing ones did not move

**Done when:** a serialized `/500` insert is expressible in code and in JSON, and no existing seed
produces a different opening.

**Full plan, with the decisions and their reasoning: [M12-PLAN.md](M12-PLAN.md).**

> **It assigns nobody a serial number.** That is M17, and it stays outside core because allocation
> from finite global state under concurrency is not something a pure function can do. M12 is the
> half that makes M17 possible.

## M13 — Content manifest tooling ⏸

**Goal.** Baseline format, verify command, CI recipe — so "same content" is checkable rather than
asserted.

**Waiting on:** M9's content identifier, which does the acute half of the job. The manifest does the
other half: diffing two content versions to catch undeclared drift, chiefly a generator silently
minting fresh ids without recording aliases.

## M14 — `Fortuitous.Storage` ✅

**Goal.** The write side. `ICardCollection` is deliberately read-only, so applying an
`OpeningResult` to a player's counts is the consumer's — and that fold has now been hand-rolled
three times inside this repository.

- [x] Load a player as an immutable snapshot; apply openings; save counts and pity counters
- [x] Saved in the consumer's own `DbContext`, in one transaction with their changes
- [x] Two overlapping saves cannot both succeed
- [x] Copies under a retired card id still count

Taken ahead of M12 by the owner's decision on 2026-12-30, accepting that numbered copies may need a
migration. *Reasoning in ARCHITECTURE §8; how to use it in [STORAGE.md](STORAGE.md).*

## M15 — Verifiable openings ⏸

**Goal.** Commit-reveal: publish `hash(seed)` before an opening, reveal after, and let anyone replay
and check. §5.4 names server-side verification as a stated use case.

**Blocked on:** M13's canonical content hash, and a canonical replay serialization that §5.4
deliberately declined to define — which is precisely what leaves room for a package to hold it.

**Not blocked on M12.** It verifies an opening, not an owner.

## M16 — Cheaper pool reshaping ⏸

**Goal.** A protected opening still costs 21× an unprotected one, because reshaping an 81-entry pool
is genuinely expensive.

**Waiting on:** a measurement. M7 removed the *redundant* reshaping; it is now done the fewest times
a correct implementation can. Making the reshape itself cheaper is a different question, and
ARCHITECTURE §10's posture is that optimisation follows measurement.

## M17 — `Fortuitous.Minting` ✅

**Goal.** Assign the `#47 of 500` — allocation, exhaustion, concurrency and idempotency.

- [x] Numbers issued in order or shuffled, never twice, and never past the run
- [x] A pack holding a sold-out card is refused whole
- [x] An opening sent twice is granted once
- [x] A renamed card carries on; a changed run size is refused
- [x] The rules need no database; the shared, safe version is `CopyStore` in `Fortuitous.Storage`

**Unblocked by** M12, which declares that a print run exists at all.

**A package, not a feature.** Minting is allocation from finite, persisted, concurrently accessed
state, so it cannot happen *during* an opening without ending the pure-function property and
breaking replay. It runs as a second step against the result. Core is not involved and takes no
reference to it — the shape §8 already describes, where a package is where the opinion core refuses
is allowed to live. *How to use it: [MINTING.md](MINTING.md). Why it is this way:
[M17-PLAN.md](M17-PLAN.md).*

## M18 — `Fortuitous.Trading` ⏸

**Goal.** Transfer, marketplace, tradeable and locked states.

**Waiting on:** somebody asking. M17 gave copies the identity that trading needs. Requires core to own mutation and transactions, which is why it is a package
rather than a feature.

## M19 — `Fortuitous.Play` ⏸

**Goal.** Gameplay. The largest possible expansion.

**Waiting on:** nothing scheduled. Viable only while `Card` stays data-shaped — which is a property
to keep protecting, not a milestone to plan.

## M20 — `Fortuitous.Economy` ✅

**Goal.** Pack prices in the game's own currencies, and free packs on a timer.

- [x] Prices in several currencies; free packs on a timer or at a daily reset
- [x] Never charged without naming a currency, and never twice for one opening
- [x] Saved with the player, so simultaneous requests cannot spend the same coins
- [x] Bundle prices, price lists in JSON, ending a wait early, and an optional history

Asked for by the owner on 2026-12-30. *How to use it: [ECONOMY.md](ECONOMY.md). Why it is this way:
[M20-PLAN.md](M20-PLAN.md).*

---

## Not scheduled

Two things are recorded so they are considered rather than assumed. Neither is decided and neither
blocks anything.

- **Per-slot duplicate-protection opt-out.** Decided against for v1 on the argument that protection
  describes the player rather than the pack. Additive if it ever arrives — an optional argument on a
  slot. Waiting on a consumer whose product protects some slots and not others.
- **An agent harness for developing this repository.** Not something the library would ship. The
  shape worth keeping is deterministic-first: anything expressible as a check should be a check, and
  a role should only exist where the work is judgement rather than procedure. Triggers and full
  analysis in [MILESTONE-NOTES.md](MILESTONE-NOTES.md).

## Closed without being built

- **A low-allocation opening path.** Carried as "only if the benchmarks justify it". They did not:
  an unprotected eleven-slot opening costs 702 ns and 1.6 KB, so the tension between simulation
  throughput and per-slot provenance does not exist. Struck rather than left standing as a maybe.
