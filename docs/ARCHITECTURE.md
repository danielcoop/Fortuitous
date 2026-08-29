# Fortuitous — Initial Architecture

**Status:** Live. M0–M6 are implemented; see [ROADMAP.md](ROADMAP.md) for what remains. Decisions below are binding for v1 unless explicitly revisited. Items marked **OPEN** still need a decision before v1 ships.

A decision that is later reversed is marked **REVISED**, with the date, the reason, and what the original decision was. The value of this document is the *why*, and a silently rewritten decision destroys it — an argument that turned out to be wrong is worth more on the page than absent.

---

## 1. Purpose and scope

Fortuitous is a .NET library for building **collectible card experiences**: authoring cards and sets, defining packs, opening them, and answering questions about what a player owns.

**Primary audience:** indie and game developers building *digital* collectibles. Every trade-off below resolves in their favour when audiences conflict.

### In scope for v1

Content authoring · pack definitions · pack opening · rarity and distribution · deterministic randomness · collection queries.

### Deliberately out of scope

| Excluded | Rationale | Optionality preserved? |
|---|---|---|
| Gameplay (decks, zones, turns, rules) | 10× the domain; would force cards to become behaviour carriers | Yes — `Fortuitous.Play` remains possible because `Card` stays data-shaped |
| Trading / marketplaces / ownership transfer | Requires core to own mutation and transactions, contradicting persistence-agnosticism | Yes — instance identity is meaningful enough to transfer later |
| Serial/mint numbering (`#47 of 500`) | Requires stateful, contended, persistent sequence allocation in core | Yes — layerable on instance identity |
| **Individually identifiable instances** (§2.4) | Every collection query must handle two shapes at once; the read interface would carry that cost before any consumer had asked for it | Yes — additive to a count-based interface |
| Presentation / reveal ceremony | Inherently UI; core cannot know the medium | Yes — provenance gives UI everything it needs |
| Persistence / storage | Core defines queries, never storage | Yes — by design |

**The line:** core is opinionated about *collectible economy* concerns and silent about everything game-specific. This is what keeps `Fortuitous.Play` genuinely optional.

---

## 2. Domain model

### 2.1 Card is a *printing*

A `CardDefinition` represents a **specific printing in a specific set** — not an abstract card. This follows the established data sources (Scryfall, MTGJSON, Pokémon TCG API), and is forced by a simple fact: **set-specific data exists.** The same card can be common in one set and uncommon in another, so rarity, collector number, and art belong to the printing.

- Membership in a primary set is **1:1**.
- Cards additionally carry **arbitrary tags** for cycles, subsets, promos, and chase groupings.
- Pack pools draw from printings, never from abstract cards.

### 2.2 Variants are separate definitions

Foil, reverse holo, alternate art, and parallels are each **their own `CardDefinition`** with their own id, rarity, and pack-slot eligibility.

**Why not an orthogonal Card × Variant axis:** the matrix is *sparse*. Alternate-art cards often exist only in foil; many cards have no reverse-holo printing; a 1-of-1 parallel has no base counterpart. An orthogonal axis immediately requires a "which combinations legally exist" table — at which point you have separate definitions again, with extra indirection and a Cartesian product you must constantly subtract from.

Each definition carries a **variant descriptor** so the framework can still answer "any finish?" and "master set complete?" without a second dimension. Authoring-time duplication is solved by a **variant generator**, not by the runtime model.

### 2.3 Abstract card grouping

`CardDefinition` carries an **optional, typed `AbstractCardId`**. One flat link — every definition (each set × each finish) points directly at one abstract identity. Reprints and variants use the *same* mechanism; they are the same relationship in different clothes.

Omitted content costs nothing. Digital games that print each card once may never populate it.

### 2.4 Fungible vs individually identifiable

> **REVISED 2026-08-29 — deferred to post-v1.** The original decision was that fungibility is chosen **per card definition**: commons fungible, a `/10` parallel in the same set individually tracked, with instance identity as an opaque unique id and no per-instance property bag. That decision stands as the eventual design; what changed is *when*.

**v1 is fungible-only.** A collection is a count per printing. Instance identity is not modelled, and `CardDefinition` carries no fungibility flag.

**Why the deferral, and why now rather than later.** The original decision's own stated consequence was the deciding factor: *a collection holds a mixed bag, and every query must handle both shapes*. That cost lands almost entirely on the **collection read interface** (§6) — the one piece of the design a consumer must implement themselves, over storage the library will never see. Shipping that interface in two shapes, for a capability no consumer has yet asked for, is a cost paid by everyone to serve a case nobody has demonstrated.

The alternative was to build instances in v1 precisely *because* §6 had just gone public and changing it later would break consumers. That argument is real, and it is why this was decided rather than left to drift. It loses to a simpler observation: **going from counts to counts-plus-instances is additive.** A `GetOwned` that returns counts does not become wrong when instances arrive; it becomes the fungible half of a wider surface. Whereas a v1 that ships both shapes can never go back to one.

**The cost accepted.** A product that genuinely needs `/10` parallels tracked individually cannot model them in v1 — it must treat them as fungible printings and layer identity itself. That is a real product, and M5 may well find one. If it does, this is revisited with evidence, which is what M5 is for.

**What must not happen meanwhile:** nothing in v1 may assume a printing is *only* ever a count. Provenance already returns a card per slot rather than a tally, which is the shape instances would need.

### 2.5 Rarity is a label, not a probability

Cards carry a **rarity label**; pull probability lives in **pack slots**.

An MTG rare is not rare because the card carries a low weight — it is rare because the pack has one rare slot and ten common slots, and rares are roughly uniform *within* that slot.

Consequences:
- The same card can be common in a starter pack and rare in a premium pack.
- Rebalancing pack maths **never touches card data**.
- Rarity tiers are **open / user-defined**, never a fixed enum.

#### Ordering: a declared ladder plus off-ladder tiers

Checked against real products, **the main ladder is a total order and side tiers sit off it entirely** — MTG runs common < uncommon < rare < mythic while "special"/"bonus" aren't on that ladder at all, and Pokémon has several high-end tiers that genuinely aren't ordered against each other.

So:

- **The catalogue declares an ordered rarity ladder.** The progression lives in one reviewable place, and inserting a tier is a single edit rather than a renumbering.
- **Tiers absent from the ladder are unranked** — legitimate rarities that simply don't participate in ordering.
- **Comparison filters ("rare or better") match only ranked tiers.** An unranked tier **never** satisfies a comparison filter; a slot wanting promos must name them explicitly.

The last rule is deliberately conservative: a promo can never leak into a slot that didn't ask for it by name. The accepted cost is that a slot meaning "anything good" silently excludes side tiers — this needs to be prominent in the docs.

A per-catalogue ladder doesn't prevent sets from differing: an older set with no mythics simply has no cards at that tier.

### 2.6 Consumer data lives in side tables

Core carries **no** consumer data. Art references, stats, flavour text, and game-specific fields live in consumer-owned side tables keyed by `CardId`.

Rejected alternatives: string property bags (stringly-typed, fights the opinionated core) and `CardDefinition<TData>` (the type parameter metastasises through pools, slots, packs, results, and the collection interface).

**Bonus consequence:** every field on `CardDefinition` is now core-owned and stably typed, which makes content fingerprinting technically viable (see §7).

---

## 3. Identity

### 3.1 Representation

`CardId` is a **string-backed opaque value type** with **ordinal** comparison. Ids are **globally unique** across the catalogue.

Core fixes *representation and comparison*; it does **not** mandate a *format*. Natural keys (`charizard`) and UUIDs (`0192f5c3-…`) are both valid, and may coexist in one catalogue.

**Rationale:** the identity concerns that motivate UUIDs — rename-safety, index locality — are *persistence* concerns, and core owns no persistence. Core should not own persistence policy either.

> **Ordinal comparison is mandatory.** .NET's default string comparison is culture-sensitive. Culture-sensitive ordering of pool members would produce different results under different locales, silently breaking the determinism contract in §5.

### 3.2 What core cannot guarantee

Rename-safety and global uniqueness become properties of the **authoring policy the consumer adopts**. Core can validate and warn; it cannot prevent. This is the accepted cost of format-neutrality.

Guidance for consumers who persist collections: prefer opaque, time-ordered ids (UUIDv7/ULID) — random v4 GUIDs fragment clustered database indexes.

### 3.3 The real invariant: stability

The failure mode is not "you chose natural keys." It is **an id that a persisted collection references stops meaning what it meant**:

| Failure | Detectability |
|---|---|
| Rename / drift | Loud — lookups miss |
| Regeneration re-mint | Loud — everything misses |
| **Id reuse for a different card** | **Silent — collections hold the wrong card** |
| Semantic drift | Not detectable; convention only |

### 3.4 Aliases

`CardDefinition` carries **`previousIds`** — ids it was formerly known by. Renames become an explicit, reviewable fact rather than something to be inferred.

**Resolution is at runtime.** An ordinary catalogue lookup resolves a retired id transparently, so **persisted collections survive renames with no consumer work**. A separate explicit resolve call reports whether an id was redirected, so migration tooling can move stored data forward — and nobody else pays for that in the common path.

Rules:

- **No alias chains.** A definition lists *all* its previous ids, flat. Authors append; resolution stays O(1); no cycle detection or traversal.
- **Aliases never appear in pools.** Pools are built from canonical definitions with canonical ids, so aliases have **no determinism impact**.
- **Aliases are validated globally** at load time — against live ids *and* against other aliases.

> **Why this matters more than rename convenience.** That last rule buys the one failure mode that otherwise corrupts data silently. If `charizard` is retired and later reused for a *different* card, that is a collision between a live id and a registered alias — catchable with a dictionary lookup at load time. **Id reuse becomes a v1 load-time error rather than something only post-v1 manifest tooling could detect.**

Alias resolution is a **cold path**: pack opening never resolves ids (pools hold direct references, resolved once at load). Resolution happens when a consumer loads a persisted collection, so it never touches the determinism-critical selection loop.

The residual risk is behavioural: consumers may lean on redirection indefinitely instead of migrating. The explicit resolve API exists to make migration possible, not to make it mandatory.

---

## 4. Packs and openings

### 4.1 Pack structure

A pack is an ordered list of **slots**. Each slot draws from a filtered pool using integer weights. Slots are **independent** of one another, plus one first-class mechanic: **upgrade / replacement** ("the rare slot becomes a mythic 1-in-8").

**Cross-slot constraints are excluded.** "No duplicates in a pack" and "never two mythics" would turn generation into constraint satisfaction: it can fail, retry, and — critically — rejection sampling **skews the weights you authored** in ways that surprise people.

> **Escape hatch, not adopted:** when several slots draw from the *same pool*, drawing **without replacement** within that pool for one pack gives no-duplicates at O(n), cannot fail, and has exactly describable probability effects. This is a pool-level property, not a cross-slot rule. Available if needed later.

#### The visible consequence, and when the escape hatch gets revisited

Slot independence means **a pack can contain the same card several times** — three common slots sharing a pool can all produce the same common. Duplicate protection (§4.2) does not change this: it protects against what the player *already owned*, not against the pack in progress, because doing otherwise would be exactly the cross-slot constraint excluded above.

This is the most likely source of "surely that's a bug" reports, and it is deliberate.

**Decided: defer adoption to M5, and record the trigger rather than the intuition.** The escape hatch is an *opt-in pool property*, which makes adopting it additive — no existing signature changes — so no API-locking deadline forces the decision early. What is missing is evidence: nobody yet knows whether real products need it.

**The trigger.** Adopt without-replacement if M5 finds **either** of:

1. a real product whose published pack structure cannot be reproduced without it — the product guarantees distinct cards within a slot group; or
2. a simulated pull-rate comparison where within-pack repetition is what puts the simulation outside the product's published odds.

Absent both, v1 ships without it and documents within-pack duplicates as expected behaviour.

> **RESOLVED 2026-08-29 — condition (1) fired; adopting.** A Magic booster cannot deal the same common twice: commons come off a print sheet, and duplicates occur only as manufacturing errors. Modelling *Bloomburrow* produced a duplicate common in **23.2% of packs** — the birthday problem over 81 commons in 7 slots, matching its closed form to within a fifth of a point. The engine did exactly what this section specifies, and what this section specifies does not match the category's default product.
>
> Condition (2) did **not** fire, because Wizards publishes nothing about commons and the duplicates move no published rate. Had the trigger been written with only condition (2) — the more obvious of the two — this would have been missed entirely. Worth remembering when writing the next trigger.
>
> Cross-slot constraints stay excluded; this is the pool-level property described above, and it remains opt-in. Scheduled as ROADMAP M5.1. Full evidence in [M5-FINDINGS.md](M5-FINDINGS.md).

### 4.2 Opening is a pure function

```
open(packDefinition, context, rng) → OpeningResult
```

Pity counters, owned-collection state, and bad-luck protection arrive as an **explicit `OpeningContext` input**. State remains the caller's problem; determinism, replayability, and parallelism are preserved. Standard pity and duplicate-protection rules ship as context-reading policies.

**State goes out as well as in.** Counters advance during an opening, so the result carries them back out (`UpdatedPityCounters`); the engine holds nothing between openings. A caller who ignores them leaves the guarantee frozen at its first attempt, which is indistinguishable from bad luck.

**Pity thresholds count attempts, not packs.** An attempt is one slot resolving an upgrade that carries the rule. A pack with two slots sharing a counter key advances it twice, so "guaranteed at 12" is not "guaranteed every 12 packs" unless the pack has exactly one such slot. Attempts are the honest unit — the alternative would make a guarantee depend on a pack's shape rather than on the rule.

**Counter keys are free strings, and a pack must be able to declare them.** Keys are addressed by name rather than by slot so that several slots, and several products, can deliberately share one guarantee — and because a counter outlives any particular pack definition in the caller's storage. The cost is a silent failure mode: a key that does not match what was persisted reads as zero misses forever, which again looks exactly like bad luck.

> **Decided:** a pack exposes the counter keys it uses, so a consumer can validate them against storage at load time. Core cannot *prevent* a mismatch — absence is legitimate for a new player, so the engine can never throw on it — but it can make the mismatch checkable, which is the posture §3.2 already takes toward id stability. The rejected alternative was deriving keys structurally from pack and slot names: that removes typos, but renaming a pack or a slot then silently orphans stored progress, trading one silent failure for a worse one.

**Duplicate protection is context-level and applies to every slot.** Policies read the context, and whether a product softens duplicates is a fact about the player, not about the pack. A per-slot opt-out — "the rare slot is protected, commons are not" — is a real product shape and would be a **new design decision**, not a tweak: it moves the policy back onto the pack definition, where this section deliberately does not put it.

### 4.3 Result carries provenance

`OpeningResult` returns the cards **plus how each was obtained**: source slot, pool, whether an upgrade fired and whether it was a roll or a pity rule, and what duplicate protection did to the draw.

This serves reveal sequencing, analytics, audit trails, and "why did I get this?" debugging — **without core owning any presentation**. Result order is **authoring/slot order**; core defines no reveal ordering.

Provenance answers *why this card*. The **replay record** (§5.4) answers a different question — *what would I need in order to produce this opening again* — and the two are deliberately separate: one is for players and analytics, the other is for verification.

### 4.4 Odds authoring

The model stores **integer weights**. Authoring accepts designer-friendly `1 in N` forms and converts losslessly at load time, round-tripping for display.

---

## 5. Randomness and determinism

### 5.1 Contract

> **Same seed + same content + same algorithm version + same context → same result**, across processes, platforms, and machines.

The algorithm version **travels with persisted seeds** so the PRNG can evolve without invalidating old replays. §5.4 defines what carries it.

> **REVISED 2026-08-29 — the context is named in the contract.** The original wording was *seed + content + algorithm version*, written before `OpeningContext` carried anything. Duplicate protection reshapes a pool before the selection roll, which changes the pool's total weight and therefore the bound handed to the generator — so the same seed under a different collection is legitimately a different opening. The context was always an input; the contract now says so, because a consumer reading the old wording would conclude a seed alone is sufficient to replay, and it is not.

### 5.2 Own PRNG

Core ships a small, specified, version-stable PRNG (xoshiro/PCG-class) behind a **pluggable interface**.

> **`System.Random` is not a safe foundation.** Microsoft's documentation explicitly declines to guarantee that a *seeded* `Random` produces the same sequence across .NET versions — the algorithm is implementation-defined. Seeded instances have retained the legacy algorithm in practice, but that is observed behaviour, not a contract. A consumer persisting a seed to replay or server-verify an opening months later would be relying on something Microsoft has reserved the right to change.

### 5.3 Implementation rules (codebase-wide discipline)

These are not style preferences — violating any of them silently breaks the §5.1 contract and will pass every test on the developer's own machine:

1. **Integer weights and integer arithmetic in the selection path.** JIT-level FMA contraction, vectorisation, and `Math` intrinsics can differ across platforms; a weight comparison near a boundary would resolve differently on ARM than x64.
2. **No unordered iteration anywhere in selection.** `HashSet`/`Dictionary` enumeration order leaking into pool ordering breaks reproducibility.
3. **Ordinal string comparison only.** See §3.1.

These belong in the contributor documentation.

### 5.4 The replay record

Server-side verification is a stated use case, and §5.1 now needs four things reproduced, not three. Two of them are the caller's by construction — the pack definition and the seed — but the other two are known only to the engine at the moment it runs.

**Decided: the result reports what the opening actually used.** Specifically:

- the **algorithm id** of the random source that produced it, so a replay can refuse rather than silently diverge when the PRNG has moved on;
- the **ownership snapshot** it actually read — the `OwnedCards` per pool, not the player's whole collection; and
- the **pity counters as they stood when it read them** — the inputs, not the outputs.

> **The third element was added during M3, not decided here first.** The original decision named two. Implementing it exposed that they are not sufficient: an opening that fires a pity guarantee cannot be reproduced from algorithm and ownership alone, because the counter it read is what decided the outcome. `UpdatedPityCounters` records what the counters *became*, which is what the next opening needs — not what this one saw. The same argument that justifies the ownership snapshot applies unchanged: the relevant subset is small, bounded by the keys the pack declares, and without it the record is not actually a replay record.

The snapshot matters more than it first appears. Reproducing an opening naively means reproducing *the entire collection as it stood*, which is unbounded and, for a mature player, absurd to persist per opening. But the engine only ever asks about the cards in the pools it touched, so what actually influenced the outcome is small and bounded by pack size. Recording it turns replay from "snapshot the player" into "store a handful of ids".

**This does not make core own persistence.** It returns data and stops, exactly as provenance does (§4.3). What a consumer stores, where, and for how long remains entirely theirs — §11.2 is intact.

**Consequence for the PRNG interface.** The engine receives an `IRandomSource`, not a seed, so it cannot report a seed and will not try to — a caller who wants to replay must persist the seed alongside the record. It *can* report an algorithm id, which means the id becomes part of the random-source interface rather than a constant on one implementation. Test doubles report their own id, which is a feature: a result stamped as scripted is visibly not a replayable one.

> **Not adopted: a sealed "replay envelope" type.** Bundling pack id, seed, algorithm, context and result into one serializable record is the obvious next step and is deliberately not taken. It would require core to have opinions about how packs and players are identified in the consumer's system — which is persistence policy, and §11.2 says core owns none. The record hands back the pieces; assembling them is the consumer's.

---

## 6. Collections

Core defines **only the read/query surface the engine itself needs**: given the printings in a pool, which does the player own, and how many. The consumer implements it over their own storage. Core ships no storage and owns no ownership state.

> **REVISED 2026-08-29 — narrowed to match what shipped.** The original wording promised three questions — "do you own X", "how many", "which of this set". The first two are what duplicate protection needs and what `ICardCollection` answers. **"Which of this set" was never implemented**, and on inspection it is not a question the *engine* ever asks — it is a question a consumer's UI asks about its own storage, which the consumer can answer directly without routing through an interface designed for the selection loop. It is removed rather than built, under §11.1: discover extension points, don't design them. The console example computes set completion from the catalogue and its own storage, which is the shape this predicts.

> **The interface must be bulk-shaped.** If duplicate protection asks "do I own this?" once per candidate per slot, that is an N+1 against the consumer's database, executed inside the selection loop. The interface hands back the owned-id set for a pool **once**, not per card.

**v1 is count-shaped**, per §2.4: a collection is a count per printing, and instances are post-v1. The eventual mixed-bag interface is additive to this one, which is the reason the deferral is safe.

> **Implementations must be pure reads, and core cannot enforce it.** The engine calls `GetOwned` during an opening. A collection that mutates under a running opening — or differs between two calls in one opening — breaks replayability with no signal, and ASP.NET Core is a stated integration target where concurrent openings are routine. This sits in the same class as §3.2: core can document and warn, it cannot prevent. A consumer wanting a hard guarantee should hand the engine an immutable snapshot rather than a live repository.

---

## 7. Validation and content stability

### 7.1 Load time — fail on errors, warn on suspicions

Load-time checks can only see *inside* one catalogue.

**Errors (throw):** duplicate ids · malformed ids · broken base-card / abstract-card links · **alias collisions** (an alias matching a live id or another alias).
**Warnings (diagnostics):** ids differing **only by case** — a genuine footgun given ordinal comparison plus a global namespace.

The alias check is load-time **id-reuse detection** (§3.4) — the silent failure, caught in v1 without any tooling.

#### Two failure classes, two exceptions

A loaded document can fail in two unrelated ways, and conflating them would make both harder to act on:

- **The document is wrong** — an unknown schema version, a missing required field, a slot referring to a pool that does not exist. `Fortuitous.Json` raises `JsonContentException`, with the failing path attached, because a document of several hundred cards is undebuggable without one.
- **The content is wrong** — a duplicate id, an alias collision. That is `CatalogueValidationException`, raised by the *same code* that raises it for content authored in C#.

The split means a consumer can tell "your JSON is malformed" from "your content is contradictory" without matching on message text. More importantly, it keeps every domain rule in one implementation: a loader that re-checked duplicate ids itself would be a second copy of the rules, and the two would drift.

### 7.2 Build time — content manifest (post-v1)

**Stability is a property of a diff between two content versions, not of a single version.** No inspection of one catalogue can detect it; a baseline is required.

This is the same problem shape as `PublicAPI.Shipped.txt` in the Roslyn public-API analyzers, and package baseline validation in the SDK — and takes the same answer: **check in a baseline, diff it in CI.**

A checked-in manifest maps each shipped id to a fingerprint, enabling:

- **Removed id** → exact detection; should fail the build.
- **Same fingerprint under a new id** → catches rename *and* regeneration re-mint in one rule.
- **Same id, wildly different fingerprint** → probable reuse.

> **Scope reduced by the alias decision.** Declared renames (§3.4) are now facts, and id reuse is caught at load time. The manifest's remaining job is narrower: catching **undeclared** change — chiefly regeneration re-mint, where a generator silently mints fresh ids without recording aliases. Valuable, but no longer the only line of defence, which further justifies deferring it.

**OPEN:** fingerprint scope. Leading candidate is **set + name + variant**, treated as a **matching bucket rather than a key** (four Forests in one set share a fingerprint), with a waiver path for legitimate renames. Name-only collides across reprints; whole-definition causes alarm fatigue that trains people to bulk-accept.

**Deferred to post-v1** so the baseline format is not designed against a moving content schema.

---

## 8. Packaging

| Package | v1 | Target | Contents |
|---|---|---|---|
| `Fortuitous` | ✅ | `netstandard2.1` | Domain model, builder API, pack engine, PRNG, collection abstraction |
| `Fortuitous.Testing` | ✅ | — | Scripted RNG, outcome forcing, assertion helpers over provenance |
| `Fortuitous.Json` | ✅ | `netstandard2.1` | Content schema, source-generated converters, loader + validation |
| Content tooling | ✗ | — | Manifest baseline, verify command, CI recipe |
| `Fortuitous.Play` | ✗ | — | Gameplay, if ever |
| `Fortuitous.Trading` | ✗ | — | Transfer/marketplace, if ever |

**Core takes no serialization dependency.** Types are clean and attribute-free; `Fortuitous.Json` owns the schema and its versioning.

> **`Fortuitous.Json` targets `netstandard2.1`, not something higher.** The table originally permitted a higher target, on the reasoning that only core needed maximum reach. That reasoning does not survive contact with the actual use: a game loads its content, so a loader Unity and Godot cannot consume would leave the primary audience hand-writing their own — and core's whole target choice (§9) would buy them nothing. The M0 verification that the `System.Text.Json` source generator works on `netstandard2.1` exists for exactly this.

---

## 9. Platform constraints

**Core targets `netstandard2.1` only** — a single target, maximum reach, zero conditional compilation.

This is driven by the integration targets: **Unity** runs a .NET Standard 2.1 API profile (Unity 6's CoreCLR/.NET 8 work is still landing), and **Godot 4.2+** targets .NET 8. A `net10.0`-only core would be unusable in both — and game developers are the primary audience.

> The repository scaffold currently targets `net10.0`. **This must change before implementation begins.**

Consequences:

- No `Guid.CreateVersion7()`, no `Random.Shared`, no generic math. *The own-PRNG decision (§5.2) absorbs most of this.*
- `IsExternalInit` polyfill required for `init` accessors and `record` types.
- **IL2CPP/AOT rules out reflection-based serialization** — `Fortuitous.Json` must use **source-generated** `System.Text.Json` contexts. This is a v1 design constraint, not a later optimisation.
  > **Verified during M0.** The `System.Text.Json` package targets `netstandard2.0`/`2.1` and its source generator works there — **but only with `LangVersion` 9 or greater.** A `netstandard2.1` project defaults to **C# 8.0**, and the generator fails with `SYSLIB1221` under that default. `Directory.Build.props` sets `LangVersion=latest` for exactly this reason; removing it would break M4.
  >
  > **REGRESSED between M4 and M6, silently, and it is worth recording how.** M4 wired the generated context in the obvious way: hand-built `JsonSerializerOptions` carrying `TypeInfoResolver = Default`. Those initializers run *before* the generator's lazy `Default` is populated, so the resolver was assigned **null** — and `System.Text.Json` substitutes the reflection-based `DefaultJsonTypeInfoResolver` on first use. Every test passed. Round trips were byte-identical against the golden files. The package would have failed on the first IL2CPP build, and nothing short of a device build could have said so.
  >
  > Two things follow. **The constraint needed a test, not a verification** — M4's check was an inspection, and an inspection is a fact about the day it happened. `PlatformConsumptionTests` now checks the resolver actually in use *after* real work, because the substitution happens on first use rather than at configuration, so inspecting a configured options object proves nothing. And **the safe form is to name a generated `JsonTypeInfo` at the call site** and put every setting on `[JsonSourceGenerationOptions]`: there is then no options object to lose a resolver. A source audit forbids the package from building one. See [PLATFORMS.md](PLATFORMS.md).
- Core permanently forgoes modern BCL performance features.

`Fortuitous.Json` and tooling packages may target higher independently.

### Integration-driven requirements

| Integration | Requirement |
|---|---|
| Unity / Godot | AOT/IL2CPP-safe, no reflection-heavy patterns, allocation-conscious hot paths |
| ASP.NET Core | DI-friendly construction, thread-safe catalogues, serializable opening records |
| Real-world importers | Content schema must survive messy real data (Scryfall, Pokémon TCG API) |
| Simulation | Allocation-light openings, high throughput |

---

## 10. Performance posture

**Rich results in v1; a low-allocation path only if benchmarks justify it.**

There is a known tension: simulation wants millions of openings per second, but per-slot provenance allocates per pack. The decision is to build the clear API first and optimise on measurement. If a buffer/callback-based path is added later, **it must be behaviourally identical to the rich path — divergence would be a determinism bug.**

**M2 widened the gap, and there is no baseline to see it with.** Duplicate protection reshapes a pool before a draw, allocating a new pool and entry list *per protected slot* — so three common slots sharing one pool rebuild the same reshaped pool three times, from one cached ownership snapshot. That is redundant rather than merely expensive, and it is known now rather than discovered later. It is deliberately **not** fixed ahead of M6: §10's whole posture is that optimisation follows measurement, and fixing it now would establish exactly the habit this section exists to prevent. It is recorded as a benchmark target so the first measurement has something to confirm.

> **MEASURED 2026-08-30 (M6).** Full numbers and method in [BENCHMARKS.md](BENCHMARKS.md); the two findings that change decisions:
>
> **The low-allocation path is not justified, and that question is now closed.** An unprotected opening of an eleven-slot booster over 261 printings costs **702 ns and 1.6 KB** — roughly 1.4 million packs per second on one core. The tension this section opens with, between simulation throughput and per-slot provenance, does not appear in the measurement. Per-slot provenance is not what costs anything.
>
> **The redundant rebuild is real and is about a third of the cost of a protected opening.** Duplicate protection takes an opening to 34.5 µs and 56 KB. Holding the pack fully protected and varying only how many slots share the common pool — one against seven — isolates the redundancy at **~2.3 µs and ~3.4 KB per repeated rebuild**, or ~38% of the time and ~36% of the allocation. The suspicion recorded above was correct in kind and larger in degree than "redundant rather than merely expensive" suggests.
>
> **The fix is unblocked but not taken here.** Caching the reshaped pool per pool within one opening returns the same pool the code already builds, so it cannot change behaviour — but it sits in the selection path, where a divergence would be a determinism bug rather than a performance regression, and the golden files are what would catch one. M6's deliverable was the baseline. Making the change is its own decision, to be recorded on its own terms rather than folded into the milestone that established the number.

---

## 11. Design principles

1. **Discover extension points; don't design them.** Extensibility is cheap to add and expensive to remove once public.
2. **Core owns no persistence, and therefore no persistence policy.**
3. **Purity over convenience.** State is an explicit input, never hidden.
4. **Determinism is a public contract**, not an implementation detail.
5. **Opinionated about the collectible economy; silent about gameplay.**

---

## 12. Open questions

| # | Question | Blocks |
|---|---|---|
| 1 | Whether `AbstractCardId` needs its own **stability rules** (aliases cover `CardId`; abstract ids are currently unprotected) | v1 |
| 2 | Manifest **fingerprint scope** | Post-v1 tooling |
| 3 | Whether duplicate protection needs a **per-slot opt-out** (§4.2). M5 could not answer it: a physical booster has no collection-aware protection at all, so the trigger could never fire against one. **Trigger re-scoped** — the evidence must come from a *digital* product with published duplicate rules | Before 1.0 |

> **Both remaining questions survived M6, and neither is blocked on M6's work.** M6 froze the public API, and a checked-in listing (`tests/Fortuitous.Tests/PublicApi/*.approved.txt`) now makes any widening a deliberate edit. Question 1 would add an optional property and question 3 an optional argument, so both are **additive to the frozen surface** and can be answered after it without breaking a consumer. They still block a 1.0 *tag*; they no longer block the API review.

**Resolved:** PRNG algorithm choice (§5.2, M0) · card id aliases (§3.4) · rarity ordering (§2.5) · fungibility scope (§2.4) · replay record (§5.4) · collection surface (§6) · **within-pack duplicates (§4.1, M5 — adopting without-replacement)** · **`CardFilter` variant and tag axes (M6 — added; see below)**.

> **RESOLVED 2026-08-30 (M6) — added, as four axes rather than a predicate.** M5 established the need (Findings 2 and 3); what M6 had to settle was the shape. `CardFilter` gains `Variant(params string[])`, `WithoutVariant()`, and `Tagged(params string[])`, governed by the same rule as the existing methods: each call adds an *alternative* within its own axis, and the four axes are ANDed.
>
> **A general predicate was rejected.** `Func<CardDefinition, bool>` would cover every case including ones nobody has, and would take the filter out of the JSON schema entirely — a filter that can only be written in C# is not a filter a content pipeline can author, which is where M5 actually felt the pain. The declarative form round-trips through `Fortuitous.Json` unchanged.
>
> **Two things deliberately not added.** There is no `AnyVariant()`: naming the descriptors covers every case observed, and "any treatment at all" is speculative. And tags are **ORed only** — a printing carrying *both* of two tags cannot be asked for. Every method on the type adds an alternative, and an AND-ing tag method would be the single exception to the rule that makes the type readable. If a product needs it, that is a new decision (§11.1).

---

## 13. Decision log

Decisions revisited after the initial design discussion. Each is recorded in place with its full reasoning; this is the index.

| Date | Decision | Section | Direction |
|---|---|---|---|
| 2026-08-29 | Individually identifiable instances deferred to post-v1; v1 is fungible-only | §1, §2.4 | **Revised** — reverses a binding v1 decision |
| 2026-08-29 | Within-pack duplicates stay possible; without-replacement deferred to M5 against a recorded trigger | §4.1 | Confirmed, with a trigger attached |
| 2026-08-29 | Pity thresholds count *attempts*, not packs | §4.2 | New — documents shipped behaviour |
| 2026-08-29 | Packs expose their pity counter keys so consumers can validate; structural keys rejected | §4.2 | New |
| 2026-08-29 | Duplicate protection stays context-level; a per-slot opt-out is a new decision, not a tweak | §4.2 | Confirmed |
| 2026-08-29 | The context is named in the determinism contract | §5.1 | **Revised** — the original wording predates a non-empty context |
| 2026-08-29 | Results report the algorithm id and the ownership snapshot they read; no sealed replay envelope | §5.4 | New |
| 2026-08-29 | Collection surface narrowed to what the engine asks; "which of this set" removed unbuilt | §6 | **Revised** — the doc promised more than shipped |
| 2026-08-29 | M2's redundant pool reshaping recorded as a benchmark target, not fixed ahead of measurement | §10 | Confirmed |
| 2026-08-29 | Replay record also carries the pity counters an opening read; two elements were not sufficient | §5.4 | Extended during M3 |
| 2026-08-29 | `Fortuitous.Json` targets `netstandard2.1`, not a higher framework | §8 | **Revised** — "Higher OK" would have excluded Unity from loading content |
| 2026-08-29 | Document errors and content errors raise different exceptions | §7.1 | New |
| 2026-08-29 | Unknown JSON properties are rejected rather than ignored | §7.1 | New |
| 2026-08-29 | Writing normalises pools to explicit entries; round-tripping preserves behaviour, not authoring shape | §8 | New |
| 2026-08-29 | Draw-without-replacement adopted as an opt-in pool property, on M5 evidence (23.2% duplicate commons) | §4.1 | **Reversed by evidence** — the escape hatch is taken |
| 2026-08-29 | `CardFilter` needs variant and tag axes; today no product with foils can use it | §12 | New — M5 finding |
| 2026-08-29 | Per-slot duplicate-protection trigger re-scoped: a physical product can never answer it | §12 | Corrected |
| 2026-08-30 | `IRandomSource` asks only for a bounded draw; raw `Next()` moves to the `RandomSource` base class | §5.2, M6 | **Revised** — an interface member implementations could legitimately refuse |
| 2026-08-30 | `OpeningResult`, `OpenedCard`, `CardPool` and `PoolEntry` constructors are internal; engine outputs cannot be fabricated | §11.1, M6 | New |
| 2026-08-30 | `Fortuitous.Json`'s schema DTOs are internal; the committed schema is the JSON document, not fifteen C# classes | §8, M6 | New |
| 2026-08-30 | `CardFilter` gains variant and tag axes as declarative alternatives; a general predicate and an AND-ing tag form both rejected | §12 Q4, M6 | **Resolved** — M5 evidence, M6 shape |
| 2026-08-30 | The public surface of every shipped assembly is pinned to a checked-in listing, diffed like the golden files | §7.2 shape, M6 | New |
| 2026-08-30 | Source-generated serialization is enforced by test, after a silent regression to reflection went undetected from M4 to M6 | §9 | **Corrected** — the constraint was verified once, not guarded |
| 2026-08-30 | Low-allocation opening path **not** justified: an unprotected opening is 702 ns / 1.6 KB. Question closed | §10 | **Resolved by measurement** |
| 2026-08-30 | The redundant reshaped-pool rebuild measured at ~38% of a protected opening; fix unblocked, deliberately not taken inside M6 | §10 | Confirmed, with a number |
