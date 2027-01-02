# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Source of truth

`docs/ARCHITECTURE.md` records the design as it is now, and why. `docs/ROADMAP.md` is the plan — one numbered list of milestones with a status each, and nothing else. **Read both before changing anything structural**, and treat them as authoritative over inference from the code. If an implementation exposes a contradiction in them, raise it rather than quietly working around it.

**Keep the roadmap short.** New rationale belongs in the ARCHITECTURE section it concerns, with a row in §13, not in the plan: retrospectives are left to git.

Several things are **excluded with rationale** rather than merely missing — cross-slot pack constraints, reveal ordering, serial numbering, gameplay, marketplaces, consumer data on `CardDefinition`, and **which individual copies a player owns**: a collection is a count per printing. Re-adding one is a design decision, not an implementation detail. A printing can declare its `PrintRun` (M12, 2026-12-30), but serial-number assignment stays out of core entirely (`Fortuitous.Minting`, M17).

**Where things stand:** the version is `1.0.1`, and the public API is frozen: removing or changing anything public needs `2.0.0`. The Unity IL2CPP player build and the generator passed in Unity on 2026-12-31 (Windows x64, `docs/PLATFORMS.md`). **Publishing** is the owner's to run — never tag, pack or push a package. **Pushing a `v*` tag publishes**: it starts `.github/workflows/publish.yml` (`docs/RELEASING.md`). M9 is done (2026-12-14): namespaces are one per component, and its additive items — `SeedSource`, the replay record's content id, the structure audit, the glossary — have landed. M9.1 (2026-12-25) made the authoring surface typed only and added `Fortuitous.Generators`.

**No document keeps superseded reasoning**, by the owner's decision (2026-12-31): when something changes, replace the old text (and its row in §13), and leave the history to git. `CHANGELOG.md` is the one exception. Questions parked in §12 carry **written triggers**; don't settle one on intuition, check its trigger. The only one still open is manifest fingerprint scope (deferred to M13); it does not block 1.0. A trigger should be something that arrives by itself, such as a consumer asking.

## Commands

```
dotnet build
dotnet test
dotnet test --filter "FullyQualifiedName~DeterminismTests"

# Both rewrite a checked-in expectation from current behaviour, and both then fail on
# purpose — review the diff, commit, re-run without the variable.
FORTUITOUS_REGENERATE_GOLDEN=1 dotnet test
FORTUITOUS_REGENERATE_PUBLIC_API=1 dotnet test

# Coverage over Fortuitous, Fortuitous.Economy, Fortuitous.Json, Fortuitous.Minting, Fortuitous.Storage and Fortuitous.Trading only, generated code excluded. Gated in CI
# at 84% line / 73% branch per assembly — a ratchet, not a target. See docs/COVERAGE.md.
dotnet test --collect:"XPlat Code Coverage" --settings coverage.runsettings --results-directory TestResults
pwsh ./scripts/Check-Coverage.ps1

# Storage tests use SQLite unless pointed at a server; CI runs them on PostgreSQL and MySQL.
FORTUITOUS_TEST_DATABASE=postgres FORTUITOUS_TEST_CONNECTION="Host=...;Username=...;Password=..." \
  dotnet test --filter "FullyQualifiedName~Fortuitous.Tests.Storage."

# Performance baseline. Never run in CI: the machine is part of the measurement.
# Without the filter the switcher stops and asks which benchmarks to run.
dotnet run -c Release --project tests/Fortuitous.Benchmarks -- --filter "*"
```

The website is `website/` (DocFX), built from `docs/` and the XML comments. A release publishes it, through
`.github/workflows/docs.yml`; a merge only builds it. A new page in `docs/` needs a line in `website/guides/toc.yml` to appear in the menu.
A link from `docs/` to a file outside it, other than `CHANGELOG.md` and `CONTRIBUTING.md`, must be a full GitHub URL.
To build it: `dotnet tool restore`, then `dotnet docfx docfx.json --serve`, both in `website/`.

CI (`.github/workflows/ci.yml`) builds and tests in **Release**. `ContinuousIntegrationBuild` (repository-relative source paths) switches on only when `GITHUB_ACTIONS=true`, and only for `src/` projects, so path-dependent behaviour cannot be reproduced locally without setting that variable.

No separate lint step: `Directory.Build.props` sets `TreatWarningsAsErrors`, `EnforceCodeStyleInBuild` and `GenerateDocumentationFile` — so `dotnet build` enforces `.editorconfig` style rules, validates every `<see cref>`, and fails on an undocumented public member (CS1591).

## Determinism rules

Fortuitous promises *same seed + same content + same algorithm version + same context → same result* across processes, platforms, and machines. **The context counts**: duplicate protection reshapes a pool before the selection roll, so the same seed under a different collection is legitimately a different opening (ARCHITECTURE §5.1). The rules protecting that promise are in `CONTRIBUTING.md` and are **not** style preferences — violating them breaks the contract silently and passes every local test:

- Integer arithmetic only in the selection path (no `float`/`double`/`Math.*`).
- No unordered iteration (`Dictionary`/`HashSet`) feeding pools or content order — dictionaries are for lookup only; ordered arrays are what selection walks.
- Ordinal string comparison only.
- Draw order is contractual: per slot, one upgrade roll per tier of the slot's upgrade chain that is *reached*, then the selection roll. A slot with a single upgrade rolls exactly once, as it always has.
- `Xoshiro256StarStar` output and `RandomSource.NextBounded`'s rejection behaviour are public API; changing either requires bumping `AlgorithmId`.
- Generators are per opening and deliberately unsynchronised. Never make one thread-safe or recommend sharing one: the shared thing is `SeedSource` (ARCHITECTURE §5.2).

`DeterminismTests.Generator_is_pinned_to_the_reference_sequence` guards the PRNG against an independently computed reference sequence. `GoldenFileTests` pins whole pack outcomes — everything between a draw and a card — against checked-in files under a **non-empty context**; a failure there is a determinism break, not a test to regenerate. `StructureAuditTests` does the same for the component layout: namespace = folder, and dependencies run `Cards ← Packs ← Opening → Collections`, `Opening → Randomness` only (a doc link to a higher component is written fully qualified, so it needs no `using`). `SelectionPathAuditTests` reads the core source on every build and enforces the rules above directly: no floating point, ordinal comparison only, and every `foreach` in core justified in an allowlist.

Every result carries an `OpeningReplayRecord` (§5.4): the algorithm id, the ownership it read, the pity counters as read, and the caller-supplied content id (`OpeningContext.WithContentId`) — recorded, never read by selection. `PackDefinition.PityCounterKeys` lets a consumer validate counter keys against their storage.

## The public API is frozen

`tests/Fortuitous.Tests/PublicApi/*.approved.txt` pins the surface of each shipped assembly, diffed on every run like the golden files; the attribute and classes `Fortuitous.Generators` writes into a consumer's project are pinned by `ContentConstantsGeneratorTests` instead. A failure there is a design decision, not a broken test: something removed breaks every consumer, something added can never be withdrawn. **Default to `internal`** — engine outputs (`OpeningResult`, `OpenedCard`, `CardPool`, `PoolEntry`) and the JSON schema DTOs all have internal construction for this reason.

The `netstandard2.1` promise is checked rather than assumed: `tests/Fortuitous.Consumer.NetStandard21` compiles against the whole public API at `LangVersion 8.0` on every test run, and `PlatformConsumptionTests` asserts target frameworks, the dependency closure, and that serialization resolves through the source-generated context. **Never build a `JsonSerializerOptions` in `Fortuitous.Json`**; settings go on `[JsonSourceGenerationOptions]` and calls name a generated `JsonTypeInfo`. See `docs/PLATFORMS.md`.

## Architecture

- `src/Fortuitous` (`netstandard2.1`) — domain model, builders, pack engine, PRNG. **One namespace per folder** (`Fortuitous.Cards`, `.Packs`, `.Opening`, `.Collections`, `.Randomness`; ARCHITECTURE §8.1) — a new type goes in the folder of the component it belongs to, and takes that folder's namespace. Files state their cross-component dependencies with explicit `using`s; there are no global usings for core namespaces.
- `src/Fortuitous.Scenarios` (`netstandard2.1`) — scripted randomness and provenance assertions.
- `src/Fortuitous.Json` (`netstandard2.1`) — versioned content schema, source-generated converters, loader/writer. `ContentManifest` (`docs/MANIFEST.md`) is an optional checked-in list of released card ids, compared with new content in a consumer's test; it is not a content hash, and nothing else reads it.
- `src/Fortuitous.Storage` (`net10.0`, EF Core) — saves players, their purses, and numbered copies, in the consumer's own `DbContext` (`docs/STORAGE.md`). The rows are `internal` so the tables are not public API. It must stay a snapshot in, a versioned save out: never hand the engine a live query, never drop the version check, and never leave its rows tracked.
- `src/Fortuitous.Minting` (`netstandard2.1`) — numbers the copies of a card with a `PrintRun` (`docs/MINTING.md`), as a second step after an opening and never inside one. `CopyLedger` is immutable and knows no database. `CopyStore`, in Storage, applies the same rules to a shared one: keep the two in step. There, a number is checked and taken in **one `UPDATE`**; never split it into a read and a write. `NumberShuffle` turns that count into a shuffled number, and **its output can never change**: runs already started would repeat numbers. `NumberShuffleTests` pins it, and a failure there is not a test to update.
- `src/Fortuitous.Trading` (`netstandard2.1`) — describes a trade between two players and checks it (`docs/TRADING.md`); it moves nothing. `TradeStore`, in Storage, carries one out: both players in **one `SaveChanges`, each under their version**, read before their cards. Anything new that takes a card or a copy away from a player must move that player's version on, or a trade can move a card twice. Offers, locks and currency are deliberately absent.
- `src/Fortuitous.Economy` (`netstandard2.1`) — pack prices and free packs (`docs/ECONOMY.md`). `Purse` is immutable, **time is always passed in and the clock never read**, and currency is taken only when the call names it. `ShortenWait` and `SkipWait` charge nothing: the price is the game's. No real money, ever. Its JSON is a separate document (`JsonPrices`, in `Fortuitous.Json`), not part of the content schema. Storage saves it under the player's own version.
- `src/Fortuitous.Generators` (`netstandard2.0`, assembly `FortuitousGenerators`) — a source generator turning a content document into typed constants (`docs/CONSTANTS.md`). It references none of the other packages and parses JSON itself, so the rule for a generated variant's id exists in both `ContentNames` and `ContentReader`; `GeneratedConstantsTests` holds them together. How it names things is a compatibility contract.
- `tests/Fortuitous.Tests` (`net10.0`) — xUnit. Folders mirror `src/` (`Cards/`, `Packs/`, `Opening/`, `Randomness/`, `Json/`); `Golden/`, `PublicApi/` and `Guards/` hold the contract guards instead, which pin a contract rather than a behaviour and read files out of the working tree. Namespaces follow the folders; `TestContent` and `RepositoryPath` sit at the root so every folder sees them without a `using`. **Locate checked-in files with `RepositoryPath`, never `[CallerFilePath]`** — a deterministic build rewrites the latter to a `/_/` root and the file is not found, which fails on CI only.
- `tests/Fortuitous.Consumer.NetStandard21` (`netstandard2.1`, C# 8) — compiles against the public API; asserts nothing, exists to fail to build.
- **No automated check runs in a game engine.** Example 12 is the Unity check, by the owner's decision (2026-12-31); it does not load JSON. Godot is supported by target but untested (ARCHITECTURE §9).
- `tests/Fortuitous.Benchmarks` (`net10.0`) — BenchmarkDotNet; baseline in `docs/BENCHMARKS.md`.
- `examples/NN-name` (`net10.0`) — sixteen numbered example programs, `01-hello-pack` through `16-trading-cards`. Between them they exercise every public type in the shipped runtime assemblies; `examples/README.md` maps features to examples. 01–08 print and exit, 09 is interactive, 10 runs a simulation, 11 is a Blazor Server web app (three.js vendored in its `wwwroot`), and 12 is a Unity project — not in the solution; the editor builds the library into it on open (`Assets/Example/Editor/PluginSync`), and `Build.ps1` makes a player without the editor. Adding a public member means adding it to whichever example owns that feature.

`netstandard2.1` is deliberate: Unity (the verified target) and Godot cannot consume `net10.0` (ARCHITECTURE §9). It also forgoes `Guid.CreateVersion7()`, `Random.Shared`, and generic math. **`LangVersion` must stay at 9+** — `netstandard2.1` defaults to C# 8, under which the `System.Text.Json` source generator fails with `SYSLIB1221` and `Fortuitous.Json` silently loses its only AOT-safe serialization path.

Key shapes:

- **The authoring surface is typed only** (ARCHITECTURE §3.1). No public member of core or Scenarios takes a raw string where a value type belongs, and there are no conversions from string; `NoRawStringAuditTests` lists the exceptions. Never add a string overload for convenience. Tests have their own shorthand in `tests/Fortuitous.Tests/StringAuthoring.cs`.
- **A pool refuses a filter that names something the catalogue does not hold** (§7.1), even when its other alternatives match. `CardFilter.SelectFrom` does not: it is a query.
- **A card is a *printing*** — 1:1 with a set. Variants (foil, alt-art) are *separate* `CardDefinition`s linked by an optional `AbstractCardId`, not an orthogonal axis.
- **Rarity is a label, not a probability.** Pull odds live in pack slots. Ordering comes from the catalogue's `RarityLadder`; tiers off the ladder are unranked and never satisfy a comparison filter. `CardFilter` selects pool membership — every method adds an *alternative* within its axis (set, rarity, variant, tag), and the four axes are ANDed. **A generated foil inherits its base card's rarity**, so a rarity-only filter reaches the foils too; `WithoutVariant()` is what a base-printing pool needs.
- **Pools store integer weights; `Odds` is authoring sugar.** `CardPoolBuilder` converts `1 in N` shares exactly via a common denominator, and `CardPool.TryGetOdds` round-trips them back. A pool is authored in weights *or* odds, never both.
- **Opening is a pure function** — `PackOpener.Open(pack, context, rng)`. State arrives as an explicit `OpeningContext` input (collection, pity counters, duplicate-protection policy) and updated counters leave on `OpeningResult.UpdatedPityCounters`. The context feeds selection, so the same seed under a different collection is a different opening.
- **Upgrades chain.** `SlotUpgrade.Upgrade` nests, so one slot reads `rare -> mythic -> secret` with each tier's odds relative to the tier below and its own `PityRule`. A tier is reached only when the tier below fires, which is what makes "1 in 25" mean one in twenty-five mythics; a chain therefore consumes a variable number of upgrade rolls, and a tier that is never reached never advances its counter. Two tiers of one chain may not share a counter key (build-time error); separate slots still may. `OpenedCard.UpgradeTier` reports how far up the chain a card came from.
- **Pity, duplicate protection and without-replacement pools consume no random draws.** Pity overrides an already-consumed upgrade roll; duplicate protection and `CardPool.DrawsWithoutReplacement` both reshape the pool before the single selection roll, never rejecting and redrawing. Reshaping order within a slot is fixed: remove what the pack already drew, then apply protection, then roll. Protection's reshaped pool is built **once per pool per opening** and reused by every slot sharing that pool (M7); without-replacement pools are deliberately excluded from that cache, because theirs is the one reshape that legitimately differs per draw.
- **`ICardCollection` is bulk-shaped** — `GetOwned` is asked once per pool per opening, outside the selection loop (ARCHITECTURE §6).
- **`Catalogue` construction is load-time validation.** Errors throw `CatalogueValidationException`; suspicions surface on `Diagnostics`. Alias collisions are id-reuse detection — the one failure mode that otherwise corrupts persisted collections silently.
- **Core carries no consumer data.** Art, stats, and game-specific fields belong in consumer side tables keyed by `CardId`.
- **JSON owns the schema; core owns the rules.** `JsonContentException` means the *document* is wrong (unknown version, missing field, dangling pool reference) and always names the failing path. `CatalogueValidationException` means the *content* is wrong, and is raised by the same code that raises it for code-first content — the loader never re-implements a domain rule. Unknown properties are rejected, not ignored. Writing **normalises** pools to explicit entries: round-tripping preserves behaviour, not authoring shape. The schema is at **version 3** (2 added nested upgrade tiers, 3 a card's `printRun`); older versions are still read, and a document may not use a field newer than the version it declares.
- **Variants are generated at authoring time**, expanding into separate printings right after their base card. They inherit name, rarity, tags and abstract card — and never `previousIds`, which would make several printings claim one retired id, nor `printRun`, because a foil `/50` beside a base `/500` is the ordinary case.
- **A limited printing is never a duplicate, but only while its pool holds something new** (§4.2). Drop that condition and a finished collection pulls the limited card from every pack.

## Testing

Use `Fortuitous.Scenarios` rather than seed-hunting. `ScriptedRandomSource` scripts bounded draws directly; `RandomSources.AlwaysLowest`/`AlwaysHighest` force a mechanic to fire or not. Both exhaustion and out-of-range scripted values throw, so a drifting script fails loudly. `RecordingCardCollection` counts the engine's bulk collection reads, which is the only way to see an N+1 regression.

Coverage is measured over core, `Fortuitous.Economy`, `Fortuitous.Json`, `Fortuitous.Minting`, `Fortuitous.Storage` and `Fortuitous.Trading` and gated in CI, but **it is a smoke alarm, not a certificate** — a silent fallback to reflection can sit in fully covered code and pass every test. The properties this library actually promises are guarded by the golden files, `SelectionPathAuditTests`, the approved API listings and `PlatformConsumptionTests`, none of which coverage has an opinion about. See `docs/COVERAGE.md`.
