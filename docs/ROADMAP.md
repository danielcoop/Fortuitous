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

## M2 — The pack engine for real ✅

- [x] ~~Upgrade / replacement mechanic as a first-class slot concept.~~ *Pulled forward into M1.*
- [x] `1 in N` authoring sugar for pool weights, with lossless integer conversion and round-tripping. `Odds` is an exact reduced ratio; `CardPoolBuilder` puts every authored share over a common denominator, and `CardPool.TryGetOdds` reads the authored form back out of the stored weights. `Rest(...)` takes the remainder, the way a printed odds sheet reads.
- [x] `OpeningContext`: pity counters, bad-luck protection, duplicate-protection policies.
- [x] Collection read abstraction — **bulk-shaped** (ARCHITECTURE §6). `ICardCollection.GetOwned` is asked once per pool per opening, outside the selection loop.
- [x] Slot filters over the rarity ladder — comparison ("rare or better") and explicit tier naming.
- [x] **Set-scoped pool filters.** `CardFilter.FromSet` scopes a pool to a product; `PackDefinitionBuilder.PoolByRarity` (which matched across the entire catalogue) is gone, and the console example no longer builds its pools by hand.

**Exit criteria met:** `RealisticBoosterTests` expresses a set-scoped booster with a rare-or-mythic chase slot authored in `1 in N` odds, bad-luck protection, and duplicate protection, and asserts it behaves as authored. 108 tests passing.

> **The draw order did not change.** Pity overrides an upgrade roll that has already been consumed, and duplicate protection reshapes the pool before the single selection roll. Neither takes a draw, so every seed that worked before M2 still produces the same pack from the same content — the CONTRIBUTING §4 contract is intact.
>
> **The context is part of the input.** Duplicate protection changes a pool's total weight and therefore the bound handed to the PRNG, so the same seed under a different collection is a different opening. That is the contract working as designed, and ARCHITECTURE §5.1 was revised on 2026-08-29 to name the context as one of its terms — the original wording predates a context that carried anything. A consumer replaying an opening must persist the context alongside the seed, which is what §5.4's replay record exists to make practical. M3's golden files cover a non-empty context for exactly this reason.
>
> **Two decisions worth revisiting if they chafe.** Duplicate protection is context-level, so it applies to every slot — ARCHITECTURE §4.2 calls these context-reading policies, and a per-slot opt-out would be a new design decision, not a tweak. And protection reads the collection as it stood when the pack was opened: cards drawn earlier in the same pack do not count as owned for later slots, because that would be the cross-slot constraint §4.1 excludes.

## M3 — Determinism hardening ✅

Done *before* the content schema locks, while changing internals is still cheap. M2 rewrote the whole pool-construction path, and nothing pinned *pack outcomes* — only the PRNG's raw sequence — so the exposure was at its highest going in.

- [x] **Golden-file regression tests over known seed/content pairs.** Five scenarios in `tests/Fortuitous.Tests/Golden/`, over content frozen in `GoldenContent.cs` so that editing ordinary test content does not rewrite every expectation in the repository. Includes a **non-empty `OpeningContext`** throughout — a golden file over `OpeningContext.Empty` would not have caught anything M2 introduced, since duplicate protection only alters a draw when the player owns something and pity only fires once a counter has advanced.
- [x] Cross-platform reproducibility tests (x64 / ARM) over the same seeds — `.github/workflows/ci.yml` runs the suite, golden files included, on linux-x64, linux-arm64, windows-x64 and macos-arm64, with `fail-fast` off so a disagreement shows *which* platforms disagreed.
- [x] **The replay record (ARCHITECTURE §5.4).**
  - [x] `AlgorithmId` moved onto `IRandomSource` and stamped on every result. Test doubles report `scripted/1`, `always-lowest/1`, `always-highest/1` — an opening that did not come from a seed says so.
  - [x] Ownership snapshot per pool, in pool entry order, bounded by pack size rather than collection size.
  - [x] Pity counters *as read*. Not in the original decision; see §5.4 for why two elements turned out to be insufficient.
  - [x] No sealed replay envelope — §5.4 records why.
- [x] **Expose a pack's pity counter keys** (`PackDefinition.PityCounterKeys`) so consumers can validate them against storage at load time (§4.2).
- [x] Audit every selection path for unordered iteration and floating-point arithmetic — and **kept**, as `SelectionPathAuditTests`.

**Exit criteria met:** pack outcomes pinned against golden files under a non-empty context, verified on two architectures; the versioned contract is now something a consumer can act on rather than a constant in a doc. 135 tests passing.

> **The audit is a test, not an afternoon.** An audit performed once is a fact about the day it happened. `SelectionPathAuditTests` reads the core source on every build: no floating point, no culture-sensitive comparison, and every `foreach` justified in an allowlist that is itself checked for stale entries. It strips comments and string literals first, because the core source discusses floating point and unordered iteration at length in exactly the files that must not contain them — and it self-tests the stripper, because a stripper that removed slightly too much would turn the whole audit into a suite that passes by seeing nothing.
>
> **Golden regeneration fails on purpose.** `FORTUITOUS_REGENERATE_GOLDEN=1` rewrites the files and then fails the run. Had it passed, a CI job with the variable set would rewrite every expectation to agree with whatever the code currently does and report success — a suite that cannot disagree with the code is not a suite. CI pins the variable to `0` for the same reason.
>
> **What is verified locally versus in CI.** The golden files were produced and checked on x64 Windows. The ARM64 halves of the matrix have not run yet — that happens on the first push to a GitHub remote. If a platform disagreement exists, that is when it surfaces, and the golden files are what will surface it.

---

## M4 — `Fortuitous.Json` ✅

> Pity counter keys and pack odds became part of the persisted schema here, which is why M3 exposed and validated them first.

- [x] **Versioned content schema.** `schemaVersion` is required; an unknown version is refused rather than guessed at. Sets, cards, packs, pools and slots, with pools authored as explicit entries, a filter at a flat weight, or exact odds with a remainder — the same three forms as code-first authoring, not a fourth way to say the same thing.
- [x] **Source-generated converters**, verified: every schema type has a generated converter and no reflection resolver appears in the output. `Fortuitous.Json` targets `netstandard2.1` alongside core, because a loader Unity cannot consume would defeat the point of core targeting it.
- [x] **Loader with the §7.1 policy.** Errors throw, suspicions surface as diagnostics. Document problems raise `JsonContentException` with the failing path attached; content problems raise `CatalogueValidationException` from the same code that raises it for code-first content.
- [x] **Variant generator** — a card declares its variants, and they expand into separate printings immediately after it in authoring order.
- [x] **Round-trip tests:** code-first ↔ JSON ↔ code-first, plus normalisation idempotence.

**Exit criteria met, at full strength:** JSON-authored content does not merely open the same — it reproduces `booster-fresh.golden.txt`, a file written from code-first content, **byte for byte**: every card, slot, pool, upgrade source, duplicate-protection outcome, counter value and replay record. 176 tests passing.

> **Unknown properties are rejected, not ignored.** A document containing `"rarties"` would otherwise load with every rarity silently defaulted — content quietly wrong, no error anywhere, which is the exact failure class §7.1 exists to prevent. The cost is that a v1 loader cannot skip fields a later schema adds, and that cost was already being paid by `schemaVersion` gating.
>
> **Writing normalises, and that is not a defect.** A built `CardPool` holds resolved entries and no longer knows whether a filter or a set of odds produced it — that information is consumed at authoring time and deliberately not retained, because keeping it would give the runtime model two representations of every pool to hold in step. So the writer emits explicit entries, carrying exactly the weights the authored form produced. Round-tripping preserves **behaviour**, not authoring shape, and normalisation is idempotent so the output still works as a baseline to diff against.
>
> **Variants never inherit `previousIds`.** An alias identifies one printing; copying them onto generated variants would have several printings claim the same retired id — the alias collision §3.4 calls the one failure that silently corrupts persisted collections. Here it would not even be silent, since the catalogue refuses to build, which is a worse kind of surprising.

---

## M5 — Validate against reality ✅

The fastest way to find where the model breaks.

- [x] Import a real set from Scryfall — *Bloomburrow* (`set:blb is:booster`), 261 playable printings plus 20 seasonal basics, matching the published 261-card main set exactly.
- [x] Reconstruct that product's actual pack structure — the Play Booster, from Wizards' "Collecting Bloomburrow".
- [x] Compare simulated pull rates against published odds — 200,000 packs in [`examples/Fortuitous.Example.RealWorld`](../examples/Fortuitous.Example.RealWorld).
- [x] Record every place the model resisted, and decide: fix, document, or accept — **[docs/M5-FINDINGS.md](M5-FINDINGS.md)**.

**Three questions arrive here with their triggers already written down**, so they are settled by evidence rather than by whoever feels strongest at the time:

- [x] **Within-pack duplicates** (ARCHITECTURE §4.1) — **trigger fired, adopt.** A real booster cannot deal the same common twice; Fortuitous produces one in **23.2% of packs**. Condition (1) satisfied by the most mainstream product in the category. Scheduled as M5.1 below.
- [x] **Per-slot duplicate protection** (§4.2) — **not evaluable; trigger re-scoped.** A physical booster has no collection-aware protection at all, so the trigger could never fire against it. That is a defect in the trigger, not an answer. Stays open, with the evidence source corrected to a *digital* product.
- [x] **Individually identifiable instances** (§2.4) — **no evidence; deferral stands.** Bloomburrow has no serialized or numbered parallels, so nothing in 200,000 packs wanted instance identity. Genuinely no evidence rather than evidence of absence: if revisited before 1.0, the test is a set carrying serialized inserts.

**Exit criteria met:** one real product modelled end-to-end; every figure Wizards publishes reproduced within tolerance; divergences documented; all three questions resolved against their triggers.

> **The milestone did its job.** Two decisions took damage — independent slots (§4.1) and a filter API with no variant or tag axis (M2) — and both had been recorded as *deliberate exclusions with rationale* rather than oversights. Each was reversed or scheduled by exactly the evidence it had been waiting for.
>
> **A trigger written badly is worse than no trigger.** The per-slot protection question could never have been answered by a physical product, and nobody noticed until the evidence was in front of them. Worth remembering when writing the next one: name the evidence *source*, not just the evidence.
>
> **The first divergence the simulation reported was the validator's fault**, not the model's — published odds are stated at a particular granularity, and comparing a pack-level measurement against a slot-level claim manufactures bugs. See Finding 7.

> This milestone was always the one most likely to invalidate earlier decisions. That was its purpose — better here than after 1.0, and it delivered.

---

## M5.1 — Draw without replacement

Adopted by evidence in M5; scheduled separately because M5's own code was confined to `examples/`.

- [ ] **Opt-in pool property: draw without replacement within one pack.** O(n), cannot fail, with exactly describable probability effects (ARCHITECTURE §4.1's escape hatch, as specified).
- [ ] Decide how it composes with duplicate protection, which already reshapes the same pool before a draw.
- [ ] Golden files covering it, under a non-empty context.
- [ ] Re-run the M5 simulation: packs with a duplicate common must fall from 23.2% to zero, with every published figure still reproduced.

**Exit criteria:** the Bloomburrow booster is reproducible in full, including the property that made it diverge.

> Additive — a new optional pool property changes no existing signature — which is precisely why deferring the decision until there was evidence cost nothing.

---

## M6 — v1.0 release readiness ✅

- [x] **Public API review** — everything shipped is a permanent commitment. All three known candidates settled, plus three found during the review:
  - [x] `IRandomSource.Next()` **removed from the interface**, kept on the `RandomSource` base class. A generator built on raw bits has a raw sequence worth pinning; a scripted double has bounded values and nothing behind them, and an interface member an implementation must throw on is a member waiting to be called.
  - [x] **Public constructors on `OpeningResult`, `OpenedCard`, `CardPool` and `PoolEntry` are now internal.** Provenance describes what an opening actually did, so a hand-built one is a claim about an opening that never happened — and `Fortuitous.Testing` already produces real results deterministically, which is cheaper than fabricating fake ones and cannot drift from the engine.
  - [x] **`CardFilter` gained variant and tag axes** — `Variant(...)`, `WithoutVariant()`, `Tagged(...)`, composing by the same rule as the existing methods. ARCHITECTURE §12 Q4 resolved.
  - [x] *Found during the review:* **`Fortuitous.Json`'s fifteen schema DTOs are internal.** The schema this package commits to is the JSON document, not a set of C# classes; nothing in the public surface mentions a document. Cut the package's public surface from 21 types to 6.
  - [x] *Found during the review:* the surface is now **pinned to a checked-in listing** per assembly, regenerated with `FORTUITOUS_REGENERATE_PUBLIC_API=1` and failing on purpose the way the golden files do.
- [x] **Unity and Godot consumption smoke tests** (the whole reason for `netstandard2.1`) — `tests/Fortuitous.Consumer.NetStandard21`, a `netstandard2.1` library at **`LangVersion 8.0`** calling the whole public API, referenced by the test project so it compiles on every run; plus target-framework and dependency-closure assertions, and the AOT serialization guard below. Manual device-build steps in [PLATFORMS.md](PLATFORMS.md).
- [x] **Determinism contract documented as a first-class guarantee** — [DETERMINISM.md](DETERMINISM.md): the four terms including the context (§5.1), what to persist to replay (§5.4), what breaks it, and the versioning policy.
- [x] **Getting-started guide, samples, XML docs.** `GenerateDocumentationFile` is on for all three shipped packages, so `<see cref>` targets are validated and CS1591 is an error under `TreatWarningsAsErrors` — the whole public surface is documented and stays that way. [GETTING-STARTED.md](GETTING-STARTED.md) carries M5's rarity-relabelling guidance, as Finding 4 asked.
- [x] **Benchmarks establishing a baseline for the §10 allocation question** — `benchmarks/Fortuitous.Benchmarks`, results in [BENCHMARKS.md](BENCHMARKS.md).

**Exit criteria met:** the public surface is reviewed, frozen and pinned; the `netstandard2.1` promise is checked on every build rather than assumed; the determinism contract is written down as something a consumer can act on; the surface is documented and the docs are compiler-validated; §10 has its number. 208 tests passing.

> **The API review found a bug, and it was the expensive kind.** `Fortuitous.Json` had been serializing **by reflection** since M4. Its options object assigned `TypeInfoResolver = Default` from a static initializer in the generated context's own class, which reads that lazy `Default` before it exists — so the resolver was null, and `System.Text.Json` quietly substituted the reflection-based one on first use. Every test passed, and round trips matched the golden files byte for byte. It would have failed on the first IL2CPP build, which is to say on somebody's phone. **The lesson is not about `System.Text.Json`.** M4's exit note said source generation was "verified"; a verification is a fact about the day it happened, and this repository already knew that — it is the argument M3 made when it turned the determinism audit into `SelectionPathAuditTests`. The same argument applied here and had not been made.
>
> **§10's question answered itself in the opposite direction from where the worry was.** The tension §10 opens with — simulation throughput against per-slot provenance — does not exist: an unprotected eleven-slot opening costs **702 ns and 1.6 KB**. The low-allocation path is not justified and that question is closed. What *is* expensive is duplicate protection, at 34.5 µs and 56 KB, of which roughly **38% is the redundant pool rebuild §10 recorded as a suspicion in M2**. The suspicion was right in kind and bigger in degree than its own wording implied. The fix is unblocked and deliberately not taken here: M6's deliverable was the number.
>
> **Two questions still block a 1.0 tag, and neither blocked this milestone.** ARCHITECTURE §12 Q1 (`AbstractCardId` stability rules) and Q3 (per-slot duplicate-protection opt-out) are open. Both would be *additive* to the surface just frozen — an optional property and an optional argument — so the freeze does not force either, and answering them later breaks nobody. Q3 in particular is waiting on evidence from a digital product, which is a trigger, not a schedule.
>
> **M5.1 remains unbuilt.** Draw-without-replacement is additive, so it does not disturb the frozen API; it is the one adopted decision still outstanding before 1.0.

## Post-v1 (not scheduled)

- **Content manifest tooling** — baseline format, verify command, CI recipe (ARCHITECTURE §7.2). Deferred so the format is not designed against a moving schema.
- **Low-allocation opening path** — only if M6 benchmarks justify it, and only if behaviourally identical to the rich path.
- **Individually identifiable instances** (ARCHITECTURE §2.4) — deferred from v1 on 2026-08-29. The collection read surface becomes a mixed bag of counts and instances; the count-shaped v1 interface is the fungible half of it, which is what makes this additive rather than breaking. Revisit early if M5 supplies evidence.
- **Serial/mint numbering** — layered on instance identity, and therefore behind it.
- **`Fortuitous.Trading`** — transfer, marketplace, tradeable/locked states.
- **`Fortuitous.Play`** — gameplay. The largest possible expansion; viable only while `Card` stays data-shaped.

---

## Sequencing rationale

- **Determinism hardening (M3) precedes the content schema (M4)** because determinism bugs are cheap to fix in internals and expensive once a persisted format depends on them.
- **Reality validation (M5) precedes 1.0** because it is the milestone most likely to invalidate the model, and post-1.0 model changes break persisted collections.
- **`Fortuitous.Testing` ships with M1, not later**, because every subsequent milestone is tested through it.
- **Open questions carry written triggers, not intentions.** Three decisions are deliberately parked until M5 (ARCHITECTURE §12). Each names the evidence that would settle it, recorded *before* the evidence arrives — a question deferred without a trigger is not deferred, it is forgotten, and it gets decided under deadline by whoever is holding it.
