# Contributing to Fortuitous

Read [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) first — it is the source of truth, and it records *why* each decision was made along with what it costs. If an implementation exposes a contradiction in it, raise the contradiction rather than quietly working around it.

## Building

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download) to build, though the library itself targets `netstandard2.1`.

```
dotnet build
dotnet test
dotnet test --filter "FullyQualifiedName~Fortuitous.Tests.DeterminismTests"
```

## The determinism discipline

**Read this before touching anything in the selection path.**

Fortuitous makes a public promise: *same seed + same content + same algorithm version → same result*, across processes, platforms, and machines (ARCHITECTURE §5.1). Consumers persist seeds to replay openings and to verify them server-side.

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

The engine consumes random draws in a fixed order: for each slot in authoring order, the upgrade roll first (when the slot has one), then the selection roll.

Adding, removing, or reordering a draw shifts every subsequent value in the sequence and changes results for every existing seed. If you must change it, that is a version bump, not a refactor.

### 5. The PRNG's output is public API

`Xoshiro256StarStar` implements a published algorithm, and `RandomSource.NextBounded` implements a specific unbiased reduction whose rejection behaviour consumes a variable number of raw draws.

Neither may change without bumping `Xoshiro256StarStar.AlgorithmId`. `DeterminismTests.Generator_is_pinned_to_the_reference_sequence` guards this against an independently computed reference sequence — if it fails, you have changed the algorithm, whether or not you meant to.

## Scope discipline

The roadmap is deliberately narrow, and the architecture records several things as *excluded with rationale* rather than merely absent — cross-slot pack constraints, reveal ordering, serial numbering, trading, gameplay. Re-adding one is a design decision, not an implementation detail.

Two principles from the design discussion are worth repeating:

- **Discover extension points; don't design them.** Extensibility is cheap to add later and expensive to remove once public.
- **Core owns no persistence, and therefore no persistence policy.**

## Testing

Use `Fortuitous.Testing` rather than hunting for seeds.

`ScriptedRandomSource` scripts bounded draws directly, so a test states the outcome it wants. `RandomSources.AlwaysLowest` / `AlwaysHighest` force a mechanic to fire or not fire without caring which card results. A test that hard-codes "seed 48291 produces a mythic" is unreadable and breaks the moment content changes — prefer scripting.

Both exhaustion and out-of-range scripted values throw, so a script that drifts out of step with the engine's draw order fails loudly rather than silently testing something else.
