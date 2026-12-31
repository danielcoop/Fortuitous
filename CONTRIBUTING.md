# Contributing to Fortuitous

Read [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) first — it is the source of truth for the design and the reasons behind it. If an implementation exposes a contradiction in it, raise the contradiction rather than quietly working around it.

## Building

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download) to build, though the library itself targets `netstandard2.1`.

```
dotnet build
dotnet test
dotnet test --filter "FullyQualifiedName~Fortuitous.Tests.DeterminismTests"

# Performance baseline. Never run in CI — the machine is part of the measurement.
dotnet run -c Release --project benchmarks/Fortuitous.Benchmarks
```

`Directory.Build.props` sets `TreatWarningsAsErrors` and `EnforceCodeStyleInBuild`, and the seven shipped projects set `GenerateDocumentationFile`. So `dotnet build` is also the lint step, the `<see cref>` validator, and the check that every public member is documented — CS1591 is an error here.

## The determinism discipline

**Read this before touching anything in the selection path.**

Fortuitous makes a public promise: *same seed + same content + same algorithm version + same context → same result*, across processes, platforms, and machines (ARCHITECTURE §5.1). Consumers persist seeds to replay openings and to verify them server-side.

The rules below are not style preferences. **Violating any of them breaks that promise silently, and will pass every test on your machine.** They only fail for somebody else, on another CPU or in another locale, long after the change shipped.

### 1. Integer arithmetic only in the selection path

No `float`, no `double`, no `Math.*`. Weights are integers and cumulative comparisons are integer comparisons.

JIT-level FMA contraction, vectorisation choices, and intrinsic implementations differ across platforms. A weight comparison landing near a boundary can resolve one way on x64 and the other way on ARM.

### 2. No unordered iteration anywhere in selection

Never enumerate a `Dictionary` or `HashSet` to build or order a pool, a card list, or anything else that feeds selection. Their enumeration order is not contractual.

Dictionaries are fine for *lookup* — `Catalogue` uses them — but the ordered arrays are what selection walks. Content is exposed in **authoring order**, and that order is load-bearing.

### 3. Ordinal string comparison only

Use `StringComparison.Ordinal`, `string.CompareOrdinal`, and `StringComparer.Ordinal`. Never the culture-sensitive defaults.

`string.Compare` and `Array.Sort` on strings are culture-sensitive by default. Ordering pool members with them would produce different results under a Turkish locale than an invariant one.

### 4. Draw order is part of the contract

The engine consumes random draws in a fixed order: for each slot in authoring order, the upgrade rolls first — one per tier of the slot's upgrade chain that is *reached* — then the selection roll.

Adding, removing, or reordering a draw shifts every subsequent value in the sequence and changes results for every existing seed. If you must change it, that is a version bump, not a refactor.

**A slot with a single upgrade consumes exactly one upgrade roll** (ARCHITECTURE §4.1). A chained slot consumes between one and its depth, because a tier is rolled only once the tier below it has fired. That is a *variable* count, and it is deterministic given the same inputs — the same property `NextBounded`'s rejection loop already has. It is not the thing the next rule forbids.

**A mechanic that decides an outcome must not take a draw of its own.** Pity and duplicate protection both obey this:

- A **pity rule** overrides an upgrade roll that has *already* been consumed. The roll happens whether or not the outcome is already decided — skipping it when pity has settled the matter would shift every later draw.
- **Duplicate protection** reshapes the pool *before* the single selection roll. It never rejects and redraws. Rejection sampling would consume a variable number of draws and, worse, skew the weights the author wrote down — the same objection ARCHITECTURE §4.1 raises against cross-slot constraints.

### 5. The context is an input, not ambient state

`OpeningContext` carries the player's collection and their pity counters, and it feeds selection: duplicate protection changes a pool's total weight, and therefore the bound handed to the PRNG. **The same seed under a different collection is a different opening.**

That is the contract working correctly — the context is one of its four terms, not an exception to it — but it has two consequences worth holding on to. A consumer replaying an opening must persist the context alongside the seed. And a test asserting a fixed result must pin the context as explicitly as it pins the seed.

The engine keeps no state between openings. Pity counters arrive on the context and leave on `OpeningResult.UpdatedPityCounters`; a caller who ignores them leaves the guarantee frozen at its first attempt.

### 6. The PRNG's output is public API

`Xoshiro256StarStar` implements a published algorithm, and `RandomSource.NextBounded` implements a specific unbiased reduction whose rejection behaviour consumes a variable number of raw draws.

Neither may change without bumping `Xoshiro256StarStar.AlgorithmId`. `DeterminismTests.Generator_is_pinned_to_the_reference_sequence` guards this against an independently computed reference sequence — if it fails, you have changed the algorithm, whether or not you meant to.

## The public API is frozen

Everything in the shipped assemblies is a **permanent v1 commitment**. A member removed or changed breaks every consumer compiled against it; a member added can never be withdrawn.

`tests/Fortuitous.Tests/PublicApi/*.approved.txt` holds the reviewed surface of each shipped assembly, and `PublicApiTests` compares it on every run. **A failure there is not a test to fix — it is a design decision you have made, possibly without noticing.** Read the diff:

- Something **removed or changed**: a breaking change. It needs to be intended, and ARCHITECTURE updated in the same commit.
- Something **added**: a new commitment. Ask whether it needs to be public at all. `internal` costs nothing to widen later and cannot be narrowed once shipped — which is design principle §11.1 in its most literal form.

Regenerate with `FORTUITOUS_REGENERATE_PUBLIC_API=1`. Like the golden files, the run then **fails on purpose**: review the diff, commit it, re-run without the variable.

Three habits fall out of this:

- **Default to `internal`.** Engine *outputs* — `OpeningResult`, `OpenedCard`, `CardPool`, `PoolEntry` — have internal constructors, because a hand-built one is a claim about an opening that never happened. `Fortuitous.Scenarios` produces real results deterministically, which is both cheaper and incapable of drifting from the engine.
- **An interface asks only for what its callers need.** `IRandomSource` asks for a bounded draw and an algorithm id. `Next()` is on the `RandomSource` base class, because `ScriptedRandomSource` has no raw sequence to give and would have to throw.
- **A schema is not a set of classes.** `Fortuitous.Json`'s document DTOs are internal. What the package commits to is the JSON, and nothing in its public surface mentions a document type.

## The `netstandard2.1` promise is checked, not assumed

Core targets `netstandard2.1` so Unity and Godot can consume it, and pays for that permanently (ARCHITECTURE §9). Two guards keep the payment worth something, and both live in `PlatformConsumptionTests` and `tests/Fortuitous.Consumer.NetStandard21`:

- **A `netstandard2.1` consumer at `LangVersion 8.0` compiles against the whole public API**, on every `dotnet test`; a public type it does not use fails the suite. The test suite targets `net10.0` and so cannot notice a public API that quietly requires something newer. If you add a public member, exercise it there.
- **Serialization must resolve through the source-generated context.** **Never build a `JsonSerializerOptions` in `Fortuitous.Json`**: it can lose the generated resolver, and `System.Text.Json` then falls back to reflection without saying so, which fails only in an IL2CPP build. Put settings on `[JsonSourceGenerationOptions]` and name a generated `JsonTypeInfo` at the call site. A source audit enforces it. See [docs/PLATFORMS.md](docs/PLATFORMS.md).

## Scope discipline

The architecture keeps several things out of core on purpose: cross-slot pack constraints, reveal ordering, serial numbering, trading and gameplay. Re-adding one is a design decision, not an implementation detail.

Two principles matter most here:

- **Discover extension points; don't design them.** Extensibility is cheap to add later and expensive to remove once public.
- **Core owns no persistence, and therefore no persistence policy.**

## Testing

Use `Fortuitous.Scenarios` rather than hunting for seeds.

### How the test project is laid out

Folders mirror `src/`, except for the last three, which group by what a test *is* rather than what it covers. Namespaces follow the folders; `TestContent` and `RepositoryPath` stay at the root so every folder sees them without a `using`.

```
Cards/       the catalogue, filters, the rarity ladder
Packs/       pools, odds authoring, weighted selection, without-replacement
Opening/     the engine — opening, upgrades, pity, duplicate protection, replay
Randomness/  the seed source
Json/        the versioned content schema

Golden/      the golden files, their content, writer and comparer
PublicApi/   the approved API listings and the surface renderer
Guards/      determinism, the source audits, platform consumption, the README examples
```

**The bottom three protect what this library promises.** They pin a *contract* rather than a behaviour, they read files out of the working tree, and a failure in one is a decision to make rather than a bug to fix. Everything above them is an ordinary behavioural test that can be read, changed and deleted on its own merits.

`Golden/` and `PublicApi/` keep their checked-in data next to the code that reads it, which is why they are folders rather than files in `Guards/`.

**Coverage** is collected over `Fortuitous`, `Fortuitous.Economy`, `Fortuitous.Json`, `Fortuitous.Minting` and `Fortuitous.Storage`, and gated in CI at 84% line / 73% branch per assembly:

```
dotnet test --collect:"XPlat Code Coverage" --settings coverage.runsettings --results-directory TestResults
pwsh ./scripts/Check-Coverage.ps1
```

The floors are a **ratchet against regression, not a target**. Lowering one is legitimate — code deleted, a branch that can no longer be reached — as long as the reason lands in the same commit. Raising one to chase a number is not: the uncovered remainder in core is mostly value-type boilerplate (`GetHashCode`, `operator !=`) that no test should exist for. [docs/COVERAGE.md](docs/COVERAGE.md) has the current figures and what coverage cannot show.

`ScriptedRandomSource` scripts bounded draws directly, so a test states the outcome it wants. `RandomSources.AlwaysLowest` / `AlwaysHighest` force a mechanic to fire or not fire without caring which card results. A test that hard-codes "seed 48291 produces a mythic" is unreadable and breaks the moment content changes — prefer scripting.

`RecordingCardCollection` stands in for a player's storage and counts the bulk questions the engine asked it. That count is the only way to see the property ARCHITECTURE §6 exists to protect: a collection questioned once per *card* rather than once per *pool* is an N+1 against a real database, and nothing in an `OpeningResult` would ever reveal it.

### Golden files

`tests/Fortuitous.Tests/Golden/*.golden.txt` pin real pack outcomes for known seeds. **If one of these fails, do not regenerate it until you know why it changed.** A diff there means an opening that already existed now produces something different — every seed a consumer persisted would replay to different cards. That is a determinism break unless the algorithm id in the file header changed too.

Regenerate with `FORTUITOUS_REGENERATE_GOLDEN=1`. The run then **fails on purpose**: review the diff, commit it, and re-run without the variable. Regeneration that reported success would let a CI job with the variable set rewrite every expectation and go green.

The content behind these files is frozen in `GoldenContent.cs`, separate from `TestContent` on purpose. Sharing them would mean that adding one card to make an unrelated test readable rewrites every pinned outcome in the repository — and a golden file that gets regenerated on reflex protects nothing.

### Changing the content schema

`Fortuitous.Json` owns a **versioned** document format, and a document outlives the code that wrote it. Adding a field, renaming one, or changing what a field means is a schema change, and a schema change needs a version bump plus a decision about what the loader does with the old version — not a quiet edit to a DTO.

The current version is 3. Version 2 added nested upgrade tiers and version 3 a card's `printRun`. Both are optional fields that change the meaning of nothing else, so older documents are **read unchanged**. Two rules are enforced:

- **A document may not use a field newer than the version it declares.** A hand-edited version-1 document with a nested tier would load correctly here and lose a whole tier of the pack on the version-1 build it claims to target. That is precisely the quiet wrongness the version number exists to prevent, so it is refused with the path and the version it needs.
- **Writing always emits the current version.** Writing normalises (pools become explicit entries), and the declared version describes the document being produced rather than the one it came from.

`JsonContent.SchemaVersion` is therefore the version this build *writes*, and the newest it reads.

Two properties are easy to break by accident:

- **Array order is content.** Sets, cards, pool entries and slots are authoring order, and authoring order feeds selection. Nothing in the reader or writer may sort them for tidiness.
- **Writing is normalising and must stay idempotent.** The writer emits explicit pool entries, so the first write of a filter-authored document changes its shape. Every write after that must be byte-identical, or the output stops working as a baseline to diff against.

### Benchmarks

`benchmarks/Fortuitous.Benchmarks` is a **baseline, not a gate**: nothing fails if the numbers move, and CI builds the project without running it, because a hosted runner's machine is unknowable and the machine is part of the measurement.

Re-run and update [docs/BENCHMARKS.md](docs/BENCHMARKS.md) after any change to `DuplicateProtection`, `CardPool` construction, or the selection loop — replacing the table and the machine details together. Optimisation follows measurement (ARCHITECTURE §10), so the table must match a real run.

### Tests that read the repository must locate it with `RepositoryPath`

The golden files, the approved API listings, `SelectionPathAuditTests`, `PlatformConsumptionTests` and `ReadmeExampleTests` all read checked-in files out of the working tree. **Locate them through `RepositoryPath`, never through `[CallerFilePath]`.**

`[CallerFilePath]` is the obvious way and it is wrong here. `ContinuousIntegrationBuild` — set for CI, and by the release checklist — turns on `DeterministicSourcePaths`, which rewrites every embedded source path to a synthetic root: `/_/tests/Fortuitous.Tests/Golden/GoldenFile.cs`. Nothing exists there at runtime, so the tests pass on a developer's machine and fail on CI.

Two things guard against this. `Directory.Build.props` scopes `ContinuousIntegrationBuild` to `src/`, because a test assembly is never packed and gains nothing from a normalised path. And `RepositoryPathTests` fails the build if `[CallerFilePath]` reappears anywhere under `tests/`, because a command line passing the property explicitly still overrides the project.

### The audit runs on every build

`SelectionPathAuditTests` reads the core source and enforces rules 1–3 above, because no behavioural test can: a `double` in the selection path produces the right answer on the machine that wrote it, and a culture-sensitive comparison produces the right answer in every locale but the one nobody runs.

A `foreach` in `src/Fortuitous` must be listed in that test's allowlist with the reason it cannot feed selection. If you add one, write the justification — and if you remove one, remove its entry, because the allowlist is checked for stale exemptions too.

Both exhaustion and out-of-range scripted values throw, so a script that drifts out of step with the engine's draw order fails loudly rather than silently testing something else.
