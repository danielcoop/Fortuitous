# Roadmap

The engine is complete and the public API is frozen. The version is `1.0.0-rc.4`; `rc.1` was published on
2026-12-30. Two things are left before `1.0.0`: the generator check in M9.1, and M10.

Decisions and their reasons are in [ARCHITECTURE.md](ARCHITECTURE.md). What each release changed is in
the [changelog](../CHANGELOG.md).

| | Milestone | Status |
|---|---|---|
| M0 | Scaffold and blockers | ✅ Done |
| M1 | First working pack opening | ✅ Done |
| M2 | Full pack engine: odds, pity, duplicate protection | ✅ Done |
| M3 | Determinism hardening | ✅ Done |
| M4 | `Fortuitous.Json` | ✅ Done |
| M5 | Validation against a real product ([results](REAL-PRODUCT-VALIDATION.md)) | ✅ Done |
| M5.1 | Draw without replacement | ✅ Done |
| M6 | API review and freeze | ✅ Done |
| M7 | Reshape each pool once per opening ([benchmarks](BENCHMARKS.md)) | ✅ Done |
| M8 | Release preparation, and publishing `rc.1` | ✅ Done |
| M9 | Last breaking changes before `1.0.0` | ✅ Done |
| M9.1 | Strongly typed authoring | 🚧 Built; the generator has not been run in Unity |
| M10 | Tag `1.0.0` | ⬜ To do |
| M11 | Multi-tier upgrade slots | ✅ Done |
| M12 | Print runs: cards limited to so many copies | ✅ Done |
| M13 | Content manifest tooling | ⏸ Waiting |
| M14 | `Fortuitous.Storage` | ✅ Done |
| M15 | Verifiable openings | ⏸ Blocked on M13 |
| M16 | Cheaper pool reshaping | ⏸ Waiting on a measurement |
| M17 | `Fortuitous.Minting` | ✅ Done |
| M18 | `Fortuitous.Trading` | ⏸ Waiting on somebody asking |
| M19 | `Fortuitous.Play` | ⏸ Not scheduled |
| M20 | `Fortuitous.Economy` | ✅ Done |

Milestone numbers never change, because the code and the other docs refer to them.

## Before 1.0.0

### M9.1 — Strongly typed authoring

- [ ] Load the generator in a Unity editor ([CONSTANTS.md](CONSTANTS.md))

### M10 — Tag `1.0.0`

- [x] A Unity IL2CPP build. Passed 2026-12-14 with Unity 6000.7.0f1, stripping High, Windows x64. It has
      not been run on a phone ([PLATFORMS.md](PLATFORMS.md))
- [ ] One project outside this repository using the library
- [ ] CI green on the commit that is tagged
- [ ] Tag `1.0.0` and clear `VersionSuffix`

Godot is supported by target but not verified, and does not hold up `1.0.0` (ARCHITECTURE §9).

## Later

### M13 — Content manifest tooling

Compare two versions of a game's content and report undeclared changes, such as ids that were regenerated
without recording the old ones. `OpeningContext.WithContentId` already records which content an opening
used. Fingerprint scope is still undecided (ARCHITECTURE §12).

### M15 — Verifiable openings

Publish a hash of the seed before an opening and reveal the seed afterwards, so that anyone can check the
result. Needs M13's content hash, and an agreed format for saving a replay record.

### M16 — Cheaper pool reshaping

An opening with duplicate protection costs about 25 times one without, which is the cost of building
each reshaped pool once. Pools without replacement cost more, because they are rebuilt for each slot. Waiting on a measurement that shows it matters.

### M18 — `Fortuitous.Trading`

Moving copies between players, a marketplace, and locked copies. It would be a package, because core does
not own changes to a collection. If ownership ever lives on a blockchain, the engine must still be handed a
fixed snapshot: a live answer can change during an opening and break replay.

### M19 — `Fortuitous.Play`

Gameplay. Possible only while a card stays plain data, which is worth protecting whether or not this is
ever built.

## Decided against for now

- **Turning duplicate protection off for one slot.** Protection describes the player, not the pack. It could
  be added later without breaking anyone, if a product needs it (ARCHITECTURE §4.2).
- **A faster opening path with less detail.** An ordinary opening takes about 690 ns and 1.6 KB, so there is
  nothing to gain ([BENCHMARKS.md](BENCHMARKS.md)).
