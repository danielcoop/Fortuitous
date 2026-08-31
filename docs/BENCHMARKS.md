# Benchmarks — the §10 baseline

ARCHITECTURE §10 has held one position since M0: **rich results in v1; a low-allocation path only
if benchmarks justify it.** It also recorded a specific suspicion during M2 — that duplicate
protection rebuilds an identical reshaped pool once per protected slot, so slots sharing a pool do
the same work repeatedly — and deliberately left it unfixed, "recorded as a benchmark target so the
first measurement has something to confirm".

**M6 took that measurement; M7 made the change and re-ran it.** Both runs are below. A performance
claim carrying only the *after* number is not a measurement, and the before/after pair is the whole
evidence that M7 did what it said it would.

A third run follows them, taken when multi-tier upgrade slots changed the selection loop. It moved
nothing, which is the only interesting thing about it — but a table that no longer matches a run is
worse than no table, so it is recorded rather than assumed.

Run it yourself with:

```
dotnet run -c Release --project benchmarks/Fortuitous.Benchmarks -- --filter "*"
```

Without a filter the switcher stops and asks which benchmarks to run, which is fine at a terminal
and unhelpful in a script.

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

Both runs come off the same machine, at the same short job, over the same content. A short job on
purpose: these numbers answer a design question about orders of magnitude, and a twenty-minute run
would not answer it differently. The error columns are wide as a result — read these as ratios, not
as regression baselines.

### Before — M6, reshaping once per protected slot

**2026-08-30 · AMD Ryzen 9 5900X · Windows 11 26200 · .NET 10.0.5 · X64 RyuJIT · BenchmarkDotNet
0.15.8, ShortRun (3 warmup, 3 iterations)**

| Method | Mean | Ratio | Allocated | Alloc ratio |
|---|---:|---:|---:|---:|
| `Open_with_no_context` | 702.1 ns | 1.00 | 1.60 KB | 1.00 |
| `Open_with_pity_counters` | 780.6 ns | 1.11 | 1.94 KB | 1.22 |
| `Open_with_duplicate_protection` | 34,554 ns | 49.22 | 56.46 KB | 35.36 |
| `Open_one_slot_from_a_protected_pool` | 22,487 ns | 32.03 | 36.16 KB | 22.65 |
| `Open_seven_slots_sharing_a_protected_pool` | 36,111 ns | 51.43 | 56.46 KB | 35.36 |

### After — M7, reshaping once per pool per opening

**2026-08-31 · AMD Ryzen 9 5900X · Windows 11 26200 (25H2) · .NET 10.0.5 · X64 RyuJIT x86-64-v3 ·
BenchmarkDotNet 0.15.8, ShortRun (3 warmup, 3 iterations)**

| Method | Mean | Ratio | Allocated | Alloc ratio |
|---|---:|---:|---:|---:|
| `Open_with_no_context` | 668.5 ns | 1.00 | 1.60 KB | 1.00 |
| `Open_with_pity_counters` | 686.4 ns | 1.03 | 1.94 KB | 1.22 |
| `Open_with_duplicate_protection` | 14,510 ns | 21.75 | 28.71 KB | 17.98 |
| `Open_one_slot_from_a_protected_pool` | 14,457 ns | 21.67 | 28.29 KB | 17.72 |
| `Open_seven_slots_sharing_a_protected_pool` | 14,402 ns | 21.58 | 28.71 KB | 17.98 |

### After — multi-tier upgrade slots

Re-run because the change touched the selection loop: resolving a slot's upgrade became a walk up
a chain rather than a single `if`. The pack measured here has a **single-upgrade** rare slot, which
is the case that had to stay free — a chained slot legitimately does more work, and no existing
pack has one.

**2026-08-31 · AMD Ryzen 9 5900X · Windows 11 26200 (25H2) · .NET 10.0.5 · X64 RyuJIT x86-64-v3 ·
BenchmarkDotNet 0.15.8, ShortRun (3 warmup, 3 iterations)**

| Method | Mean | Ratio | Allocated | Alloc ratio |
|---|---:|---:|---:|---:|
| `Open_with_no_context` | 639.6 ns | 1.00 | 1.60 KB | 1.00 |
| `Open_with_pity_counters` | 666.5 ns | 1.04 | 1.94 KB | 1.22 |
| `Open_with_duplicate_protection` | 13,881 ns | 21.71 | 28.71 KB | 17.98 |
| `Open_one_slot_from_a_protected_pool` | 13,523 ns | 21.15 | 28.29 KB | 17.72 |
| `Open_seven_slots_sharing_a_protected_pool` | 14,344 ns | 22.44 | 28.71 KB | 17.98 |

**The allocation column is identical to M7's in every row** — 1.60, 1.94, 28.71, 28.29, 28.71 KB —
which is the useful reading. The time column drifts a few percent downward against a three-iteration
job whose error bars are wider than the drift, so it says nothing; allocation on this harness does
not drift, and an unchanged allocation profile is what "the loop does the same work" looks like
when the work is a null check either way.

## What it says

### The rich result path is still not the problem

An unprotected opening is **668 ns and 1.6 KB** for eleven slots — around 1.5 million packs per
second on one core. The per-slot provenance §10 worried about costs essentially nothing at this
scale.

M7 touched nothing on this path, and the allocation figures confirm it: 1.60 KB and 1.94 KB, byte
for byte what M6 measured. The 702 ns → 668 ns drift in the time column is run-to-run noise on a
three-iteration job, not an improvement to claim.

**No low-allocation opening path is justified by this.** The tension §10 named — simulation wanting
millions of openings per second against per-slot provenance allocating per pack — does not appear
in the numbers. That question can stay closed.

### The redundant rebuild was real, and it is gone

The last two rows were the instrument. Both packs are fully protected and differ only in how many
slots share the common pool — one versus seven — so a per-slot rebuild shows up as a slope and a
cache shows up as a flat line:

|  | 1 common slot | 7 common slots | Difference |
|---|---:|---:|---:|
| **M6** mean | 22,487 ns | 36,111 ns | **+13,624 ns** for 6 extra slots |
| **M6** allocated | 36.16 KB | 56.46 KB | **+20.3 KB** for 6 extra slots |
| **M7** mean | 14,457 ns | 14,402 ns | **−55 ns** for 6 extra slots |
| **M7** allocated | 28.29 KB | 28.71 KB | **+0.42 KB** for 6 extra slots |

Six extra slots now cost 0.42 KB between them — one `OpenedCard` and its provenance apiece, which
is what an ordinary slot costs anyway. The M7 seven-slot row is *nominally faster* than its
one-slot row, which is noise rather than a result, and is also the point: **slot count no longer
moves the number.**

### It recovered more than M6 predicted, for a reason worth writing down

A protected opening went from **34,554 ns to 14,510 ns (−58%)** and from **56.46 KB to 28.71 KB
(−49%)**. M6 forecast ~38% of the time and ~36% of the allocation, so the change over-delivered —
not because the forecast was wrong, but because of what its instrument could see.

M6 isolated the redundancy by varying the *common* slots and holding everything else fixed. The
three uncommon slots — sharing a 100-entry pool, the largest in the pack — were rebuilding that
pool three times in **both** of its rows, so their repeats cancelled out of the subtraction and
never appeared in the 38%. The cache does not care which pool a slot shares; it removed those too.

The allocation column is where that reconciles arithmetically, and it does so almost exactly:

- M6's seven-slot row, 56.46 KB, minus the six redundant common rebuilds it measured at ~3.4 KB
  each, is 36.16 KB — which is precisely M6's own one-common-slot row.
- Two surplus uncommon rebuilds, over a pool 100/81 the size of the common one, are worth roughly
  4.2 KB apiece by the same measure. Taking them out predicts **~27.8 KB**.
- Measured: **28.71 KB**, within a kilobyte of a figure derived entirely from M6's numbers.

That agreement is the useful part. The saving was not a surprise; it was the arithmetic M6 already
had, applied to every shared pool rather than to one.

### What remains: protection still costs 21× an unprotected opening

14,510 ns against 668 ns, and 28.71 KB against 1.60 KB. That gap is the reshaping itself — walking
an 81- or 100-entry pool and building a new one — and it is now done the minimum number of times a
correct implementation can do it. Making it *cheaper* is a different question from making it happen
*less often*, and it is still open. M6 said so before the cache existed, and the number after the
cache says the same thing.

### The one path deliberately left uncached

A pool with `DrawsWithoutReplacement` changes after every draw, so its reshaped form is per draw
rather than per opening and cannot be cached without serving a later slot a card an earlier slot
already took. That path still reshapes per slot, by design.

It is **not** in the table. Adding a row would have made the before/after columns non-comparable,
which is the one thing this document exists to be. It is guarded by tests instead —
`ReshapedPoolCacheTests` and `WithoutReplacementTests` both fail if the cache ever swallows it —
and measuring it is a reasonable thing to add the next time this file is regenerated for its own
sake rather than as a comparison.

## What this justifies, and what it does not

| Question | Answer from these numbers |
|---|---|
| Build a buffer/callback low-allocation opening path? | **No.** The rich path costs 1.6 KB and 668 ns. There is nothing to reclaim |
| Cache the reshaped pool per pool within one opening? | **Done — M7.** Predicted at ~38% of a protected opening, delivered 58% of the time and 49% of the allocation, with every golden file byte-identical |
| Optimise the reshaping itself? | **Still open, and now the largest remaining item.** A protected opening is 14.5 µs against 668 ns unprotected. That is a second question and deserves its own measurement before anyone writes code for it |
| Cache anything for without-replacement pools? | **No.** Their reshaped pool legitimately differs per draw; caching it would be a correctness bug wearing a performance change's clothes |

The caching change sat in the selection path, so it had to be provably behaviour-identical — a
divergence there is a determinism bug, not a performance regression. The golden files were the
check: they pin whole pack outcomes under a non-empty context with duplicate protection active,
which is exactly the code the change touched, and **not one of them moved.**

## Reading these numbers later

- **A number without its machine is not a measurement.** Both headers above are part of their
  result, and the M6 rows are kept as they were rather than refreshed — a before that has been
  re-run on a later day is not a before.
- These are a **baseline**, not a gate. Nothing in CI fails if they move. If Fortuitous ever gains a
  performance gate, `BenchmarkConfig` is where the short job would be lengthened into something
  worth gating on.
- Re-run before and after any change to `DuplicateProtection`, `CardPool` construction, or the
  selection loop, and add a fresh dated section rather than editing the old figures in place.
