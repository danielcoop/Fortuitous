# Benchmarks

An unprotected eleven-slot opening takes about **690 ns and 1.6 KB**. With duplicate protection it takes
about **18 µs and 28.7 KB**, because the pools are rebuilt around what the player owns.

A booster like a physical product's, with a foil slot and commons that never repeat, takes about **10 µs**,
or **68 µs** with duplicate protection.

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

The last four benchmarks change this:

- `Open_without_repeated_commons` uses the same booster, but its common pool draws without replacement.
- `Open_realistic_booster` also adds a foil of every card and a twelfth slot that draws from all 261
  foils. Each opening gets a new seed and generator, as it should in a game.

Loading and saving the player is not measured, because that depends on your database.

## Results

**2026-12-31 · AMD Ryzen 9 5900X · Windows 11 26300 · .NET 10.0.13 · X64 RyuJIT x86-64-v3 ·
BenchmarkDotNet 0.15.8, ShortRun (3 warmup, 3 iterations)**

| Method | Mean | Ratio | Allocated | Alloc ratio |
|---|---:|---:|---:|---:|
| `Open_with_no_context` | 691.0 ns | 1.00 | 1.60 KB | 1.00 |
| `Open_with_pity_counters` | 815.4 ns | 1.18 | 1.95 KB | 1.21 |
| `Open_with_duplicate_protection` | 17,872 ns | 25.87 | 28.73 KB | 17.90 |
| `Open_one_slot_from_a_protected_pool` | 16,732 ns | 24.22 | 28.32 KB | 17.65 |
| `Open_seven_slots_sharing_a_protected_pool` | 18,098 ns | 26.20 | 28.73 KB | 17.90 |
| `Open_without_repeated_commons` | 10,211 ns | 14.78 | 21.09 KB | 13.14 |
| `Open_without_repeated_commons_with_protection` | 45,186 ns | 65.42 | 67.33 KB | 41.96 |
| `Open_realistic_booster` | 9,892 ns | 14.32 | 21.55 KB | 13.43 |
| `Open_realistic_booster_with_protection` | 67,734 ns | 98.06 | 100.11 KB | 62.39 |

This is a short run with wide error margins, so compare the ratios and do not treat the times as exact.

## What the results show

**Detailed results do not need a faster path.** One core opens around 1.4 million packs per second, so a
separate low-allocation opening path is not worth building.

**Slots that share a pool share its cost.** The one-slot and seven-slot rows differ only in how many common slots share
one protected pool. Six more slots add 0.41 KB, because the reshaped pool is built once per opening.

**Protection costs about 25 times an unprotected opening**, when pools allow repeats. That is the cost of building each reshaped
pool once. Making it cheaper is an open question (ROADMAP M16).

**Drawing without replacement is the other large cost.** Seven commons that never repeat make an opening
about 15 times slower, and about 65 times slower with protection. The pool changes after every draw, so it
is rebuilt for each slot. A cached copy could deal the same card twice, which `ReshapedPoolCacheTests` and
`WithoutReplacementTests` guard against.

**The slowest case is still fast.** One core opens around 15,000 realistic, protected boosters per second.

## Updating the figures

Run these before and after any change to `DuplicateProtection`, `CardPool` construction or the selection
loop, on the same machine and the same day: Windows and .NET updates change the times too. Then replace
the table and the machine details above. Nothing in CI fails if the numbers move.
