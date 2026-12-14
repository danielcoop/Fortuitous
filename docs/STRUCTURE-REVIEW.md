# Structure review — DDD, Clean Architecture, SOLID, and how many assemblies

**Status: nothing here is decided.** This document reviews a proposal — *follow DDD, follow Clean
Architecture and SOLID, and keep each class library lightweight and split by domain* — against
what is actually in the tree at the close of M7, and puts six decisions to the owner. Where a
decision is taken it belongs in ARCHITECTURE §13 with its reasoning, not here; this document exists
to make the choices legible, not to pre-empt them.

**The timing matters more than usual.** M6 froze the public surface and pinned it to
`tests/Fortuitous.Tests/PublicApi/*.approved.txt`. M8 tags 1.0. Namespaces and assembly identity
are part of the frozen surface, so every structural option below is *now or 2.0*. That is the
single reason this is worth an hour before packaging rather than a cleanup after it.

---

## 1. The short version

**Most of the proposal is already implemented, under different names.** The dependency rule is
satisfied more strictly than in most solutions that advertise Clean Architecture: core has **zero
package references**, not "only abstractions". The tactical DDD patterns are all present. SOLID is
applied deliberately enough that its one clear violation is documented and load-bearing.

**The one part that is not implemented — splitting core into several class libraries — is the part
that would cost the most and return the least**, and the argument against it is the repository's
own: M6 spent a milestone making `CardPool`, `OpeningResult`, `OpenedCard` and `PoolEntry`
construct **internally**, and an assembly boundary between `Packs/` and `Opening/` un-does that by
force. `Opening/DuplicateProtection.cs` and `Opening/PackOpener.cs` both call `new CardPool(...)`.
Split those apart and that constructor is public, permanently, for every consumer.

**The rung of the ladder actually being skipped is namespaces, not assemblies.** Core has six
domain folders and a single flat `namespace Fortuitous` across all 43 files. If the goal is visible
domain boundaries, namespaces cost nothing at runtime, nothing at packaging, and nothing to Unity —
and they can be *enforced* by a source test in the style this repository already uses for
determinism.

---

## 2. What is already true

### DDD tactical patterns are present, in the vocabulary of the domain rather than of the book

| Pattern | In Fortuitous |
|---|---|
| Value object | `CardId`, `SetId`, `Rarity`, `VariantDescriptor`, `AbstractCardId`, `Odds`, `PoolEntry`, `OwnedEntry`, `CardResolution` — structs, validated in their own constructors |
| Entity | `CardDefinition` (identity is `CardId`, with `previousIds` as its alias history), `SetDefinition` |
| Aggregate root | `Catalogue`. Construction *is* invariant enforcement: id uniqueness, alias non-collision, rarity ladder coherence. Breaches throw `CatalogueValidationException`; suspicions surface on `Diagnostics` |
| Factory | `CatalogueBuilder`, `SetBuilder`, `CardPoolBuilder`, `PackDefinitionBuilder` |
| Domain service | `PackOpener` — the operation that belongs to no single entity |
| Specification | `CardFilter` — declarative, composable, and deliberately *not* a `Func<CardDefinition, bool>` so it round-trips through JSON (§12 Q4) |
| Repository port | `ICardCollection`, narrowed in §6 to exactly the one question the engine asks |
| Anti-corruption layer | `Fortuitous.Json` — the document schema never reaches the domain; its fifteen DTOs are internal (M6) |
| Ubiquitous language | printing, pool, slot, pack, opening, upgrade, pity, provenance, ladder — used identically in code, tests, docs and error messages |

The one strategic DDD artefact that is genuinely missing is a **written glossary**. See D5.

### The Clean Architecture dependency rule holds, strictly

```
Fortuitous            → (nothing at all — zero PackageReferences)
Fortuitous.Json       → Fortuitous  +  System.Text.Json
Fortuitous.Scenarios  → Fortuitous
```

Core has **no I/O of any kind**: no file access, no clock, no ambient randomness — the generator is
injected as `IRandomSource` — and no persistence, by principle §11.2. The ports are
`ICardCollection` and `IRandomSource`; every adapter lives in consumer code. §8 states the rule
that keeps it that way: *"Core takes no serialization dependency. Types are clean and
attribute-free."*

**What is absent is the Application layer, and a library has nothing to put in it.** Clean
Architecture's inner ring of use-case interactors exists to orchestrate I/O and transactions
against a domain. Fortuitous has no I/O to orchestrate. `PackOpener.Open(pack, context, rng)` *is*
the use case, expressed as a pure function, and wrapping it in an interactor would add a layer of
indirection whose only observable effect is a larger frozen public surface.

### SOLID, including the violation that is deliberate

- **SRP** — types are small and single-purpose. `CardFilter` (480 lines) and `CardPoolBuilder`
  (418) are the outliers, but both are cohesive authoring surfaces rather than mixed
  responsibilities; splitting them would spread one concept across files.
- **OCP — deliberately violated in the selection path, and this should stay.** `DuplicateProtection`
  is a closed set: private constructor, static factories, a mode enum and a switch. `PackOpener` is
  `static`. A strategy interface here would be an injection point for non-determinism — the whole
  contract is *same seed + content + algorithm + context → same result*, and an open extension
  point in the reshaping path makes that unenforceable. Principle §11.1 supplies the second reason:
  an extension point is permanent public API.
- **LSP** — already applied, in M6: `Next()` was removed from `IRandomSource` and left on the
  `RandomSource` base class, because a scripted double has bounded values and nothing behind them,
  and *"an interface member an implementation must throw on is a member waiting to be called."*
- **ISP** — `ICardCollection` has one method. §6 records a third question being **deleted unbuilt**
  because the engine never asks it.
- **DIP** — satisfied by the two ports above.

### A mechanical layering pass would damage this codebase in at least one specific place

`Xoshiro256StarStar` sits in `src/Fortuitous/Random/` and looks like infrastructure. It is not. Its
`AlgorithmId` is stamped onto every `OpeningResult`, is part of the replay record (§5.4), and a bump
to it is a **major version regardless of what SemVer would permit** (M8). The PRNG is domain. Any
refactor that relocates it to an infrastructure package on the strength of its name has moved a term
of the public contract out of the package that publishes the contract.

This is the general shape of the risk: the patterns are already here under domain names, so a pass
that re-sorts by *pattern name* rather than by *meaning* will move things that are correctly placed.

---

## 3. The challenges worth making

### 3.1 An assembly boundary converts `internal` into `public`, permanently

Core has **56 internal members**, and the coupling crosses the proposed domain seams. The clearest
case:

| Caller | Callee | Access |
|---|---|---|
| `Opening/DuplicateProtection.cs:143,173` | `new CardPool(...)` | internal ctor in `Packs/` |
| `Opening/PackOpener.cs:272` | `new CardPool(...)` | internal ctor in `Packs/` |
| `Packs/CardPoolBuilder.cs:168,231` | `new CardPool(...)` | internal ctor in `Packs/` |

Split `Fortuitous.Packs` from `Fortuitous.Opening` and `CardPool`'s constructor becomes public API.
M6 made it internal on an explicit argument — *"a hand-built one is a claim about an opening that
never happened"* — and cut `Fortuitous.Json` from 21 public types to 6 on the same reasoning. A
structural change that reverses a deliberate decision should do so on its own argument, not as a
side effect of where the project files were drawn.

The escape hatch is `InternalsVisibleTo`, and the repository currently uses it **zero times**. Using
it between two *shipped* packages is a confession that the boundary is not real: it says these are
separate packages except where they are not, and — the part that actually costs — it is invisible to
the approved-API listing, so the coupling stops being reviewed on every build.

### 3.2 Assemblies are the most expensive boundary available, and the cheap one is unused

The modularity ladder, as it stands:

| Rung | Cost to change later | In use? |
|---|---|---|
| Folders | free | ✅ six domain folders in core |
| Namespaces | breaking after 1.0, but only a rename | ❌ one flat `namespace Fortuitous` across 43 files |
| Assemblies | breaking; changes packaging, versioning, and the public surface | ✅ three, drawn on a principled seam |

The proposal skips the middle rung. If the goal is that a reader can see the domain boundaries, that
is what namespaces are for — and unlike an assembly split, getting it wrong costs a rename rather
than a package.

### 3.3 The primary audience pays for extra assemblies

Unity and Godot are why core targets `netstandard2.1` at all (§9), and §8's rule is *"anything on the
path a game must walk matches core"*. Every additional assembly on that path is another DLL to place,
another `asmdef` reference, another entry in an IL2CPP link configuration, and another package pinned
to `netstandard2.1` forever. Splitting core three ways triples that for a benefit the consumer cannot
observe.

### 3.4 Multiple packages multiply a versioning problem M8 already has

M8 must write down that an `AlgorithmId` bump is a major version even though it breaks no
compilation — SemVer has no vocabulary for *"every persisted seed stops reproducing"*. For a library
whose entire proposition is reproducibility, a support inbox containing `Fortuitous.Domain 1.0.1`
alongside `Fortuitous.Engine 1.0.0` is a worse problem than the one being solved.

### 3.5 The "anemic model" objection, answered before it is raised

A DDD purist looking at `CardDefinition` (data, no behaviour) and `PackOpener` (static, all
behaviour) will call it an anemic model with a transaction script. The answer is not that the
objection is wrong in general, but that it is inverted here:

- **Determinism requires purity** (§11.3). A pure function of `(pack, context, rng)` cannot hold
  state, so behaviour cannot live on mutable entities. State arrives as `OpeningContext` and leaves
  on `OpeningResult`.
- **The thing anemia actually costs you — invariants leaking out of the model — is not happening.**
  `Catalogue` validates at construction, ids validate in their own constructors, pools reject
  zero weights, and a pack that would exhaust a without-replacement pool is refused at **build**
  time rather than at draw time (M5.1).

This is a functional core with an imperative shell, which is a better fit for a deterministic engine
than aggregates-with-methods. It is worth stating in ARCHITECTURE as a deliberate position, because
the next reader with a DDD background will otherwise read it as an oversight.

There is exactly one place where the objection has teeth, and it is D3 below.

---

## 4. Decisions

### D1 — Assembly granularity

**Options**

| | Shape | Consequence |
|---|---|---|
| **A** ✅ *recommended* | Keep three: `Fortuitous`, `Fortuitous.Json`, `Fortuitous.Scenarios` | No change. The existing seam is already domain-shaped: domain+engine / serialization adapter / test doubles |
| B | Split core into `Fortuitous.Domain` + `Fortuitous.Engine` (+ `Fortuitous.Authoring` for builders) | ~15–25 internal members become public; three packages on the Unity path; three sets of packaging metadata in M8 |
| C | Split only the builders out as `Fortuitous.Authoring` | Smaller version of B; `CardPool`'s internal ctor still crosses the seam, so it still goes public |

**Recommendation: A.** The current split already *is* the split by domain, and the boundary between
core and `Fortuitous.Json` is a genuine hexagonal one — the adapter depends on the domain and the
domain does not know the adapter exists. B and C buy legibility that D2 can buy for free, and pay
for it in permanent public surface.

**If you choose B or C, the changes required are in §5.**

**Trigger to revisit:** a satellite package that must target higher than `netstandard2.1` — which is
already anticipated in §8 for `Fortuitous.EntityFrameworkCore`. That is a real reason for a new
assembly, and it does not require splitting the existing one.

---

### D2 — Namespaces: one flat `Fortuitous`, or sub-namespaces per domain area

> **Decided 2026-12-14: option B**, against the recommendation below — the owner chose legibility.
> Identity and Content merged into `Fortuitous.Cards`, and `Random` became `Randomness` to avoid
> shadowing `System.Random`. See ARCHITECTURE §8.1.

This is the live decision. Namespaces are part of the frozen surface, so it is now or 2.0.

**Options**

| | Shape | Consequence |
|---|---|---|
| **A** ✅ *recommended* | Keep flat `Fortuitous` (42 public types) | One `using`. No diff. Record it as a decision rather than leaving it an accident |
| B | `Fortuitous.Identity` / `.Content` / `.Packs` / `.Opening` / `.Collections` / `.Random`, mirroring the folders | Domain boundaries visible in every file header and every doc reference. Rewrites all three approved listings, every example, README and GETTING-STARTED |
| C | Hybrid: headline types stay in `Fortuitous`, supporting types move down | Worst of both — a consumer cannot predict which namespace a type is in |

**Recommendation: A, but recorded.** For 42 types with no name collisions, a consumer navigates by
type name in IntelliSense, not by namespace; `Fortuitous.Packs.CardPool` tells them nothing
`Fortuitous.CardPool` did not. The boundaries the proposal wants visible are boundaries *within* a
library that ships and versions as one unit — which is what folders are for, and what D6 can enforce.

**But choose deliberately.** The honest case for B is that it makes the domain seams legible in
every file and forces the question "which area does this belong to?" on every new type. If that
matters to you, B is cheap *today* and impossible in six weeks.

**Trigger to revisit:** a second bounded context shipping a type whose name collides — `Offer`,
`Deck`, `Zone` — which is exactly what `Fortuitous.Trading` and `Fortuitous.Play` would bring. Those
would be new namespaces regardless, so a flat core does not block them.

---

### D3 — The write side currently lives in the test package

> **Decided 2026-12-14: option A.** `AddOpening`'s documentation now says it is a test-fixture
> convenience and not the write-side API. The trigger for B below is unchanged.

`Fortuitous.Scenarios.RecordingCardCollection.AddOpening` folds an `OpeningResult` into a player's
counts. That is domain logic, and it is **already shipped public API** in the package intended for
test doubles. ROADMAP records that the same fold has now been hand-rolled three times in this
repository — the console example, the M6 consumer smoke test, and this one — *"without anyone
deciding it should be."*

This is the one place §3.5's anemia objection genuinely lands: a domain calculation is living
outside the domain package because that is where somebody happened to need it first.

**Options**

| | Shape | Consequence |
|---|---|---|
| **A** ✅ *recommended* | Leave the behaviour; document it explicitly as **test-fixture convenience, not the write-side API**, and record the decision | No surface change. Removes the ambiguity that makes it look like an endorsed write path |
| B | Promote a pure fold into core (e.g. `OpeningResult → IReadOnlyList<(CardId, int)>`) | Four lines of domain logic, but a permanent public commitment made on internal evidence only |
| C | Remove it from `Fortuitous.Scenarios`'s public surface before 1.0 | Cleanest layering; breaks the two in-repo callers and helps nobody outside |

**Recommendation: A.** Principle §11.1 — *discover extension points, don't design them* — and
ROADMAP's own assessment that *"sample and test code reimplementing something is weaker evidence
than a consumer asking for it"*. The cost of A is a doc sentence; the cost of B is forever.

**Trigger for B:** the first consumer outside this repository asking for it, or the
`Fortuitous.Storage` / EF Core package being scheduled — at which point the fold belongs in that
package, not core.

---

### D4 — Split reading from writing in `Fortuitous.Json`

A game **reads** content; it never writes it. `JsonContent.Write` is an authoring and pipeline
concern shipped into the runtime package that Unity consumes.

**Options**

| | Shape | Consequence |
|---|---|---|
| **A** ✅ *recommended* | Keep one package | No change. The writer is small and shares the source-generated context with the reader |
| B | `Fortuitous.Json` (read) + `Fortuitous.Json.Authoring` (write) | Smaller runtime surface for IL2CPP; duplicates or exposes the generated context across the seam; another package on the Unity path |

**Recommendation: A.** The saving is unmeasured, and §10's standing posture is that optimisation
follows measurement. Splitting a package to shrink an IL2CPP build nobody has run is the same
mistake §10 exists to prevent — and PLATFORMS.md already records that no device build has happened.

**Trigger:** a measured IL2CPP size or strip problem attributable to the writer, or the content
tooling of §7.2 shipping — which is the natural home for the writer if it ever leaves.

---

### D5 — Strategic DDD: adopt the language now, defer the structure

> **Done 2026-12-14:** [GLOSSARY.md](GLOSSARY.md), and ARCHITECTURE §2.0 names `Catalogue` as the
> aggregate root and lists its invariants.

There is currently **one bounded context** — the collectible economy — and §1 draws its boundary
explicitly, listing gameplay, trading, serial numbering and persistence as out of scope *with the
optionality each preserves*. That is a context map written in prose. Context mapping as a formal
exercise earns its keep when there are two contexts to map, which is `Fortuitous.Trading` or
`Fortuitous.Play`, both post-v1.

**Recommendation:** two cheap, non-breaking additions before 1.0:

1. **A glossary** — `docs/GLOSSARY.md`, or a §2.0 in ARCHITECTURE. The ubiquitous language is
   already consistent and already load-bearing in error messages; it is just not written down in one
   place. This is the highest-value DDD artefact still missing, and it costs one document.
2. **Name `Catalogue` as the aggregate root** in §2, with its invariants listed as invariants. The
   behaviour exists; the concept is not named, so a new contributor can add a validation somewhere
   else without noticing they have split the consistency boundary.

Neither touches code.

---

### D6 — Enforce the dependency rule with a source test, whichever way D1 and D2 go

> **Done 2026-12-14:** `StructureAuditTests`, enforcing namespace = folder and the component
> dependency direction of ARCHITECTURE §8.1.

This repository already solved this problem once. `SelectionPathAuditTests` reads the core source on
every build and enforces the determinism rules directly, on the argument that *"an audit performed
once is a fact about one afternoon; an audit that runs on every build is a property of the
codebase."* The same argument applies to structure.

**Recommendation: yes, regardless of the other decisions.** A `StructureAuditTests` in the same
style, asserting the dependency direction between the domain folders — for example that nothing in
`Identity/` or `Content/` references types declared in `Opening/` — gives the guarantee an assembly
split is usually reached for, at none of its cost, and fails with a *reason* rather than with a
missing-reference error.

It also has a property an assembly boundary lacks: it can be given an allowlist with justifications,
exactly as the `foreach` audit is, so a deliberate exception is a recorded decision rather than a
project-file edit nobody reviews.

---

## 5. Changes required, if the split is chosen anyway

Costed for **D1 option B** — core split into `Fortuitous.Domain` (identity, content, collections),
`Fortuitous.Engine` (packs, opening, random) and optionally `Fortuitous.Authoring` (builders). This
is the full list, so the decision can be made on the size of the work rather than on an impression
of it.

**Code**

1. **Audit all 56 internal members** and decide, one at a time, which become public. Known
   crossings: `CardPool`'s constructor (three call sites in `Opening/`), `IdText.Validate`,
   `IntegerMath.Gcd`/`TryLcm`, `Catalogue`'s constructor, `SetBuilder.Build`,
   `DuplicateProtection.Apply`, `CardResolution`'s factories, `PityCounters.ToMutable`/`FromMutable`.
   Each promotion is a permanent v1 commitment and reverses part of the M6 review.
2. **Decide `InternalsVisibleTo` policy.** Currently zero uses. Using it between shipped packages
   hides the coupling from the approved listings — recommend forbidding it and paying the public
   surface cost honestly, or not splitting.
3. Three new `.csproj` files, all `netstandard2.1`, all with `GenerateDocumentationFile`.
4. Namespace decision (D2) becomes forced rather than free: assembly and namespace need not match,
   but a reader will assume they do.

**Tests**

5. Three new `PublicApi/*.approved.txt` listings; regenerate with
   `FORTUITOUS_REGENERATE_PUBLIC_API=1` and **review every added line** — each is a new commitment.
6. `tests/Fortuitous.Consumer.NetStandard21` references all packages, and `PlatformConsumptionTests`
   grows target-framework and dependency-closure assertions per package.
7. `SelectionPathAuditTests` scans `src/Fortuitous` by path — its `CoreDirectory()` and the
   `The_audit_actually_reads_something` guard (`> 20` files) both need updating, or the determinism
   audit silently stops reading half the engine.
8. Golden files are **unaffected** — behaviour does not change — which is the one part of this that
   stays cheap.

**Docs**

9. ARCHITECTURE §8 packaging table, §9 platform constraints, §13 decision-log row.
10. ROADMAP M8 packaging checklist — metadata, Source Link, symbols and README-in-package multiply
    by the package count.
11. README, GETTING-STARTED, PLATFORMS (Unity/Godot instructions list the DLLs to import), CLAUDE.md
    architecture section.

**Ongoing**

12. Lockstep versioning policy, written into M8 alongside the `AlgorithmId` rule.

---

## 6. Recommended sequence

Nothing here blocks M8 except D2, which is the only option that expires.

| When | Item |
|---|---|
| **Before M8** | **D2** — flat vs sub-namespaces. The only now-or-2.0 decision |
| Before M8 | **D3** — one sentence, so the write side is not shipped ambiguously |
| Before M8 | **D5.1 / D5.2** — glossary and naming `Catalogue` as the aggregate root. Docs only |
| Any time | **D6** — the structure audit test. Non-breaking, and worth more than the split it substitutes for |
| Deferred with triggers | **D1 B/C**, **D4** — both have written triggers above |

**The summary in one line:** the architecture the proposal asks for is largely the architecture that
is here; the remaining gap is legibility, and legibility is cheaper to buy with namespaces, a
glossary and an enforced dependency rule than with class libraries.
