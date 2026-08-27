# Fortuitous — Development Roadmap

Companion to [ARCHITECTURE.md](ARCHITECTURE.md). Milestones are ordered by dependency, not by calendar.

---

## M0 — Resolve blockers and correct the scaffold ✅

- [x] **Retarget core to `netstandard2.1`** (was `net10.0`, which excludes Unity and Godot — see ARCHITECTURE §9).
- [x] Add `IsExternalInit` polyfill so `init` accessors and `record` types compile. *(Present but currently unexercised — nothing uses `init` yet. Kept so the first `init` property does not produce a baffling error.)*
- [x] Choose and specify the **PRNG algorithm** — xoshiro256\*\* seeded via SplitMix64, published as `Xoshiro256StarStar.AlgorithmId` = `xoshiro256**/1`.
- [x] Verify `System.Text.Json` source-generator support against a `netstandard2.1` target. **Works, but only with `LangVersion` ≥ 9** — `netstandard2.1` defaults to C# 8 and the generator fails with `SYSLIB1221`. Recorded in ARCHITECTURE §9.
- [x] Write the **determinism discipline** into contributor docs — see [CONTRIBUTING.md](../CONTRIBUTING.md).
- [x] First commit.

**Exit criteria:** no open question blocks the core model; core builds on `netstandard2.1`.

> Both former blockers — **card id aliases** (ARCHITECTURE §3.4) and **rarity ordering** (§2.5) — are now resolved and fold into M1 below.

---

## M1 — Walking skeleton ✅

**Goal:** define a set, open a pack, assert the result. End-to-end, thinnest possible path.

- [x] `CardId`, `SetId` value types — ordinal comparison, validation hook. *(Also `AbstractCardId`, `Rarity`, `VariantDescriptor`.)*
- [x] `CardDefinition` — identity, name, set, rarity label, variant descriptor, optional `AbstractCardId`, tags, `previousIds`.
- [x] `SetDefinition` and an in-memory catalogue with stable ordering.
- [x] **Alias resolution**: silent fallback on lookup, explicit `Resolve` reporting redirection, and load-time collision validation (the id-reuse check — ARCHITECTURE §3.4).
- [x] **Rarity ladder**: catalogue-declared ordering, unranked side tiers, comparison filters that never match unranked tiers.
- [x] `IRandomSource` + `RandomSource` + `Xoshiro256StarStar`.
- [x] Minimal pack model: slots, pools, integer weights.
- [x] `Open(packDefinition, context, rng) → OpeningResult` with per-slot provenance.
- [x] Code-first builder covering the above.
- [x] `Fortuitous.Testing`: scripted RNG + provenance assertions.

**Exit criteria met:** tests define a small set, open a pack, and assert exact contents from a fixed seed. 47 tests passing.

> **Pulled forward from M2: the upgrade/replacement mechanic.** `SlotUpgrade` is implemented, because provenance cannot be meaningfully tested without a mechanic that changes which pool a slot draws from. Everything else in M2 remains unbuilt.
>
> **`OpeningContext` exists but is empty.** ARCHITECTURE §4.2 fixes the three-argument signature, so the parameter is real; the policies that read it arrive with M2.

---

## M2 — The pack engine for real

- [x] ~~Upgrade / replacement mechanic as a first-class slot concept.~~ *Pulled forward into M1.*
- [ ] `1 in N` authoring sugar for pool weights, with lossless integer conversion and round-tripping. *(`SlotUpgrade` already takes an exact integer ratio; this item is about pool weight authoring.)*
- [ ] `OpeningContext`: pity counters, bad-luck protection, duplicate-protection policies.
- [ ] Collection read abstraction — **bulk-shaped** (ARCHITECTURE §6).
- [ ] Slot filters over the rarity ladder — comparison ("rare or better") and explicit tier naming.
- [ ] **Set-scoped pool filters.** `PackDefinitionBuilder.PoolByRarity` currently matches rarity across the *entire catalogue*, so with more than one set loaded a pack draws cards from every set. Invisible with the single-set test content; surfaced immediately by the console example, which builds its pools by hand to work around it. A pack belongs to a product, so pools should be scopeable to a set.

**Exit criteria:** a realistic booster pack (rare-or-mythic slot, pity rule, duplicate protection) is expressible and tested.

---

## M3 — Determinism hardening

Do this *before* the content schema locks, while changing internals is still cheap.

- [ ] Cross-platform reproducibility tests (x64 / ARM) over the same seeds.
- [ ] Algorithm versioning, and version stamping on persisted seeds.
- [ ] Audit every selection path for unordered iteration and floating-point arithmetic.
- [ ] Golden-file regression tests over known seed/content pairs.

**Exit criteria:** identical results across platforms, with a documented and versioned contract.

---

## M4 — `Fortuitous.Json`

- [ ] Versioned content schema.
- [ ] Source-generated converters (AOT/IL2CPP-safe — no reflection path).
- [ ] Loader with the §7.1 validation policy: errors throw, suspicions warn.
- [ ] Variant generator (authoring-time definition expansion).
- [ ] Round-trip tests: code-first content ↔ JSON ↔ code-first.

**Exit criteria:** content authored in JSON produces byte-identical openings to the equivalent code-first content.

---

## M5 — Validate against reality

The fastest way to find where the model breaks.

- [ ] Import a real set from Scryfall and/or the Pokémon TCG API.
- [ ] Reconstruct that product's actual pack structure.
- [ ] Compare simulated pull rates against published odds.
- [ ] Record every place the model resisted, and decide: fix, document, or accept.

**Exit criteria:** at least one real product modelled end-to-end, with divergences documented.

> This milestone is the most likely to invalidate earlier decisions. That is its purpose — better here than after 1.0.

---

## M6 — v1.0 release readiness

- [ ] Public API review — everything shipped is a permanent commitment.
- [ ] Unity and Godot consumption smoke tests (the whole reason for `netstandard2.1`).
- [ ] Determinism contract documented as a first-class guarantee.
- [ ] Getting-started guide, samples, XML docs.
- [ ] Benchmarks establishing a baseline for the §10 allocation question.

---

## Post-v1 (not scheduled)

- **Content manifest tooling** — baseline format, verify command, CI recipe (ARCHITECTURE §7.2). Deferred so the format is not designed against a moving schema.
- **Low-allocation opening path** — only if M6 benchmarks justify it, and only if behaviourally identical to the rich path.
- **Serial/mint numbering** — layered on instance identity.
- **`Fortuitous.Trading`** — transfer, marketplace, tradeable/locked states.
- **`Fortuitous.Play`** — gameplay. The largest possible expansion; viable only while `Card` stays data-shaped.

---

## Sequencing rationale

- **Determinism hardening (M3) precedes the content schema (M4)** because determinism bugs are cheap to fix in internals and expensive once a persisted format depends on them.
- **Reality validation (M5) precedes 1.0** because it is the milestone most likely to invalidate the model, and post-1.0 model changes break persisted collections.
- **`Fortuitous.Testing` ships with M1, not later**, because every subsequent milestone is tested through it.
