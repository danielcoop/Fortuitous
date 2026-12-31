# Contributing to Fortuitous

Read [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) first. It is the source of truth for the design and the reasons behind it. If your change contradicts it, raise that instead of quietly working around it.

## Building

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) to build, though the library itself targets `netstandard2.1`.

```
dotnet build
dotnet test
dotnet test --filter "FullyQualifiedName~DeterminismTests"

# Performance baseline. Never run in CI, because the machine is part of the measurement.
dotnet run -c Release --project tests/Fortuitous.Benchmarks -- --filter "*"
```

`dotnet build` is also the lint step. Warnings are errors, code style is enforced, every `<see cref>` must resolve, and an unnecessary `using` (IDE0005) or an undocumented public member of a package (CS1591) fails the build.

## The determinism discipline

**Read this before touching anything in the selection path.**

Fortuitous makes a public promise: *same seed + same content + same algorithm version + same context → same result*, across processes, platforms, and machines (ARCHITECTURE §5.1). Consumers save seeds to replay openings and to verify them on a server.

**Breaking any of the rules below breaks that promise silently, and will pass every test on your machine.** It fails later, for somebody on another CPU or in another locale.

### 1. Integer arithmetic only in the selection path

No `float`, no `double`, no `Math.*`. Weights are integers, and so is every comparison between them.

Floating-point results can differ between platforms, because of FMA contraction, vectorisation and how intrinsics are implemented. A comparison near a boundary can go one way on x64 and the other way on ARM.

### 2. No unordered iteration anywhere in selection

Never enumerate a `Dictionary` or `HashSet` to build or order a pool, a card list, or anything else that feeds selection. .NET does not guarantee their order.

Dictionaries are fine for *lookup*, and `Catalogue` uses them. Selection walks ordered arrays, which keep content in **authoring order**. Changing that order changes results.

### 3. Ordinal string comparison only

Use `StringComparison.Ordinal`, `string.CompareOrdinal`, and `StringComparer.Ordinal`.

`string.Compare` and `Array.Sort` on strings depend on the machine's culture by default. A pool ordered with them could differ between a Turkish locale and an invariant one.

### 4. Draw order is part of the contract

The engine takes random draws in a fixed order. For each slot, in authoring order, it takes one upgrade roll for each tier of the upgrade chain that is *reached*, then the selection roll.

Adding, removing or reordering a draw shifts every later value and changes the result of every existing seed. It needs a major version ([docs/VERSIONING.md](docs/VERSIONING.md)).

**A slot with a single upgrade takes exactly one upgrade roll** (ARCHITECTURE §4.1). A chained slot takes between one and its depth, because a tier is rolled only once the tier below it has fired. The count varies, but the same inputs always give the same count.

**A mechanic that decides an outcome must not take a draw of its own:**

- A **pity rule** overrides an upgrade roll that has *already* been taken. The roll happens even when pity has settled the outcome, because skipping it would shift every later draw.
- **Duplicate protection** reshapes the pool *before* the single selection roll. It never rejects a card and draws again, which would take a varying number of draws and skew the weights the author wrote.

### 5. The context is an input, not ambient state

`OpeningContext` carries the player's collection and pity counters, and it affects selection. Duplicate protection changes a pool's total weight, and so the range the generator draws from. **The same seed under a different collection is a different opening.**

So a consumer who wants to replay an opening must save what it read from the context as well as the seed, and a test that expects a fixed result must fix the context too.

The engine keeps nothing between openings. Pity counters arrive on the context and leave on `OpeningResult.UpdatedPityCounters`. If the caller does not save them, the guarantee never gets any closer.

### 6. The PRNG's output is public API

`Xoshiro256StarStar` implements a published algorithm. `RandomSource.NextBounded` turns its output into an unbiased bounded value, and can use more than one raw draw to do it.

Neither may change without a new `Xoshiro256StarStar.AlgorithmId`. `DeterminismTests.Generator_is_pinned_to_the_reference_sequence` compares the generator with an independently computed sequence. If it fails, you have changed the algorithm.

### The audit runs on every build

`SelectionPathAuditTests` reads the core source and enforces rules 1–3. Ordinary tests cannot, because the code gives the right answer on the machine that wrote it.

Every `foreach` in `src/Fortuitous` must be in that test's allowlist, with the reason it cannot affect selection. If you remove one, remove its entry too: the test also fails on entries that no longer match anything.

## The public API is frozen

Everything public in the shipped assemblies is a **permanent v1 commitment**. Removing or changing a member breaks every consumer compiled against it, and a member once added can never be withdrawn.

`tests/Fortuitous.Tests/PublicApi/*.approved.txt` lists the public API of each shipped assembly, and `PublicApiTests` compares it on every run. **If it fails, you have made a design decision, possibly without noticing.** Read the diff:

- **Removed or changed:** a breaking change. Make sure it is intended, and update ARCHITECTURE in the same commit.
- **Added:** a new commitment. Ask whether it needs to be public at all. `internal` can be widened later, but nothing public can be narrowed once shipped.

Regenerate the lists with `FORTUITOUS_REGENERATE_PUBLIC_API=1`. The run then **fails on purpose**: review the diff, commit it, and run again without the variable.

When you add something:

- **Default to `internal`.** `OpeningResult`, `OpenedCard`, `CardPool` and `PoolEntry` have internal constructors, because one made by hand would describe an opening that never happened. In tests, use `Fortuitous.Scenarios` to get real results from the engine.
- **Ask an interface only for what its callers need.** `IRandomSource` asks for a bounded draw and an algorithm id. `Next()` is on the `RandomSource` base class, because `ScriptedRandomSource` has no raw sequence to give and would have to throw.
- **Keep the JSON classes internal.** `Fortuitous.Json` commits to the JSON format, and nothing in its public API mentions a document type.

## The `netstandard2.1` promise is checked, not assumed

Core targets `netstandard2.1` so that Unity and Godot can use it (ARCHITECTURE §9). Two checks protect that:

- **A `netstandard2.1` project using C# 8 compiles against the whole public API** on every `dotnet test`: `tests/Fortuitous.Consumer.NetStandard21`. The test suite targets `net10.0`, so it would not notice an API that needs something newer. If you add a public type, use it there, or the suite fails. Use new members there too.
- **Serialization must go through the source-generated context.** **Never build a `JsonSerializerOptions` in `Fortuitous.Json`.** It can lose the generated resolver, and `System.Text.Json` then falls back to reflection without saying so, which fails only in an IL2CPP build. Put settings on `[JsonSourceGenerationOptions]` and name a generated `JsonTypeInfo` in each call. `PlatformConsumptionTests` enforces it. See [docs/PLATFORMS.md](docs/PLATFORMS.md).

## Scope discipline

The architecture keeps several things out of core on purpose: cross-slot pack constraints, reveal ordering, serial numbering, trading and gameplay. Adding one is a design decision, so raise it before writing code.

- **Discover extension points; don't design them.** Extensibility is cheap to add later and expensive to remove once public.
- **Core owns no persistence, and therefore no persistence policy.**

## Testing

Use `Fortuitous.Scenarios` to choose an outcome, so that you never have to search for a seed. A test that says "seed 48291 produces a mythic" is hard to read and breaks as soon as the content changes.

- **`ScriptedRandomSource`** scripts the draws, so a test states the outcome it wants. It throws if the script runs out or a value is out of range, so a script that no longer matches the engine's draw order fails loudly.
- **`RandomSources.AlwaysLowest` and `AlwaysHighest`** make a mechanic fire or not fire, when you do not care which card results.
- **`RecordingCardCollection`** stands in for a player's storage and counts how often the engine asks it. The engine must ask once per *pool*, not once per *card*, or a real database gets an N+1 (ARCHITECTURE §6). Nothing in an `OpeningResult` would show that.

### How the test project is laid out

Folders mirror `src/`, except for the last three. Namespaces follow the folders. `TestContent`, `StringAuthoring` and `RepositoryPath` stay at the root, so every folder sees them without a `using`.

```
Cards/       the catalogue, filters, the rarity ladder
Packs/       pools, odds authoring, weighted selection, without-replacement
Opening/     the engine: opening, upgrades, pity, duplicate protection, replay
Randomness/  the seed source
Json/        the versioned content schema
Economy/     prices, free packs, the purse
Minting/     numbered copies
Storage/     saving players and copies in a database
Generators/  the constants generator

Golden/      the golden files, their content, writer and comparer
PublicApi/   the approved API listings and the surface renderer
Guards/      determinism, the source audits, platform consumption, the README examples
```

**The last three protect what this library promises.** When one of them fails, you have a decision to make before you have a bug to fix. The others are ordinary tests of behaviour, which you can change or delete on their own merits.

### Coverage

CI measures `Fortuitous`, `Fortuitous.Economy`, `Fortuitous.Json`, `Fortuitous.Minting` and `Fortuitous.Storage`, and fails if any of them drops below 84% of lines or 73% of branches:

```
dotnet test --collect:"XPlat Code Coverage" --settings coverage.runsettings --results-directory TestResults
pwsh ./scripts/Check-Coverage.ps1
```

The floors are a **ratchet against regression, not a target**. You can lower one if the same commit says why, for example because code was deleted. Do not write tests only to raise the number: most of what is uncovered in core is value-type boilerplate such as `GetHashCode` and `operator !=`. [docs/COVERAGE.md](docs/COVERAGE.md) has the current figures.

### Golden files

`tests/Fortuitous.Tests/Golden/*.golden.txt` pin real pack outcomes for known seeds. **If one of these fails, do not regenerate it until you know why it changed.** A diff means that seeds consumers have saved would now replay to different cards. That is a determinism break, unless the algorithm id in the file header changed too.

Regenerate with `FORTUITOUS_REGENERATE_GOLDEN=1`. This run also **fails on purpose**, so that a CI job with the variable set cannot rewrite every expectation and pass.

The content behind these files is frozen in `GoldenContent.cs`, separate from `TestContent`. If they shared content, adding one card for an unrelated test would rewrite every pinned outcome.

### Changing the content schema

Documents outlive the code that wrote them, so the `Fortuitous.Json` format is **versioned**. Adding a field, renaming one, or changing what one means needs a new schema version, and a decision about how the loader treats the old one.

The current version is 3. Version 2 added nested upgrade tiers and version 3 a card's `printRun`. Both are optional fields that change the meaning of nothing else, so older documents are **read unchanged**. Two rules are enforced:

- **A document may not use a field newer than the version it declares.** A version-1 document with a nested tier would load correctly here, but lose that tier on a build that reads only version 1. The loader refuses it, naming the path and the version it needs.
- **Writing always uses the current version**, whatever version the document was read from. `JsonContent.SchemaVersion` is the version this build writes and the newest it reads.

Two things are easy to break by accident:

- **Array order is content.** Sets, cards, pool entries and slots are in authoring order, which affects selection. Never sort them in the reader or writer.
- **Writing twice must give identical bytes.** The first write turns filters into explicit pool entries, so it can change a document's shape. Later writes must not, or the output is useless for comparing versions.

### Benchmarks

`tests/Fortuitous.Benchmarks` is a **baseline, not a gate**. CI builds it but does not run it, because results depend on the machine.

Run it after any change to `DuplicateProtection`, `CardPool` construction, or the selection loop. Then update [docs/BENCHMARKS.md](docs/BENCHMARKS.md), replacing the table and the machine details together.

### Tests that read the repository must locate it with `RepositoryPath`

Some tests read checked-in files, such as the golden files and the approved API lists. **Find them with `RepositoryPath`, never with `[CallerFilePath]`.**

A deterministic build, which CI and the release checklist use, rewrites source paths to a made-up root such as `/_/tests/Fortuitous.Tests/Golden/GoldenFile.cs`. Nothing exists there, so a test using `[CallerFilePath]` passes on your machine and fails on CI.

`Directory.Build.props` limits that setting to `src/`, but a property on the command line overrides it. So `RepositoryPathTests` also fails if `[CallerFilePath]` appears anywhere under `tests/`.
