# Benchmarks — the §10 baseline

ARCHITECTURE §10 has held one position since M0: **rich results in v1; a low-allocation path only
if benchmarks justify it.** It also recorded a specific suspicion during M2 — that duplicate
protection rebuilds an identical reshaped pool once per protected slot, so slots sharing a pool do
the same work repeatedly — and deliberately left it unfixed, "recorded as a benchmark target so the
first measurement has something to confirm".

This is that first measurement.

Run it yourself with:

```
dotnet run -c Release --project benchmarks/Fortuitous.Benchmarks
```

---

## The content being measured

Sized like a real product, not like the test suite: **81 commons, 100 uncommons, 60 rares, 20
mythics**, in a booster of 7 common slots, 3 uncommon slots, and a rare slot upgrading 1-in-7 with a
pity rule. The cost in question scales with pool size, and a pool of three commons would report that
it is free.

The collection owns roughly half of every rarity. An empty collection makes duplicate protection
nearly free — there is nothing to exclude — and a complete one makes it exhaust immediately;
half-owned is where it does the most work.

## Results

**2026-08-30 · AMD Ryzen 9 5900X · Windows 11 26200 · .NET 10.0.5 · X64 RyuJIT · BenchmarkDotNet
0.15.8, ShortRun (3 warmup, 3 iterations)**

A short job on purpose: these numbers answer a design question about orders of magnitude, and a
twenty-minute run would not answer it differently. The error columns are wide as a result — read
these as ratios, not as regression baselines.

| Method | Mean | Ratio | Allocated | Alloc ratio |
|---|---:|---:|---:|---:|
| `Open_with_no_context` | 702.1 ns | 1.00 | 1.60 KB | 1.00 |
| `Open_with_pity_counters` | 780.6 ns | 1.11 | 1.94 KB | 1.22 |
| `Open_with_duplicate_protection` | 34,554 ns | 49.22 | 56.46 KB | 35.36 |
| `Open_one_slot_from_a_protected_pool` | 22,487 ns | 32.03 | 36.16 KB | 22.65 |
| `Open_seven_slots_sharing_a_protected_pool` | 36,111 ns | 51.43 | 56.46 KB | 35.36 |

## What it says

### The rich result path is not the problem

An unprotected opening is **702 ns and 1.6 KB** for eleven slots — around 1.4 million packs per
second on one core. The per-slot provenance §10 worried about costs essentially nothing at this
scale. Pity counters add 11% and a third of a kilobyte.

**No low-allocation opening path is justified by this.** The tension §10 named — simulation wanting
millions of openings per second against per-slot provenance allocating per pack — does not appear
in the numbers. That question can stay closed.

### Duplicate protection costs 49× the time and 35× the allocation

This is the finding. Turning on protection takes an opening from 702 ns to 34.5 µs, and from 1.6 KB
to **56 KB per pack**. A box of 36 packs allocates 2 MB. M5's 200,000-pack simulation would churn
about 11 GB.

### The redundant rebuild §10 predicted is real, and it is roughly a third of the cost

The last two rows isolate it. Both packs are fully protected and differ only in how many slots share
the common pool — one versus seven:

|  | 1 common slot | 7 common slots | Difference |
|---|---:|---:|---:|
| Mean | 22,487 ns | 36,111 ns | **+13,624 ns** for 6 extra slots |
| Allocated | 36.16 KB | 56.46 KB | **+20.3 KB** for 6 extra slots |

That is **~2.3 µs and ~3.4 KB per redundant rebuild** — six reconstructions of a pool that had
already been reshaped, from an ownership snapshot that had already been read, within a single
opening. About **38% of the time and 36% of the allocation** of a protected opening is work done
more than once.

§10's own wording was "redundant rather than merely expensive". The measurement agrees.

## What this justifies, and what it does not

| Question | Answer from these numbers |
|---|---|
| Build a buffer/callback low-allocation opening path? | **No.** The rich path costs 1.6 KB and 702 ns. There is nothing to reclaim |
| Cache the reshaped pool per pool within one opening? | **Yes — this is now measured rather than suspected.** It removes ~38% of the cost of a protected opening and cannot change behaviour, since it returns the same reshaped pool the code already builds |
| Optimise the reshaping itself? | **Not yet.** Even after caching, a protected opening is ~22 µs against 702 ns unprotected. That gap is worth a look, but it is a second question and should get its own measurement |

The caching change sits in the selection path, so it must be provably behaviour-identical — a
divergence there is a determinism bug, not a performance regression. The golden files are what would
catch it: they pin whole pack outcomes under a non-empty context with duplicate protection active,
which is exactly the code any such change touches.

**It is not made here.** M6's deliverable was the baseline, and ARCHITECTURE §10's posture is that
optimisation follows measurement — the measurement now exists, and the change is a decision to be
taken and recorded on its own terms rather than folded into a milestone that was about establishing
the number.

## Reading these numbers later

- **A number without its machine is not a measurement.** The header above is part of the result.
- These are a **baseline**, not a gate. Nothing in CI fails if they move. If Fortuitous ever gains a
  performance gate, `BenchmarkConfig` is where the short job would be lengthened into something
  worth gating on.
- Re-run before and after any change to `DuplicateProtection`, `CardPool` construction, or the
  selection loop, and update the table with a fresh machine header rather than editing the old
  figures in place.
