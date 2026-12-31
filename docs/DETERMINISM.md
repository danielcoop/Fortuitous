# The determinism guarantee

This is a **public contract** (ARCHITECTURE §11.4). This page says what you can rely on, what you have to
save to replay an opening, and where the guarantee stops.

> **Same seed + same content + same algorithm version + same context → same result**, across
> processes, platforms, and machines.

---

## 1. The four terms

A replay needs all four. The context is the one people miss.

| Term | What it is | Who holds it |
|---|---|---|
| **Seed** | The `ulong` a `Xoshiro256StarStar` was constructed with | The caller. The engine receives an `IRandomSource`, never a seed, so it cannot report one |
| **Content** | The `PackDefinition`: its slots, its pools, and their entries and weights, in authoring order | The caller. Recorded on the result only if you name it with `OpeningContext.WithContentId` |
| **Algorithm version** | `IRandomSource.AlgorithmId`, e.g. `xoshiro256**/1` | Reported on every result |
| **Context** | The `OpeningContext`: collection, pity counters, duplicate-protection policy | Partly reported on every result (§3) |

**A seed alone is not enough.** Duplicate protection
reshapes a pool *before* the selection roll, which changes the pool's total weight and therefore
the bound handed to the generator. A seed replayed against a different collection is legitimately
a different opening (ARCHITECTURE §5.1).

## 2. What "same result" covers

Everything on `OpeningResult`:

- the cards, in slot order;
- where each came from: its slot, the pool it was drawn from, whether an upgrade fired and whether a
  roll or a pity rule caused it, and what duplicate protection did;
- the updated pity counters.

`GoldenFileTests` pins exactly this, under a non-empty context, against checked-in files. A failure
there is a determinism break, not a test to regenerate.

## 3. What to persist in order to replay

Saving these is your job. Core does not know how your system identifies packs and players, so there is
deliberately no ready-made replay envelope (ARCHITECTURE §11.2).

Persist, per opening:

1. **The seed.** You have it; the result does not.
2. **An identifier for the pack definition**, in whatever form your content pipeline uses.
3. **`result.ReplayRecord`**, which carries:
   - `AlgorithmId`, so that a replay can *refuse* to run on a different generator;
   - `Ownership`, the `OwnedCards` per pool, in pool entry order. This is **not the player's whole
     collection**. The engine asks only about the cards in the pools it touched, so the record stays
     small however long the player has been collecting;
   - `PityCountersRead`, the counters *as they stood when the engine read them*. `UpdatedPityCounters`
     is what they became, which the *next* opening needs. An opening that fired a pity guarantee cannot
     be reproduced without the counter that decided it;
   - `ContentId`, the id you supplied with `OpeningContext.WithContentId`, or `null`. Core cannot
     identify your content, so you have to name it. Without an id, a content patch makes every saved
     seed replay differently with no warning. With one, your replay can compare it and refuse on a
     mismatch, as it can with `AlgorithmId`.

## 4. What breaks it

These are the rules in [CONTRIBUTING.md](../CONTRIBUTING.md), from the consumer's side. Each one
breaks the contract **silently**: the code still runs and local tests still pass, but results differ on
another machine.

| Rule | Why |
|---|---|
| Integer arithmetic only in the selection path | Floating-point results differ across platforms, through FMA contraction, vectorisation and `Math` intrinsics. A comparison near a boundary can go one way on ARM and the other on x64 |
| No unordered iteration feeding pools or content order | `Dictionary`/`HashSet` enumeration order is not a specified order. Dictionaries are for lookup; ordered arrays are what selection walks |
| Ordinal string comparison only | Culture-sensitive comparison makes identity depend on the machine's locale |
| Draw order is contractual: per slot, one upgrade roll per tier of the slot's upgrade chain that is *reached*, then the selection roll | Any change reshuffles every value downstream, so every persisted seed replays differently. A chained slot takes a varying number of rolls, but always the same number for the same inputs. A slot with a single upgrade rolls exactly once |
| `Xoshiro256StarStar`'s output and `RandomSource.NextBounded`'s rejection behaviour are public API | Rejection consumes a *variable* number of raw draws, so changing it shifts the whole sequence. Changing either requires bumping `AlgorithmId` |

`SelectionPathAuditTests` enforces the first three against the core source on every build, and
`DeterminismTests.Generator_is_pinned_to_the_reference_sequence` pins the PRNG against an
independently computed reference.

### On your side

Three things core can document and cannot prevent:

- **One generator per opening; share seeds, never a generator.** A `Xoshiro256StarStar` holds state that
  every draw advances, with no locking. Two threads drawing from one corrupt it. Even on one thread, a
  shared generator (such as one registered as a DI singleton) makes each opening depend on every opening
  before it, so none replays from its seed. Share a `SeedSource` instead: it is thread-safe, and it
  hands out a fresh seed per opening.

  ```csharp
  services.AddSingleton<SeedSource>();                                     // safe to share

  var seed = seeds.Next();                                                 // persist with the opening
  var result = PackOpener.Open(pack, context, new Xoshiro256StarStar(seed)); // a new generator, every time
  ```

- **`ICardCollection` implementations must be pure reads.** The engine calls `GetOwned` during an
  opening. If a
  collection changes during an opening, or answers differently between two calls, that opening cannot
  be replayed, and nothing reports it. This is easy to hit in ASP.NET Core, where
  openings run at the same time. To be certain, hand the engine an immutable snapshot and not a live
  repository.
- **Card ids must be stable.** Core validates what it can see inside one catalogue; it cannot see your
  previous release. Declare a rename with `previousIds`. If an old id is also the live id of another
  card, the catalogue refuses to build, because that would silently corrupt saved collections
  (ARCHITECTURE §3.2, §3.4).

## 5. Versioning policy

`AlgorithmId` is the version, and it is saved alongside each seed.

- Changing a generator's output **without** changing its id is the mistake the property exists to
  prevent: a replay would produce different cards and report success.
- Changing it **with** an id bump is safe and expected: an old record carries the old id, so a
  replay can compare and refuse.
- **Test doubles report their own ids**: `scripted/1`, `always-lowest/1` and `always-highest/1`. A
  result with one of these did not come from a seed and cannot be replayed from one, so it is easy to
  recognise as a test result.

The golden files carry the algorithm id in their header, so an intended bump shows up as an
intended diff, and an unintended output change shows up as an unintended one.

## 6. What is *not* guaranteed

- **Reveal order.** Results are in slot order; core defines no reveal sequencing, because that is
  presentation (ARCHITECTURE §4.3).
- **Stability across content edits.** Adding a card to a pool changes that pool's total weight and
  therefore every draw against it. The contract includes content, so this is expected. Unless you keep
  old versions of your content, a content release ends replay for the openings before it.
- **Anything about `System.Random`.** Fortuitous does not use it and neither should a caller who wants
  to replay. Microsoft explicitly declines to guarantee that a *seeded* `Random` produces the same
  sequence across .NET versions; the algorithm is implementation-defined. Seeded instances have kept the
  old algorithm so far, but Microsoft does not promise it (ARCHITECTURE §5.2).
- **Cross-version stability of the JSON schema.** `schemaVersion` gates it, and an unknown version is refused.

## 7. Verifying it yourself

```
dotnet test --filter "FullyQualifiedName~DeterminismTests"   # the PRNG against a reference sequence
dotnet test --filter "FullyQualifiedName~GoldenFileTests"    # whole pack outcomes, non-empty context
dotnet test --filter "FullyQualifiedName~SelectionPathAudit" # the source rules above
```

CI runs the whole suite, golden files included, on linux-x64, linux-arm64, windows-x64 and
macos-arm64, with `fail-fast` off so that a failure shows *which* platforms disagreed.
