# Benchmarks

An unprotected eleven-slot opening takes about **690 ns and 1.6 KB**. With duplicate protection it takes
about **17 µs and 28.7 KB**, because the pools are rebuilt around what the player owns.

Run it yourself with:

```
dotnet run -c Release --project tests/Fortuitous.Benchmarks -- --filter "*"
```

Without a filter, it stops and asks which benchmarks to run.

## The content being measured

Sized like a real product: **81 commons, 100 uncommons, 60 rares, 20 mythics**, in a booster of 7 common
slots, 3 uncommon slots, and a rare slot upgrading 1-in-7 with a pity rule. Cost grows with pool size, so
a pool of three commons would look free.

The collection owns roughly half of every rarity, which is where duplicate protection does the most work.
With an empty collection there is nothing to exclude, and with a complete one it gives up immediately.

## Results

**2026-12-31 · AMD Ryzen 9 5900X · Windows 11 26300 · .NET 10.0.13 · X64 RyuJIT x86-64-v3 ·
BenchmarkDotNet 0.15.8, ShortRun (3 warmup, 3 iterations)**

| Method | Mean | Ratio | Allocated | Alloc ratio |
|---|---:|---:|---:|---:|
| `Open_with_no_context` | 689.5 ns | 1.00 | 1.60 KB | 1.00 |
| `Open_with_pity_counters` | 745.8 ns | 1.08 | 1.95 KB | 1.21 |
| `Open_with_duplicate_protection` | 17,439 ns | 25.29 | 28.73 KB | 17.90 |
| `Open_one_slot_from_a_protected_pool` | 17,017 ns | 24.68 | 28.32 KB | 17.65 |
| `Open_seven_slots_sharing_a_protected_pool` | 17,223 ns | 24.98 | 28.73 KB | 17.90 |

This is a short run with wide error margins, so compare the ratios and do not treat the times as exact.

## What the results show

**Detailed results do not need a faster path.** One core opens around 1.4 million packs per second, so a
separate low-allocation opening path is not worth building.

**Slots that share a pool share its cost.** The last two rows differ only in how many common slots share
one protected pool. Six more slots add 0.41 KB, because the reshaped pool is built once per opening.

**Protection costs about 25 times an unprotected opening.** That is the cost of building each reshaped
pool once. Making it cheaper is an open question (ROADMAP M16).

**Pools without replacement are not cached or measured here.** They change after every draw, so a cached
copy could deal the same card twice. `ReshapedPoolCacheTests` and `WithoutReplacementTests` guard this.

## Updating the figures

Run these before and after any change to `DuplicateProtection`, `CardPool` construction or the selection
loop, on the same machine and the same day: Windows and .NET updates change the times too. Then replace the table and the machine details above. Nothing in CI fails if
the numbers move.
