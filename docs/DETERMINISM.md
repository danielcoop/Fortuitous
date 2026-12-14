# The determinism guarantee

This is a **public contract**, not an implementation detail (ARCHITECTURE §11.4). It is the reason
Fortuitous ships its own PRNG, stores integer weights, forbids unordered iteration in the selection
path, and pins whole pack outcomes against checked-in files. Everything below is what a consumer
may rely on, what it costs them, and where it stops.

> **Same seed + same content + same algorithm version + same context → same result**, across
> processes, platforms, and machines.

---

## 1. The four terms

A replay needs all four. Three of them are the caller's by construction; the fourth is the one
people miss.

| Term | What it is | Who holds it |
|---|---|---|
| **Seed** | The `ulong` a `Xoshiro256StarStar` was constructed with | The caller. The engine receives an `IRandomSource`, never a seed, so it cannot report one |
| **Content** | The `PackDefinition` — its slots, its pools, their entries and weights, in authoring order | The caller. Recorded on the result only if you name it with `OpeningContext.WithContentId` |
| **Algorithm version** | `IRandomSource.AlgorithmId`, e.g. `xoshiro256**/1` | Reported on every result |
| **Context** | The `OpeningContext`: collection, pity counters, duplicate-protection policy | Partly reported on every result — see §3 |

**The context is a term of the contract, and this was a correction.** The original wording named
only the first three, written before `OpeningContext` carried anything. Duplicate protection
reshapes a pool *before* the selection roll, which changes the pool's total weight and therefore
the bound handed to the generator. A seed replayed against a different collection is legitimately
a different opening. A consumer reading the old wording would conclude a seed alone suffices to
replay, and it does not (ARCHITECTURE §5.1, revised 2026-08-29).

## 2. What "same result" covers

Everything on `OpeningResult`, not merely the card ids:

- the cards, in slot order;
- the provenance of each — source slot, pool actually drawn from, whether an upgrade fired and
  whether a roll or a pity rule caused it, and what duplicate protection did;
- the updated pity counters.

`GoldenFileTests` pins exactly this, under a non-empty context, against checked-in files. A failure
there is a determinism break, not a test to regenerate.

## 3. What to persist in order to replay

The engine hands back the pieces and stops. Assembling and storing them is the consumer's, because
core owns no persistence policy (ARCHITECTURE §11.2) — there is deliberately **no sealed replay
envelope**, since bundling one would require core to have opinions about how packs and players are
identified in your system.

Persist, per opening:

1. **The seed** — you have it; the result does not.
2. **An identifier for the pack definition**, in whatever form your content pipeline uses.
3. **`result.ReplayRecord`**, which carries:
   - `AlgorithmId` — so a replay can *refuse* rather than silently diverge once the PRNG moves on;
   - `Ownership` — the `OwnedCards` per pool, in pool entry order. **Not the player's whole
     collection**: the engine only ever asks about the cards in the pools it touched, so what
     influenced the outcome is bounded by pack size rather than by how long the player has been
     collecting. This is what turns replay from "snapshot the player" into "store a handful of ids";
   - `PityCountersRead` — the counters *as they stood when the engine read them*. Not
     `UpdatedPityCounters`, which is what they became and is what the *next* opening needs. An
     opening that fired a pity guarantee cannot be reproduced without the counter that decided it.
   - `ContentId` — the id you supplied with `OpeningContext.WithContentId`, or `null`. Core owns no
     content and cannot identify it, so this is the one element you must provide for it to exist.
     Without it, a content patch makes every persisted seed replay differently with no signal; with
     it, a replay compares the id and refuses on a mismatch, as it does on `AlgorithmId`.

## 4. What breaks it

These are the rules in [CONTRIBUTING.md](../CONTRIBUTING.md), from the consumer's side. Each one
breaks the contract **silently** — the code still runs, the tests still pass locally, and the
divergence appears on someone else's machine or someone else's phone.

| Rule | Why |
|---|---|
| Integer arithmetic only in the selection path | JIT-level FMA contraction, vectorisation and `Math` intrinsics differ across platforms. A weight comparison near a boundary resolves differently on ARM than on x64 |
| No unordered iteration feeding pools or content order | `Dictionary`/`HashSet` enumeration order is not a specified order. Dictionaries are for lookup; ordered arrays are what selection walks |
| Ordinal string comparison only | Culture-sensitive comparison makes identity depend on the machine's locale |
| Draw order is contractual: per slot, one upgrade roll per tier of the slot's upgrade chain that is *reached*, then the selection roll | Any change reshuffles every value downstream, so every persisted seed replays differently. A chained slot consumes a variable count — deterministic given the same inputs, which is what the contract asks — and a slot with a single upgrade rolls exactly once, as it always has |
| `Xoshiro256StarStar`'s output and `RandomSource.NextBounded`'s rejection behaviour are public API | Rejection consumes a *variable* number of raw draws, so changing it shifts the whole sequence. Changing either requires bumping `AlgorithmId` |

`SelectionPathAuditTests` enforces the first three against the core source on every build, and
`DeterminismTests.Generator_is_pinned_to_the_reference_sequence` pins the PRNG against an
independently computed reference.

### On your side of the line

Three things core can document and cannot prevent:

- **One generator per opening; share seeds, never a generator.** A `Xoshiro256StarStar` holds
  state that every draw advances, with no synchronisation. Two threads drawing from one corrupt it,
  and even single-threaded sharing — the natural result of registering one as a DI singleton —
  makes each opening depend on every opening before it, so none replays from its seed. Share a
  `SeedSource` instead: it is thread-safe, and it hands out a fresh seed per opening.

  ```csharp
  services.AddSingleton<SeedSource>();                                     // safe to share

  var seed = seeds.Next();                                                 // persist with the opening
  var result = PackOpener.Open(pack, context, new Xoshiro256StarStar(seed)); // a new generator, every time
  ```

- **`ICardCollection` implementations must be pure reads.** The engine calls `GetOwned` during an
  opening. A collection that mutates under a running opening, or answers differently between two
  calls within one, breaks replayability with no signal at all — and concurrent openings are
  routine in ASP.NET Core, a stated integration target. If you want a hard guarantee, hand the
  engine an immutable snapshot rather than a live repository.
- **Card ids must be stable.** Core validates what it can see inside one catalogue; it cannot see
  your previous release. Declared renames are what `previousIds` are for, and an alias colliding
  with a live id fails the catalogue build — that is the one failure mode that otherwise corrupts
  persisted collections silently (ARCHITECTURE §3.2, §3.4).

## 5. Versioning policy

`AlgorithmId` is the version, and it travels with persisted seeds rather than living in a document
somewhere.

- Changing a generator's output **without** changing its id is the single mistake the property
  exists to prevent. A replay would then produce different cards and report success.
- Changing it **with** an id bump is safe and expected: an old record carries the old id, so a
  replay can compare and refuse.
- **Test doubles report their own ids** — `scripted/1`, `always-lowest/1`, `always-highest/1`. A
  result stamped this way did not come from a seed and cannot be replayed from one. That is a
  feature: a golden file or an audit record carrying one is visibly a test artefact.

The golden files carry the algorithm id in their header, so an intended bump shows up as an
intended diff, and an unintended output change shows up as an unintended one.

## 6. What is *not* guaranteed

- **Reveal order.** Results are in slot order; core defines no reveal sequencing, because that is
  presentation (ARCHITECTURE §4.3).
- **Stability across content edits.** Adding a card to a pool changes that pool's total weight and
  therefore every draw against it. This is not a bug — the contract names content as one of its
  terms — but it means a content release is a replay boundary unless you version your content.
- **Anything about `System.Random`.** Fortuitous does not use it and neither should a caller who
  wants to replay. Microsoft explicitly declines to guarantee that a *seeded* `Random` produces the
  same sequence across .NET versions; the algorithm is implementation-defined. Seeded instances
  have kept the legacy algorithm in practice, but that is observed behaviour, not a contract
  (ARCHITECTURE §5.2).
- **Cross-version stability of the JSON schema.** `schemaVersion` gates it, and an unknown version
  is refused rather than guessed at.

## 7. Verifying it yourself

```
dotnet test --filter "FullyQualifiedName~DeterminismTests"   # the PRNG against a reference sequence
dotnet test --filter "FullyQualifiedName~GoldenFileTests"    # whole pack outcomes, non-empty context
dotnet test --filter "FullyQualifiedName~SelectionPathAudit" # the source rules above
```

CI runs the whole suite, golden files included, on linux-x64, linux-arm64, windows-x64 and
macos-arm64, with `fail-fast` off so a disagreement shows *which* platforms disagreed. That matrix
is the cross-platform half of the guarantee, and it is the only way to observe it.
