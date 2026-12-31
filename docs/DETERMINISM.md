# The determinism guarantee

You can rely on this guarantee, and it will not change without a major version. This page says what it covers,
what to save so that you can replay an opening, and what it leaves out.

> **Same seed + same content + same algorithm version + same context → same result**, across
> processes, platforms, and machines.

## What a replay needs

A replay needs all four of these. The context is the one people miss.

| Term | What it is | Who holds it |
|---|---|---|
| **Seed** | The `ulong` a `Xoshiro256StarStar` was made with | You. The engine receives an `IRandomSource` and never sees the seed, so it cannot report it |
| **Content** | The `PackDefinition`: its slots, its pools, and their entries and weights, in authoring order | You. Recorded on the result only if you name it with `OpeningContext.WithContentId` |
| **Algorithm version** | `IRandomSource.AlgorithmId`, e.g. `xoshiro256**/1` | Reported on every result |
| **Context** | The `OpeningContext`: collection, pity counters, duplicate-protection policy | Partly reported on every result ([What to save](#what-to-save)) |

**A seed alone is not enough.** Duplicate protection reshapes a pool *before* the selection roll. That changes the
pool's total weight, and so the range the generator draws from. If you replay a seed with a different collection,
you can correctly get a different pack (ARCHITECTURE §5.1).

## What stays the same

Everything on `OpeningResult`:

- the cards, in slot order;
- where each came from: its slot, the pool it was drawn from, whether an upgrade fired and whether a
  roll or a pity rule caused it, and what duplicate protection did;
- the updated pity counters.

`GoldenFileTests` compares all of this with checked-in files, using a context that is not empty. If it fails,
determinism is broken, so do not just regenerate the files.

## What to save

You have to save these yourself. The library does not know how your system identifies packs and players, so it has no
ready-made format for them.

For each opening, save:

1. **The seed.** It is not on the result.
2. **An identifier for the pack definition**, in whatever form your content pipeline uses.
3. **`result.ReplayRecord`**, which holds:
   - `AlgorithmId`, so that a replay can *refuse* to run on a different generator;
   - `Ownership`, the `OwnedCards` per pool, in pool entry order. This is **not the player's whole
     collection**. The engine only asks about the cards in the pools it used, so the record stays small
     even when the collection is large;
   - `PityCountersRead`, the counters *as they stood when the engine read them*. `UpdatedPityCounters`
     is what they became, which the *next* opening needs. If a pity guarantee fired, you cannot reproduce
     the opening without the counter that decided it;
   - `ContentId`, the id you supplied with `OpeningContext.WithContentId`, or `null`. The library
     cannot identify your content, so you have to name it. Without an id, a content patch makes every saved
     seed replay differently with no warning. With one, your replay can compare it and refuse if it does not
     match, as it can with `AlgorithmId`.

## What breaks it

The library's own code follows these rules, which [CONTRIBUTING.md](../CONTRIBUTING.md) explains in full. Breaking
one gives **no warning**. The code still runs and local tests still pass, but results can differ on another
machine.

| Rule | Why |
|---|---|
| Integer arithmetic only in the selection path | Floating-point results differ across platforms, through FMA contraction, vectorisation and `Math` intrinsics. A comparison near a boundary can go one way on ARM and the other on x64 |
| No unordered iteration feeding pools or content order | The order of a `Dictionary` or `HashSet` is not guaranteed. Dictionaries are only for lookup, and selection goes through ordered arrays |
| Ordinal string comparison only | Culture-sensitive comparison makes identity depend on the machine's locale |
| Draw order is fixed: per slot, one upgrade roll per tier of the slot's upgrade chain that is *reached*, then the selection roll | Any change shifts every later value, so every saved seed replays differently. A chained slot takes a varying number of rolls, but always the same number for the same inputs. A slot with a single upgrade rolls exactly once |
| `Xoshiro256StarStar`'s output and `RandomSource.NextBounded`'s rejection behaviour cannot change | Rejection consumes a *variable* number of raw draws, so changing it shifts the whole sequence. Changing either needs a new `AlgorithmId` |

`SelectionPathAuditTests` checks the core source for the first three on every build, and
`DeterminismTests.Generator_is_pinned_to_the_reference_sequence` compares the generator with an independently
computed sequence.

### In your code

The library cannot prevent these three mistakes:

- **Sharing a generator.** Make a new one for each opening. Every draw changes the state of a
  `Xoshiro256StarStar`, and it has no locking, so two threads drawing from one corrupt it. Even on one thread, a
  shared generator (such as one registered as a DI singleton) makes each opening depend on every opening
  before it, so none replays from its seed. Share a `SeedSource` instead. It is thread-safe, and gives each
  opening a new seed.

  ```csharp
  services.AddSingleton<SeedSource>();                                     // safe to share

  var seed = seeds.Next();                                                 // persist with the opening
  var result = PackOpener.Open(pack, context, new Xoshiro256StarStar(seed)); // a new generator, every time
  ```

- **A collection that changes during an opening.** The engine calls `ICardCollection.GetOwned` while it opens a
  pack. If the collection changes, or gives two different answers, you cannot replay that opening, and nothing
  reports it. This is easy to hit in ASP.NET Core, where openings run at the same time. The safest choice is to
  give the engine an immutable snapshot and not a live repository.
- **Changing or reusing card ids.** The catalogue only checks its own content and cannot see your previous
  release. Declare a rename with `previousIds`. If an old id is also the live id of another card, the catalogue
  refuses to build, because saved collections would hold the wrong card (ARCHITECTURE §3.2, §3.4).

## Algorithm versions

`AlgorithmId` names the generator and its version. Save it with each seed.

- If a generator's output changed **without** a new id, a replay would produce different cards and report
  success.
- With a new id, an old record still has the old one, so a replay can compare them and refuse.
- **Test doubles report their own ids**: `scripted/1`, `always-lowest/1` and `always-highest/1`. A
  result with one of these did not come from a seed, so you cannot replay it from one.

Each golden file has the algorithm id in its header. If the outcomes change and the id does not, the change was a
mistake.

## What is not guaranteed

- **Reveal order.** Results are in slot order. The order you reveal them in is up to your game
  (ARCHITECTURE §4.3).
- **The same result after you change your content.** Adding a card to a pool changes the pool's total weight, and
  so every draw from it. To replay openings from before a content release, keep the old version of the
  content.
- **Anything about `System.Random`.** Fortuitous does not use it, and you should not either if you want to
  replay. Microsoft does not guarantee that a *seeded* `Random` gives the same sequence in every .NET version.
  Seeded instances have kept the old algorithm so far, but that could change (ARCHITECTURE §5.2).
- **The JSON schema staying the same between versions.** Each document has a `schemaVersion`, and an unknown version is
  refused.

## Check it yourself

```
dotnet test --filter "FullyQualifiedName~DeterminismTests"   # the PRNG against a reference sequence
dotnet test --filter "FullyQualifiedName~GoldenFileTests"    # whole pack outcomes, non-empty context
dotnet test --filter "FullyQualifiedName~SelectionPathAudit" # the source rules above
```

CI runs the whole suite, golden files included, on linux-x64, linux-arm64, windows-x64 and
macos-arm64. If one platform fails, the others still finish, so you can see *which* ones disagree.
