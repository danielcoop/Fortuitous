# Milestone notes — what happened, and why it went that way

**This is history, not a plan.** [ROADMAP.md](ROADMAP.md) is the plan: what is done, what is not,
and what is next. This file is where the reasoning behind each milestone was written down as it
happened, and it is kept because most of it cannot be reconstructed from the code — why a trigger
was written the way it was, why a forecast under-predicted, why an exclusion held.

Three rules for reading it:

- **Where this file and ROADMAP.md disagree, ROADMAP.md is right.** This one is not maintained
  against the current state; it records what was true when it was written.
- **Its checklists are frozen.** They are the checklists as they stood on 2026-08-31, kept so each
  retrospective still has the items it refers to. The live ones are in ROADMAP.md.
- **Binding decisions live in [ARCHITECTURE.md](ARCHITECTURE.md) §13**, not here. If a decision
  matters going forward it is recorded there and in place; this file explains the road that led to
  it.

Milestone numbers (M0–M10) are unchanged and are referenced from source comments, so they mean the
same thing in both files. The section formerly called "Post-1.0, in priority order" became
milestones M11 onward — see ROADMAP.md.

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
- [x] `Fortuitous.Scenarios`: scripted RNG + provenance assertions.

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
- [x] Compare simulated pull rates against published odds — 200,000 packs in [`examples/10-real-product-validation`](../examples/10-real-product-validation).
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

## M5.1 — Draw without replacement ✅

Adopted by evidence in M5; scheduled separately because M5's own code was confined to `examples/`.

- [x] **Opt-in pool property: draw without replacement within one pack.** `CardPool.DrawsWithoutReplacement`, via `CardPoolBuilder.WithoutReplacement()` or `"withoutReplacement": true`. O(n), and it now literally cannot fail — a pack with more slots reaching a pool than the pool has entries is refused when it is built, which is the content-only fact §7.1 says to report at load time. A runtime fallback was the alternative and was rejected: it would have needed a new provenance value, permanent once shipped, to avoid being silently wrong.
- [x] **Composition with duplicate protection decided:** removal first, then protection, then the one roll. The two commute arithmetically — removal filters entries, protection scales them, both per entry — but the order decides what protection *reports*. "Exhausted" should mean "everything still available is a duplicate", which is only the right question once the unavailable ones are gone.
- [x] **Golden file under a non-empty context** — `booster-without-replacement`, carrying owned cards and a standing pity counter, over content identical to `booster-fresh` in every respect but this one.
- [x] **M5 simulation re-run: 23.197% → 0.000%**, with every published figure still reproduced.

**Exit criteria met:** the Bloomburrow booster is reproducible in full, including the property that made it diverge. 221 tests passing.

> **The draw order did not move, and that was the whole design constraint.** Removal happens *before* the single selection roll, exactly as duplicate protection's reweighting does. The obvious implementation — draw, notice a repeat, draw again — is the rejection sampling §4.1 excludes: it consumes a variable number of values, shifts every later draw in the sequence, and skews the weights the author wrote down. Reshaping instead keeps the mechanic free, and the remaining odds are the authored ones renormalised over what is left.
>
> **Opt-in is what let this land after the API freeze.** Turning the property on changes the bound handed to the generator, so it changes results for every seed drawing from that pool — but leaving it off changes nothing. All five pre-existing golden files came through byte-identical, and the public API grew by exactly two members with nothing removed. That is what "additive" was claimed to mean in M5, checked rather than asserted.
>
> **M7 now has something real to compose against.** The reason for this ordering was that M7's cache must not serve a stale pool to a slot drawing from a pool that changes after every draw. That pool now exists, so M7 verifies the interaction instead of anticipating it.

> Additive — a new optional pool property changes no existing signature — which is precisely why deferring the decision until there was evidence cost nothing.
>
> **Stays a feature milestone.** The reshaping path it composes with is also the one M7 makes faster, and doing both here would mix a behaviour change with a performance change in the files where the golden files are the only thing telling them apart. M7 follows for that reason.

---

## M6 — v1.0 release readiness ✅

- [x] **Public API review** — everything shipped is a permanent commitment. All three known candidates settled, plus three found during the review:
  - [x] `IRandomSource.Next()` **removed from the interface**, kept on the `RandomSource` base class. A generator built on raw bits has a raw sequence worth pinning; a scripted double has bounded values and nothing behind them, and an interface member an implementation must throw on is a member waiting to be called.
  - [x] **Public constructors on `OpeningResult`, `OpenedCard`, `CardPool` and `PoolEntry` are now internal.** Provenance describes what an opening actually did, so a hand-built one is a claim about an opening that never happened — and `Fortuitous.Scenarios` already produces real results deterministically, which is cheaper than fabricating fake ones and cannot drift from the engine.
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
> **One question still blocks a 1.0 tag.** ARCHITECTURE §12 Q1 (`AbstractCardId` stability rules) is open, and is scheduled as M8. It would be *additive* to the surface just frozen — an optional property — so the freeze does not force it, and answering it later breaks nobody. Q3 (per-slot duplicate protection) was settled immediately after this milestone, by argument rather than by evidence: see §4.2, and M8's note on why a third deferral was the wrong answer.
>
> **M5.1 remains unbuilt.** Draw-without-replacement is additive, so it does not disturb the frozen API; it is the one adopted decision still outstanding before 1.0.

## M7 — Pay off the redundant rebuild ✅

M6 measured what §10 had recorded as a suspicion since M2. The number came back larger than the wording implied, so this is scheduled rather than left to the post-v1 pile.

- [x] **Cached the reshaped pool per pool, within one opening.** Duplicate protection was rebuilding an identical reshaped pool once per protected slot, from an ownership snapshot it had already taken — so seven common slots sharing a pool reshaped it seven times. `PackOpener` now builds it once and hands the same pool, and the same `DuplicateProtectionOutcome`, to every later slot drawing from that pool.
- [x] **Decided the cache's relationship with M5.1's without-replacement pools** — the one place these two milestones genuinely interact. They are not the same shape of work: duplicate protection reshapes a pool **once per opening** and is therefore cacheable, while draw-without-replacement changes the pool **after every draw** and inherently is not. A cache that failed to tell them apart would serve a stale pool to the second slot drawing from a without-replacement pool — a correctness bug wearing a performance change's clothes. **Decision: they are excluded from the cache entirely**, on `CardPool.DrawsWithoutReplacement` — a property of the pool, so it cannot drift from slot to slot the way a per-call flag could.
- [x] **Golden files did not move.** That is the acceptance test, not a side effect: the cache hands back the same pool the code already builds, so behaviour is identical by construction, and a diff in the golden files means it was not.
- [x] Re-ran the benchmarks and updated [BENCHMARKS.md](BENCHMARKS.md) with a fresh dated section beside the M6 one, rather than editing the old figures in place. The ~38% of time and ~36% of allocation is recovered and then some: **58% and 49%**, for the reason below.

**Exit criteria met:** a protected opening costs **14.5 µs and 28.7 KB against 34.5 µs and 56.5 KB** — 58% of the time and 49% of the allocation recovered; every golden file is byte-identical and the public API listing is unchanged; BENCHMARKS.md carries both runs with their machine headers. 228 tests passing.

> **It recovered more than the 38% forecast, and the reason is about the instrument rather than the fix.** M6 isolated the redundancy by varying the *common* slots and holding the rest of the pack fixed — so the three uncommon slots, sharing the largest pool in the pack, rebuilt it three times in **both** of its rows and cancelled out of the subtraction. The cache does not care which pool a slot shares. Working the allocation through from M6's own per-rebuild figures predicts ~27.8 KB; the measurement came back at 28.71 KB, which is the sort of agreement that makes a performance claim checkable rather than merely reported.
>
> **The one-versus-seven benchmark now reads flat** — 55 ns and 0.42 KB apart, six ordinary draws and their provenance. That pair of rows existed to show a slope; that it no longer shows one is the result.
>
> **Behaviour-neutrality was tested, not asserted.** The golden files are the acceptance test and none moved, but they cannot isolate *why*. `ReshapedPoolCacheTests` can: because the cache is keyed by pool identity, a pack whose slots each hold an equal-but-distinct pool object misses it on every slot and therefore still runs the pre-M7 code path — so opening both packs on one seed compares the new behaviour against the old one directly. Both duplicate-protection policies are run through it over 250 seeds.
>
> **The without-replacement exclusion was verified by breaking it.** Routing those pools through the cache makes three tests fail — two new ones and M5.1's own `Removal_precedes_duplicate_protection` — with exactly the symptom predicted above: the second slot draws the card the first slot took. A guard that has never been seen to fire is a guard nobody has checked.
>
> **What M7 did not do.** Protection still costs 21× an unprotected opening, because reshaping an 81-entry pool is genuinely expensive — it is now simply done once instead of ten times. Making the reshape itself cheaper is a separate question with no measurement behind it yet, and §10's posture says that is where it stays until there is one.

> **Why this is its own milestone rather than a line item in M5.1.** Both touch pool reshaping and both are guarded by the same golden files. Landing them together means that if a golden file moves, the two candidate explanations are "the new pool property changed a draw, as intended" and "the cache is wrong" — and telling those apart afterwards is far harder than not mixing them in the first place.
>
> **Why it is pre-1.0 at all, given it changes no API.** It does not have to be. It is here because the alternative is that every 1.0 consumer running duplicate protection pays 38% for work already done, and the fix is small, measured, and provably behaviour-neutral. Shipping it as a later patch would mean fixing it for people who had already sized their infrastructure against the slower number.

---

## M8 — Tag 1.0 — prepared, unpublished

The release itself. Everything before this made the library correct; this makes it something a person can depend on by name.

### Settle the last open question

- [x] **`AbstractCardId` stability rules** — **resolved as an explicit non-guarantee plus a `CaseOnlyAbstractCardCollision` diagnostic**, no alias machinery. Aliases protect `CardId` because it is the key a collection is stored under; an abstract card id is never that key, and core carries it without ever consulting it. Adds no public API. Full reasoning in ARCHITECTURE §12. *(Original framing: ARCHITECTURE §12 Q1)* — the only question still marked as blocking v1. Aliases (`previousIds`) protect `CardId` because id reuse silently corrupts a persisted *collection*; abstract ids carry no such protection today. The question is whether they need the same alias machinery, a load-time diagnostic like the case-collision warning, or an explicit documented non-guarantee. Whichever it turns out to be, it is **additive** to the frozen surface — so this is a decision to make and record, not a redesign.

### Packaging

- [x] **Package metadata** for all three shipped packages: `PackageId`, a description written for a NuGet listing rather than for a csproj, tags, project and repository URLs, and the repository README carried inside each package. Verified by opening the `.nupkg`.
- [x] **Source Link and deterministic builds.** In-box since the .NET 8 SDK, so no package reference: `PublishRepositoryUrl` and `EmbedUntrackedSources` are set, and `ContinuousIntegrationBuild` is conditioned on CI so ordinary local debugging still steps into local source. `EmbedUntrackedSources` matters more here than usual — the `System.Text.Json` source-generated context is not in git, and is exactly the code somebody debugging an AOT failure needs to see.
- [x] **Symbol packages** (`.snupkg`) alongside, one per package, each carrying its `.pdb`.
- [x] Confirmed the XML documentation files land in the `.nupkg` — `lib/netstandard2.1/<name>.xml` is present in all three. `GenerateDocumentationFile` has produced them since M6, which is not the same as shipping them, so this was checked by reading the archive rather than by inference.
- [ ] **Publish.** Tag, build, push. **Deliberately not done** — this is the one step that leaves the machine and cannot be undone, so it is the owner's to run. [RELEASING.md](RELEASING.md) carries the sequence.

### Versioning policy, written down before it is needed

- [x] **SemVer, and the one thing SemVer has no vocabulary for** — [VERSIONING.md](VERSIONING.md), with a table mapping every kind of change this library can make onto a version component. A bump to `Xoshiro256StarStar.AlgorithmId` breaks no compilation and changes no signature, so nothing about it is a SemVer major — and yet **every seed a consumer has persisted stops reproducing its opening**. That is more disruptive than most breaking API changes, and the version number cannot express it. The policy has to say what Fortuitous does instead: at minimum, an algorithm change is a major version regardless of what SemVer would permit, and the changelog says so in its first line.
- [x] **What the approved API listing means for a release.** `tests/Fortuitous.Tests/PublicApi/*.approved.txt` already fails on any change to the surface, which makes it the breaking-change detector — so the release checklist reads its diff rather than relying on somebody remembering what they changed.
- [x] **[`CHANGELOG.md`](../CHANGELOG.md)** and a release checklist — [RELEASING.md](RELEASING.md), where every step carries the defect it exists to prevent.

**Exit criteria: prepared, not met — and the gap is deliberate.** The packages build, carry their docs, README and symbols, and install from a local feed; the versioning rules are written down. `dotnet add package Fortuitous` does not work yet, because nothing has been pushed. Publishing is the owner's call, not an automated step.

> **The version is `1.0.0-rc.1`, and the `-rc` is load-bearing.** The surface is frozen and pinned, the engine is finished, and 232 tests pass on x64 and ARM64 — but **no Unity or Godot device build has ever run**, and nothing outside this repository has consumed the library. The M4-to-M6 serialization regression passed every test and every byte-identical round trip on this machine and would have failed on the first device build. Calling that `1.0.0` would be asserting the one thing still unverified.
>
> **Packing surfaced a real defect that only a release build could show.** `PublishRepositoryUrl` stamps the current commit SHA into every package, and the working tree was carrying M5.1, M7, the `Fortuitous.Scenarios` rename and this milestone uncommitted — so the verification pack claimed `commit="3f10b60"`, a commit that contains none of them. Source Link would have sent a debugger to source that was never compiled. For a library selling reproducibility that is the worst possible first impression, so **committing before packing is step 1 of RELEASING.md**, with the reason attached rather than assumed.
>
> **Q1 resolved the way the evidence pointed, which was not the way it was framed.** The question assumed the answer was somewhere on a scale from "alias machinery" to "documented non-guarantee". Reading the code settled it faster than argument could: `AbstractCardId` is carried by `CardDefinition`, round-tripped by the JSON package, and **consulted by nothing** — no resolution, no filter axis, no index. Aliases protect a storage key; this is never a storage key. What survived was the case-collision hazard, which is identical in kind to the one `CardId` already reports, and costs no public API to report.

> **Two things are deliberately *not* release gates**, and both are genuinely unverified rather than merely unlisted:
>
> - **The ARM64 CI matrix has never run.** The golden files were produced and checked on x64 Windows; M3 built the matrix and noted that its ARM halves would first execute on the first push to a GitHub remote. If a platform disagreement exists, that is still where it surfaces.
> - **No Unity or Godot device build has been done.** [PLATFORMS.md](PLATFORMS.md) records every precondition CI can check and the manual steps it cannot — IL2CPP stripping and AOT export only fail on a device, which is exactly where the M4-to-M6 serialization regression would have.
>
> Neither blocks the tag. Both are worth doing before anyone depends on the result, and saying so plainly beats a checkbox nobody ticks.

---

## M9 — rc.2: close the windows that are closing

**The organising principle is what stops being possible, not what is most wanted.** `1.0.0-rc.1`
carries no compatibility promise, so this is the last release where a *breaking* change costs
nothing. Exactly one item below is breaking. The rest are here because they are cheap, and because
shipping them in an rc means the first consumer meets the finished shape rather than the shape that
was convenient.

Ordered by how much is lost by skipping it.

- [ ] **1. Namespaces: flat `Fortuitous`, or one per domain area.** *Breaking. Expires at 1.0.0.*
  The only decision on this list that cannot be revisited later — after the tag it is a package
  deprecation and a type-forwarding shim. 42 public types currently sit in a single flat namespace
  while the source sits in six domain folders. Costed both ways in
  [STRUCTURE-REVIEW.md](https://github.com/danielcoop/Fortuitous/blob/e3cdbce/docs/STRUCTURE-REVIEW.md) D2, which recommends **keeping it flat and recording
  that as a decision** rather than leaving it an accident. **Blocked on the owner**; everything else
  here can proceed without it.

- [ ] **2. Document the generator's thread-safety contract.** *Docs only. Highest value per word on
  this list.* `Xoshiro256StarStar` holds four mutable `ulong` fields with no synchronisation, and
  **nothing anywhere says so.** ASP.NET Core is a named integration target (§9), registering a
  generator as a DI singleton is the natural move, and doing it silently destroys reproducibility
  with no exception and no signal — the exact failure class this library exists to prevent. §6 and
  [DETERMINISM.md](DETERMINISM.md) warn at length about *collections* mutating mid-opening; the
  omission is conspicuous by comparison, and in an API this exhaustively documented, silence reads
  as "no hazard here".

- [ ] **3. A content identifier on `OpeningReplayRecord`.** *Additive: one optional property.* The
  contract has four terms — seed, content, algorithm version, context (§5.1). The record carries
  `AlgorithmId` (algorithm), `Ownership` and `PityCountersRead` (context); the seed is explicitly
  the consumer's to persist. **Content is the one term with nothing recorded at all.** Ship a
  content patch and every persisted seed replays differently, silently. Core cannot compute the
  identifier — it owns no content — but it can carry one the consumer supplies, which is the
  difference between a promise and a checkable promise. Also the missing input for verifiable
  openings, below.

- [ ] **4. `Rarity`-typed overloads on the authoring surface.** *Additive.* `WithRarityLadder`,
  `AddCard`, and `CardFilter.Rarity`/`RarityAtLeast`/`RarityBetween` all take `string`, so the
  validated `Rarity` struct cannot be used where it would help. Overloads let a consumer keep tier
  names in one `static class` and get compile-time safety without reflection, without a casing
  mismatch against JSON content, and without the rename hazard a C# enum introduces. Enum overloads
  were considered and rejected — see the note below.

- [ ] **5. Error-path tests for `PoolReader`.** *No API change.* At **66% line coverage** it is the
  lowest real figure in either measured package, and the uncovered lines are largely error paths —
  dangling pool references, odds-and-weights conflicts, malformed entries. §7.1 promises that every
  document error names the failing path; that promise is only true where a test exercises it, and an
  untested error branch is exactly where a confusing message hides. See [COVERAGE.md](COVERAGE.md).

- [ ] **6. A structure audit test.** *Test only.* Enforce the dependency direction between the
  domain folders the way `SelectionPathAuditTests` enforces the determinism rules — on every build,
  with an allowlist that makes an exception a recorded decision. It buys the guarantee an assembly
  split is usually reached for, at none of its cost ([STRUCTURE-REVIEW.md](https://github.com/danielcoop/Fortuitous/blob/e3cdbce/docs/STRUCTURE-REVIEW.md) D6).

- [ ] **7. A glossary, and name `Catalogue` as the aggregate root.** *Docs only.* The ubiquitous
  language is already consistent and load-bearing in error messages; it is simply not written down
  in one place. `Catalogue`'s invariants are enforced at construction but never *called* invariants,
  so a contributor can add a validation elsewhere without noticing they have split the consistency
  boundary ([STRUCTURE-REVIEW.md](https://github.com/danielcoop/Fortuitous/blob/e3cdbce/docs/STRUCTURE-REVIEW.md) D5).

- [ ] **8. Frame `RecordingCardCollection.AddOpening` explicitly.** *One sentence.* It is the
  write-side fold, shipped in the package meant for test doubles, and reads as an endorsed write
  path. Say what it is, or promote it deliberately — but not by accident
  ([STRUCTURE-REVIEW.md](https://github.com/danielcoop/Fortuitous/blob/e3cdbce/docs/STRUCTURE-REVIEW.md) D3).

**Exit criteria:** the namespace question is answered either way; nothing that would be harder after
a 1.0 tag remains undone.

> **Item 4 was reversed on 2026-12-25 (M9.1).** The typed overloads landed beside the string ones, and
> the string ones were then removed: while both existed, autocomplete and every example still led with
> strings, so the overloads protected only people who already knew to want them. The enum argument
> below stands. Reasoning in ARCHITECTURE §3.1.

> **Why enum overloads are not on this list.** They are technically fine — `where T : struct, Enum`
> compiles at this `LangVersion` — and they fail on three specifics. `Tier.Mythic.ToString()` is
> `"Mythic"` while all content and examples use `"mythic"`, and `Rarity` compares ordinally, so an
> enum-authored catalogue and a JSON-authored one silently disagree. `Enum.ToString()` is
> metadata-dependent under IL2CPP stripping — the same category as the M4-to-M6 regression, on the
> primary target, unverifiable before a device build. And renaming an enum member is a
> compile-time-safe refactor that silently changes the persisted string, so the type safety hides
> the very hazard it appears to remove. Above all, **enums can only protect code-authored content**;
> the JSON path, which is how a real game ships content, gets nothing. `RarityNotOnLadder` (M8)
> protects both paths and cost no API at all.

---

## M10 — 1.0.0: verification, not code

**Nothing in this milestone is a feature.** Every item is a form of "has this actually run somewhere
that is not this machine?" — which is the whole content of the `-rc` suffix
([VERSIONING.md](VERSIONING.md)).

- [ ] **1. CI green on the release commit.** The ARM64 legs have never seen M5.1 or M7, and the
  coverage job added in M8 has never run at all. The cross-platform golden-file check is the
  strongest determinism evidence this project has, and it is currently evidence about an older
  commit.

  > **2026-08-31 — one cause found and fixed, and it explains why this box was never ticked.**
  > `ContinuousIntegrationBuild` (added in M5.1 for reproducible builds) applied to every project
  > including the tests, and it normalises `[CallerFilePath]` to a synthetic `/_/` root. Every
  > test that reads the working tree — 21 of them, spanning the golden files, the approved API
  > listings, both source audits and the README examples — therefore failed on CI and passed
  > everywhere else. **None of it indicated anything wrong with the library**: the files could
  > not be found, not that behaviour had changed. The damage was that a real determinism break
  > would have arrived as one more red line in a job that was already red. Fixed by locating the
  > repository from the test binary (`RepositoryPath`) and scoping the property to `src/`.
- [ ] **2. A Unity IL2CPP device build**, exercising content loading. This is the single strongest
  reason the version says `-rc`: the M4-to-M6 serialization regression passed every test, matched
  every golden file byte for byte, and would have failed here and nowhere else.
- [ ] **3. A Godot AOT export**, for the same reason.
- [ ] **4. One real consumer shipping something.** Not a checkbox that can be ticked alone — but
  most of ARCHITECTURE §12 and the list below defer on triggers of the form *"a consumer asks"*,
  and those triggers cannot fire with no consumers. Everything downstream is waiting on this.
- [ ] **5. Tag `1.0.0`** and clear `VersionSuffix`.

**Exit criteria:** the two device builds have happened, CI is green on the tagged commit, and the
`-rc` suffix has nothing left to mean.

---

## Post-1.0, in priority order

Ordering rationale is in each entry. Items further down are frequently *blocked* by items above
rather than merely less important — where that is true it is stated.

### 1 — Multi-tier upgrade slots — **BUILT 2026-08-31**

> **Shipped the day it was ranked.** The five questions below were recorded before any code was
> written, deliberately, so the work would start from the problem rather than from a shape
> somebody liked. They are kept here as they were asked, each followed by the answer and the
> argument that produced it; the decisions themselves live in ARCHITECTURE §4.1 and §13.
>
> **Cost:** four public members across two assemblies, nothing removed or changed. All six golden
> files pinned before the change are byte-identical after it, and a seventh pins a three-deep
> chain across twenty packs. 266 tests passing; coverage 86.4% line on core, up from the floor.
>
> **It landed before the 1.0 tag rather than after it.** This list is ordered by priority and is
> not gated on the tag — and an additive change is cheapest to make while the release is still a
> candidate, because the alternative is shipping 1.0 knowing the most ordinary product shape is
> unavailable. M8's remaining items are unaffected: no device build, no external consumer, and
> nothing here changes `AlgorithmId`.

**Ranked first on 2026-08-31, over instance identity, on an adoption argument.** Both were credible
firsts and the roadmap carried them tied: one removes a blocker to *adoption*, the other removes a
blocker to *four other items on this list*. The tie broke toward adoption because the library has
**no consumers**, and almost every remaining trigger in ARCHITECTURE §12 and on this list is of the
form *"a consumer asks"*. A trigger that needs a consumer cannot fire without one, so the fastest
route to the rest of the roadmap is to stop being unusable for the most ordinary product shape.

#### The limitation

`PackSlot.Upgrade` is a single optional `SlotUpgrade`, and `SlotUpgrade` does not nest. A slot
therefore carries **exactly one two-way branch**:

```
rare pool  --1 in 8-->  mythic pool          one PityRule, on that branch
```

The ordinary shape of a modern Pokémon or Yu-Gi-Oh product is three deep:

```
rare  --1 in 8-->  mythic  --1 in 25-->  secret
       pity: 30              pity: 200
```

Today that must flatten into one weighted pool, which costs two things. Every card reports the same
pool name in provenance, so a product cannot tell a mythic pull from a secret one in its own
analytics. And because `PityRule` hangs off `SlotUpgrade`, **only one tier per slot can carry
bad-luck protection** — "guaranteed mythic every 30, guaranteed secret every 200" is not
expressible at all.

#### The questions it had to answer, and how each was answered

Recorded before the work started, so it began from the problem rather than from a shape somebody
liked. The questions are as they were asked; the answers were written after.

- **Chain or list.** A nested `SlotUpgrade.Upgrade`, or an ordered `PackSlot.Upgrades`. The chain
  reads the way the product does — "if it upgraded, it might upgrade again" — and keeps each tier's
  odds relative to the tier below, which is how odds sheets are written. The list is flatter but
  makes "1 in 25" ambiguous between *of all packs* and *of mythics*.

  > **Chain.** The ambiguity decided it: a flat list leaves "1 in 25" to be resolved differently by
  > each author who reads it, and a pack format whose central number means two things is worse than
  > a slightly deeper one. `SlotUpgrade.Upgrade` says one in twenty-five *mythics* and cannot say
  > anything else.

- **Draw order, which is contractual (CONTRIBUTING §4).** Today one upgrade roll is consumed per
  slot, unconditionally, even when pity will override it. With N tiers the natural implementation
  rolls the next tier only when the previous fired — a *variable* number of draws per slot. That is
  still deterministic given the same inputs, but it is a change to a documented property and must be
  decided deliberately rather than fallen into.

  > **One roll per tier reached; the variable count is accepted, and CONTRIBUTING §4 rewritten to
  > say so.** The rule that actually protects the contract is not "a fixed number of draws" — it is
  > "the same inputs consume the same draws", and `NextBounded`'s rejection loop already consumes a
  > variable number of raw draws under that same reading. What stays forbidden is unchanged and is
  > still obeyed: a mechanic that decides an outcome must not take a draw of its own, which is why
  > pity still overrides a roll already consumed rather than skipping it.

- **Opt-in, on M5.1's precedent.** A slot with one upgrade must consume exactly the draws it does
  today and produce byte-identical golden files, or the feature invalidates every persisted seed to
  buy a shape nobody had yet asked for. This is the constraint that made without-replacement
  shippable after the freeze, and it applies unchanged.

  > **Held, and it is the load-bearing result.** A slot with one upgrade rolls once, as it always
  > did. All six pre-existing golden files are byte-identical, which is the same claim over whole
  > pack outcomes rather than over a draw count. The new golden file adds its tier marker only past
  > the first tier, precisely so the old files did not have to be regenerated for formatting — a
  > golden file regenerated on reflex protects nothing.

- **What provenance reports.** `OpenedCard.PoolName` already distinguishes the tiers for free, since
  each tier is its own pool. What it cannot currently say is *which* tier fired —
  `UpgradeSource` is `None`/`Roll`/`Pity` with no depth.

  > **`OpenedCard.UpgradeTier`**, an int: 0, 1, 2. `UpgradeSource` was left alone — widening an
  > enum shipped in a public API is permanent, and the depth is not a *kind* of source. It
  > describes the tier that produced the card; how the tiers below it fired is deliberately not
  > reported, on §11.1 grounds, and adding it later is additive.

- **Pity keys.** Each tier carries its own `PityRule` and counter key.
  `PackDefinition.PityCounterKeys` already collects distinct keys across slots, so it extends
  without change — worth confirming rather than assuming.

  > **Confirmed to be wrong, which is why it was worth confirming.** The collection read
  > `slots[i].Upgrade?.Pity` — one level — so it would have returned half the keys of a chained
  > pack and a consumer's storage check would have passed while the deeper guarantee silently never
  > arrived. It now walks the chain. The one genuinely new rule is that two tiers of *one chain*
  > may not share a key: the lower tier firing zeroes the counter and the tier above writes it
  > again inside the same slot resolution, so it records neither tier's misses. Refused when the
  > pack is built. Sharing between separate slots is untouched.

Composition needs no new thinking: whichever pool the chain lands on feeds the existing reshaping
path (removal, then duplicate protection, then the single selection roll) unchanged.

> **Confirmed on contact.** The reshaping path was not edited at all — the chain resolves to a
> pool and hands it over, which is the whole interaction.

**Additive**, so it does not disturb the frozen surface.

> **Four members added, none removed or changed:** `SlotUpgrade.Upgrade`, its five-argument
> constructor, `OpenedCard.UpgradeTier`, and `OpeningResultAssert.UpgradedToTier`. A fifth
> parameter on the existing `SlotUpgrade` constructor would have been the smaller-looking option
> and was rejected: an optional parameter changes a signature rather than adding one.
>
> **One thing was not additive and had to be decided on its own terms: the content schema.** The
> nested field is a schema change, and CONTRIBUTING requires a version bump plus a decision about
> what the loader does with the old version. Version 2 reads version 1 unchanged — it added an
> optional field and changed the meaning of nothing — and refuses a document that *uses* the new
> field while declaring version 1, which would otherwise load here and be silently misread by the
> build it claims to target. This is the first schema bump, so it also set the precedent.

**What would have reversed the ranking:** a consumer arriving with a storage or trading requirement
before this shipped. It did not arrive, and the entry below is now first.

### 2 — Individually identifiable instances (ARCHITECTURE §2.4)

Deferred from v1 on 2026-08-29. The collection read surface becomes a mixed bag of counts and
instances; the count-shaped v1 interface is the fungible half, which is what makes this additive
rather than breaking. M5 supplied no evidence either way.

**The bottleneck on this list.** Serial numbering, tokenisation, trading and a storage schema are
all downstream — a storage package shipped before this decision ships a schema known to need
migrating, and tokenisation cannot begin at all, because a non-fungible token is an instance by
definition. It is second rather than first only because four things being blocked by it is not the
same as four things being *wanted*, and none of the four has a consumer asking yet either.

### 3 — Content manifest tooling (ARCHITECTURE §7.2)

Baseline format, verify command, CI recipe. Deferred originally so the format was not designed
against a moving schema; the schema has now been frozen through a release.

Ranked below the two above because **M9's content identifier does the acute half of the job** — it
lets a consumer record *which* content an opening ran against. The manifest does the other half:
diffing two content versions to catch undeclared drift, chiefly regeneration re-mint, where a
generator silently mints fresh ids without recording aliases. Valuable, narrower, and the alias
decision (§3.4) already covers the worst case by catching id reuse at load time.

### 4 — `Fortuitous.Storage` / `Fortuitous.EntityFrameworkCore`

**Blocked on instance identity**, which decides the schema. The full analysis is retained below —
the write side has been hand-rolled three times in this repository, and the four things a real EF
implementation must get right are already recorded. Targets `net8.0`+, which is principled rather
than accidental: a game must load its content, but a game does not run EF Core.

### 5 — Verifiable openings (commit-reveal)

**Not blocked on instance identity** — it verifies an opening, not an owner — but it *is* blocked on
a canonical content hash, which is item 3, and on a canonical replay serialization that §5.4
deliberately declined to define. Nearly free once those exist, and §5.4 already names server-side
verification as a stated use case. See the analysis retained below.

### 6 — Make pool reshaping itself cheaper

M7 removed the *redundant* reshaping; a protected opening still costs **21× an unprotected one**
(14.5 µs against 668 ns) because reshaping an 81-entry pool is genuinely expensive. It is now done
the fewest times a correct implementation can. Making it cheaper is a different question, it has no
measurement behind it, and §10's posture is that it stays here until it does.

### 7 — Serial / mint numbering

Layered on instance identity, and therefore strictly behind it.

### 8 — `Fortuitous.Trading`

Transfer, marketplace, tradeable/locked states. Behind instance identity. Requires core to own
mutation and transactions, which is why it is a package rather than a feature (§1).

### 9 — `Fortuitous.Play`

Gameplay. The largest possible expansion, and viable only while `Card` stays data-shaped — which is
a property to keep protecting, not a milestone to schedule.

### Unranked: per-slot duplicate-protection opt-out

Decided against for v1 on 2026-08-30 (§4.2, §12 Q3), on the argument that protection describes the
player rather than the pack. Additive if it ever arrives: an optional argument on a slot.
**Unranked deliberately** — it is not waiting for a slot in a queue, it is waiting for a consumer
whose product protects some slots and not others. A person asking, rather than a document somebody
has to go and find.

---

## Not scheduled — an agent harness with an orchestrator, for development

**Recorded to be considered rather than assumed. Nothing here is decided, and none of it is a
plan.** It describes how Fortuitous might be *developed*, not anything it would ship, so it blocks
no release and appears on no milestone.

[Everything Claude Code](https://github.com/affaan-m/everything-claude-code) (ECC) is the reference
point: an open-source agent harness for Claude Code — specialised sub-agents, a skill library, hooks
that fire on tool events, rules that always apply, and MCP configuration, arranged as a layered
pipeline from command intake through agent dispatch to output validation. **Adopting it wholesale is
out of proportion to a three-package library**; what is worth keeping on the list is its shape.

### Why the shape is a fit here specifically

This repository already runs on encodable discipline — the determinism rules of CONTRIBUTING §4, the
"default to `internal`" rule, the golden files, the approved API listings, the coverage floors, the
requirement that a deferred question carries a trigger. Most of it currently lives as **prose in
`CLAUDE.md` that a contributor is trusted to have read.** Rules and hooks are the mechanism for
making that enforced rather than remembered, which is the argument `SelectionPathAuditTests` already
makes about the determinism audit: *an audit performed once is a fact about one afternoon; an audit
that runs on every build is a property of the codebase.*

### What an orchestrator would actually be for

Not decomposing the work. The consistent shape of every milestone here is **change → prove the
contract still holds → record the decision → attach a trigger if something was deferred**, and the
first step is the one that checks itself: it compiles, the tests run, the failure is immediate. The
drift lives in the last three. An orchestrator's job would be to make that tail happen every time
rather than when somebody remembers — dispatching the verification and the recording, not splitting
the implementation.

Three roles are the candidates, and each has an actual near-miss behind it rather than a job title:

- **Adversarial verification.** M7's without-replacement exclusion was proved by deliberately
  routing those pools through the cache and confirming three tests failed with the predicted
  symptom. **Nothing in the repository forced that**; it was a choice, and a guard nobody has seen
  fire is a guard nobody has checked.
- **Cold-context review.** The golden files and approved listings are the safety net, and they are
  currently read by whoever wrote the change. This is the one role whose separation is principled:
  its value comes from *not* sharing the author's assumptions.
- **Documentation discipline.** Whether every decision got a §13 row, whether a deferral's trigger
  is one that arrives on its own — this repository's own meta-rule, violated twice historically
  before per-slot duplicate protection was settled by argument instead.

### What would deliberately not be taken

- **The full role pipeline** — requirement validator, planner, coder, tester, doc writer as separate
  stages. Two reasons, both specific to this codebase. **The tests here are design artefacts:**
  M7's differential test works by building a pack whose slots hold *equal-but-distinct* pool objects
  so they miss an identity-keyed cache, which is underivable from a specification — it required
  knowing how the cache was keyed. And **the docs here are reasoning, not description:** the
  benchmark note explaining that M7 over-delivered because M6's instrument held the uncommon slots
  fixed in *both* rows is not in the diff.
- **Framework skill packs.** Irrelevant to a dependency-free `netstandard2.1` library.
- **Parallel implementation agents.** The seams here are folder-deep, not assembly-deep — `Opening/`
  builds `CardPool` through an internal constructor ([STRUCTURE-REVIEW.md](https://github.com/danielcoop/Fortuitous/blob/e3cdbce/docs/STRUCTURE-REVIEW.md)
  §3.1). Two agents working the pool-reshaping path concurrently share one safety net, and the
  golden files would then report a failure neither could be assigned. That is the M5.1-before-M7
  argument, made for humans and holding harder for agents.

### Triggers

- **A second contributor**, at which point the discipline stops being one person's habit and the
  cost of it living in prose becomes real.
- **A real seam arriving** — `Fortuitous.Storage`, `Trading` or `Play` as separate assemblies with
  independent suites, which is the point parallel work becomes possible rather than merely parallel.
- **A defect that a named role would demonstrably have caught**, with the miss named by a person
  rather than the role named by a framework.

> **If any of this is ever built, the deterministic layers come first.** Rules, hooks and commands
> are checkable, cheap, and run every time; an agent is stochastic, costs a cold start, and runs
> when somebody invokes it. **Anything expressible as a check should be a check** — which is also
> why the count is three roles rather than sixty: that is how much of the work here is judgement
> rather than procedure.

---

## Reference: the two candidate packages in detail

Supporting analysis for items 4 and 5 above, written on 2026-08-30 and kept because the collisions
it identifies have not changed. **Neither package is committed.**

Two areas recorded here so they are considered rather than assumed. **Neither is decided, and nothing below is a plan.** What follows is the shape each would take, the specific place each collides with a decision already made, and the trigger that would move it out of this section.

> **They share a prerequisite, and it is already on this list.** Both a storage schema and anything token-shaped have to know whether a collection is *counts* or *instances* — ARCHITECTURE §2.4, deferred post-v1. A storage package shipped before that decision ships a schema known to need migrating; tokenisation cannot begin before it at all, because a non-fungible token is an instance by definition. **Instance identity is the gate on both**, which makes it the more valuable thing to settle first.

#### `Fortuitous.Storage` / `Fortuitous.EntityFrameworkCore`

**The gap is the write side, not the read side.** `ICardCollection` is deliberately the whole of what the engine asks (§6), and it is read-only. What a consumer has to write themselves is the other half: apply an `OpeningResult` to their counts, persist `UpdatedPityCounters`, optionally persist the replay record.

That half has now been hand-rolled **three times inside this repository** — `PlayerCollection.AddOpening` in the console example, `SaveFileCollection` in the M6 consumer smoke test, and `RecordingCardCollection.AddOpening` in `Fortuitous.Scenarios`, which is *already shipped public API*. All three are the same fold, and the third is the strongest single data point: the write side was reinvented once and then published, without anyone deciding it should be. (The RealWorld example is not a fourth — it opens against `OpeningContext.Empty` and never tracks ownership at all.)

Worth being honest about what that does and does not prove: it shows the **shape is stable and reusable**, which is the §11.1 discovery this principle asks for. It does not show anyone outside the repository needs a package — sample and test code reimplementing something is weaker evidence than a consumer asking for it.

Four things a real EF implementation would have to get right, three of which core already warns about and cannot enforce:

- **Bulk reads, made concrete.** §6's whole design is that `GetOwned` is asked once per pool per opening, so an EF implementation is one `WHERE CardId IN (…)` per pool. This package would be the best demonstration that the bulk shape was worth the awkwardness — and the place where getting it wrong is most expensive. `RecordingCardCollection` already exists to catch the regression.
- **A snapshot, not a `DbSet`.** §6 requires implementations to be pure reads and says core cannot enforce it. A live tracked context queried mid-opening is precisely the hazard named there, so the package would read once into an immutable snapshot and hand *that* to the engine.
- **Optimistic concurrency on pity counters.** ASP.NET Core is a stated integration target and concurrent openings for one player are routine. Two openings that both read `misses = 11` against a threshold of 12 both fire the guarantee — a duplicated guarantee, from code where every individual step is correct. This is the failure mode a storage package exists to solve once rather than four times.
- **Value converters for the id structs.** `CardId`, `SetId`, `Rarity` and `VariantDescriptor` wrap validated strings; converters are the natural mapping and are the sort of thing every consumer would otherwise write identically.

**Target framework:** EF Core needs `net8.0`+, and that is fine here in a way it was not for `Fortuitous.Json`. §8 pulled the JSON loader *down* to `netstandard2.1` because a game has to load its content and Unity cannot consume anything higher. A game does not run EF Core. The asymmetry is principled rather than accidental, and worth stating in the package rather than rediscovering.

**Does it violate §11.2 — "core owns no persistence, and therefore no persistence policy"?** No, and the reason matters: core keeps owning nothing. A *satellite* package is allowed the opinions core is not, which is the same latitude §5.4 relies on when it declines to define a replay envelope. The risk is subtler than a violation — it is that a shipped schema becomes a de-facto standard that constrains the core model later. See the prerequisite note above.

**Trigger:** a consumer asking, or the same fold appearing in a third-party integration. In-repo reimplementation is what tells us the shape; somebody outside is what tells us it is wanted.

#### Cards as tokens, NFTs, or on-chain assets

This is three different asks with three very different costs, and separating them is most of the analysis.

**(a) Verifiable openings — the strongest fit, and nearly free.** Commit-reveal: a server publishes `hash(seed)` before an opening and reveals the seed after, and anyone can replay the opening and check. Fortuitous already has almost everything this needs — a specified PRNG carrying a version id, a replay record holding the ownership and counters the opening actually read, and golden-file-grade determinism across platforms. §5.4 names server-side verification as a stated use case outright.

Two pieces are missing, and both are already on this list or nearly so:

- **A canonical content hash**, so "same content" is checkable rather than asserted. That is ARCHITECTURE §7.2's manifest fingerprint, already post-v1 tooling.
- **A canonical serialization of the replay record.** §5.4 deliberately declined to define one — "not adopted: a sealed replay envelope" — because it would force core to have opinions about how packs and players are identified. **That decision is what creates the room for this package:** a verification package may hold exactly the identity and serialization policy core refuses to.

This one is worth noting is *not blocked* on instance identity. It verifies an opening, not an owner.

**(b) Tokenisation proper.** A non-fungible token is an individually identifiable instance, so this is entirely downstream of §2.4 — as serial numbering already is. Not a new roadmap item so much as a second consumer of one already listed, which is an argument for weighting that decision higher.

**(c) On-chain ownership and transfer.** This is `Fortuitous.Trading` (already recorded as excluded-with-optionality) plus a chain adapter, and it carries one genuine architectural collision worth writing down before anyone starts:

> `ICardCollection.GetOwned` is called **during** an opening, synchronously, and §6 requires it to answer identically between two calls within one opening. A chain-backed collection is asynchronous, slow, and can legitimately *disagree with itself* across a reorg or between RPC nodes. That is the exact failure §6 warns about — "breaks replayability with no signal" — in its worst form.
>
> The resolution is the one §6 already gives: hand the engine an immutable snapshot rather than a live source. Pinned to a block height, that snapshot makes the height part of the opening's context — and §5.1 already names the context as a term of the determinism contract, so a replay would carry the block height alongside the seed. The collision has an answer; it just has to be taken deliberately rather than discovered by an intermittently wrong pack.

**The constraint that binds all three:** no chain SDK may reach core. Core is `netstandard2.1`, AOT-safe, and takes no serialization dependency (§8, §9) — a chain client is the opposite of all three. Whatever shape this takes, core does not learn about it.

**Triggers.** (a) The manifest fingerprint landing, since it is the missing input, or a consumer needing to verify an opening they did not run. (b) Instance identity being settled — it cannot start before. (c) A consumer with custody requirements, *and* (a) already built, since verifiable openings are the part of this with value independent of any chain.

> **Both entries deliberately name triggers that arrive on their own** — somebody asking, or a prerequisite landing — rather than evidence somebody must go and find. That is the correction the per-slot duplicate-protection question forced twice before it was settled by argument instead.

---

> **Closed by measurement rather than deferred: the low-allocation opening path.** This list carried it as "only if M6 benchmarks justify it". They did not. An unprotected eleven-slot opening over 261 printings costs **702 ns and 1.6 KB**, so the tension §10 was written to hedge against — simulation throughput against per-slot provenance — does not exist. Provenance is not what costs anything, and a second opening path would be complexity bought with nothing. Struck from this list rather than left standing as a maybe; [BENCHMARKS.md](BENCHMARKS.md) holds the numbers.

---

## Sequencing rationale

- **Determinism hardening (M3) precedes the content schema (M4)** because determinism bugs are cheap to fix in internals and expensive once a persisted format depends on them.
- **Reality validation (M5) precedes 1.0** because it is the milestone most likely to invalidate the model, and post-1.0 model changes break persisted collections.
- **The API review (M6) precedes the release (M8)** because everything shipped is permanent, and the review is the only point at which `internal` is still free. It ran *after* M5 for the same reason: reality validation is what told it which axes `CardFilter` was missing.
- **The feature (M5.1) precedes the optimisation (M7)**, even though both rewrite the same pool-reshaping path. They share one safety net — the golden files — and if that net catches something while both are in flight, "the new pool property changed a draw, as intended" and "the cache is wrong" are indistinguishable from the diff. Separated, each has exactly one explanation.
- **The optimisation (M7) precedes the tag (M8)** although it changes no API and could ship as a patch. The cost of waiting is not technical: it is that consumers size their infrastructure against the first number they see.
- **`Fortuitous.Scenarios` ships with M1, not later**, because every subsequent milestone is tested through it.

- **Adoption outranked the bottleneck, post-1.0.** Multi-tier upgrade slots and instance identity were ranked tied, and the tie broke toward the one that unblocks *users* rather than the one that unblocks four other roadmap items. The reasoning is that this list is largely gated on triggers of the form "a consumer asks", and those cannot fire with no consumers — so clearing the most likely reason a real product cannot adopt the library is what makes the rest of the roadmap reachable. Recorded with what would reverse it: a person arriving with a storage or trading requirement outranks an inference drawn from product structure.

- **Open questions carry written triggers, not intentions.** Three decisions were parked until M5 (ARCHITECTURE §12), each naming the evidence that would settle it, recorded *before* the evidence arrived — a question deferred without a trigger is not deferred, it is forgotten, and it gets decided under deadline by whoever is holding it.

  All three are now closed, and the way they closed is the more useful lesson. One fired cleanly on evidence (within-pack duplicates). One found no evidence either way and its deferral stands, with the evidence source named for next time (instance identity). And one was **settled by argument after its trigger failed twice** — per-slot duplicate protection could never have been answered by the physical product M5 examined, and its re-scoped trigger named a digital product nobody then went looking for. A trigger that names a document somebody must go and find is a trigger that quietly does not exist. Its replacement names a person asking, which is a thing that arrives on its own.
