# Benchmarks

An unprotected eleven-slot opening takes about **670 ns and 1.6 KB**. With duplicate protection it takes
about **14.5 µs and 28.7 KB**, because the pools are rebuilt around what the player owns.

There are three runs below: before pools were cached (M6), after (M7), and after multi-tier upgrades were
added.

Run it yourself with:

```
dotnet run -c Release --project benchmarks/Fortuitous.Benchmarks -- --filter "*"
```

Without a filter, it stops and asks which benchmarks to run.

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

All three runs used the same machine and content. They are short runs with wide error margins, so compare
the ratios and do not treat the times as exact.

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

This change touched the selection loop, so it was measured again. The rare slot here has a single upgrade,
which is the case that had to stay as cheap as before.

**2026-08-31 · AMD Ryzen 9 5900X · Windows 11 26200 (25H2) · .NET 10.0.5 · X64 RyuJIT x86-64-v3 ·
BenchmarkDotNet 0.15.8, ShortRun (3 warmup, 3 iterations)**

| Method | Mean | Ratio | Allocated | Alloc ratio |
|---|---:|---:|---:|---:|
| `Open_with_no_context` | 639.6 ns | 1.00 | 1.60 KB | 1.00 |
| `Open_with_pity_counters` | 666.5 ns | 1.04 | 1.94 KB | 1.22 |
| `Open_with_duplicate_protection` | 13,881 ns | 21.71 | 28.71 KB | 17.98 |
| `Open_one_slot_from_a_protected_pool` | 13,523 ns | 21.15 | 28.29 KB | 17.72 |
| `Open_seven_slots_sharing_a_protected_pool` | 14,344 ns | 22.44 | 28.71 KB | 17.98 |

Allocation is identical to M7 in every row. The small differences in time are within the error margin.

## What the results show

**Detailed results do not need a faster path.** At 668 ns, one core opens around 1.5 million packs per
second, so a separate low-allocation opening path is not worth building.

**Caching removed the repeated work.** The last two rows of each table differ only in how many slots share
the common pool:

|  | 1 common slot | 7 common slots | Difference |
|---|---:|---:|---:|
| **M6** mean | 22,487 ns | 36,111 ns | **+13,624 ns** for 6 extra slots |
| **M6** allocated | 36.16 KB | 56.46 KB | **+20.3 KB** for 6 extra slots |
| **M7** mean | 14,457 ns | 14,402 ns | **−55 ns** for 6 extra slots |
| **M7** allocated | 28.29 KB | 28.71 KB | **+0.42 KB** for 6 extra slots |

A protected opening went from 34,554 ns to 14,510 ns (−58%) and from 56.46 KB to 28.71 KB (−49%). M6 had
forecast about 38% and 36%. The forecast counted only the common slots, but the three uncommon slots were
also rebuilding a shared pool.

**Protection still costs about 21 times an unprotected opening.** That is the cost of building each reshaped
pool once. Making that cheaper is an open question (ROADMAP M16).

**Pools without replacement are not cached or measured here.** They change after every draw, so a cached
copy could deal the same card twice. `ReshapedPoolCacheTests` and `WithoutReplacementTests` guard this.

## Adding a run

Run these before and after any change to `DuplicateProtection`, `CardPool` construction or the selection
loop. Add a new dated section with the machine's details, and leave the old figures as they are. Nothing in
CI fails if the numbers move.
