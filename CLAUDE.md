# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Source of truth

`docs/ARCHITECTURE.md` records every design decision, its rationale, and its cost. `docs/ROADMAP.md` sequences the work. **Read both before changing anything structural**, and treat them as authoritative over inference from the code. If an implementation exposes a contradiction in them, raise it rather than quietly working around it.

Several things are **excluded with rationale** rather than merely missing — cross-slot pack constraints, reveal ordering, serial numbering, trading, gameplay, consumer data on `CardDefinition`. Re-adding one is a design decision, not an implementation detail.

## Commands

```
dotnet build
dotnet test
dotnet test --filter "FullyQualifiedName~Fortuitous.Tests.DeterminismTests"
```

No separate lint step: `Directory.Build.props` sets `TreatWarningsAsErrors` and `EnforceCodeStyleInBuild`, so `dotnet build` enforces `.editorconfig` style rules.

## Determinism discipline

Fortuitous promises *same seed + same content + same algorithm version → same result* across processes, platforms, and machines. The rules protecting that promise are in `CONTRIBUTING.md` and are **not** style preferences — violating them breaks the contract silently and passes every local test:

- Integer arithmetic only in the selection path (no `float`/`double`/`Math.*`).
- No unordered iteration (`Dictionary`/`HashSet`) feeding pools or content order — dictionaries are for lookup only; ordered arrays are what selection walks.
- Ordinal string comparison only.
- Draw order is contractual: per slot, upgrade roll then selection roll.
- `Xoshiro256StarStar` output and `RandomSource.NextBounded`'s rejection behaviour are public API; changing either requires bumping `AlgorithmId`.

`DeterminismTests.Generator_is_pinned_to_the_reference_sequence` guards the PRNG against an independently computed reference sequence.

## Architecture

- `src/Fortuitous` (`netstandard2.1`) — domain model, builders, pack engine, PRNG.
- `src/Fortuitous.Testing` (`netstandard2.1`) — scripted randomness and provenance assertions.
- `tests/Fortuitous.Tests` (`net10.0`) — xUnit.
- `examples/Fortuitous.Example.Console` (`net10.0`) — interactive console app; `dotnet run --project examples/Fortuitous.Example.Console`.

`netstandard2.1` is deliberate: Unity and Godot are primary integration targets and cannot consume `net10.0` (ARCHITECTURE §9). It also forgoes `Guid.CreateVersion7()`, `Random.Shared`, and generic math. `LangVersion` must stay at 9+ — `netstandard2.1` defaults to C# 8, which breaks the `System.Text.Json` source generator that `Fortuitous.Json` will need.

Key shapes:

- **A card is a *printing*** — 1:1 with a set. Variants (foil, alt-art) are *separate* `CardDefinition`s linked by an optional `AbstractCardId`, not an orthogonal axis.
- **Rarity is a label, not a probability.** Pull odds live in pack slots. Ordering comes from the catalogue's `RarityLadder`; tiers off the ladder are unranked and never satisfy a comparison filter.
- **Opening is a pure function** — `PackOpener.Open(pack, context, rng)`. State arrives as an explicit `OpeningContext` input.
- **`Catalogue` construction is load-time validation.** Errors throw `CatalogueValidationException`; suspicions surface on `Diagnostics`. Alias collisions are id-reuse detection — the one failure mode that otherwise corrupts persisted collections silently.
- **Core carries no consumer data.** Art, stats, and game-specific fields belong in consumer side tables keyed by `CardId`.

## Testing

Use `Fortuitous.Testing` rather than seed-hunting. `ScriptedRandomSource` scripts bounded draws directly; `RandomSources.AlwaysLowest`/`AlwaysHighest` force a mechanic to fire or not. Both exhaustion and out-of-range scripted values throw, so a drifting script fails loudly.
