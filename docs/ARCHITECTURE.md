# Fortuitous — Initial Architecture

**Status:** Draft, pre-implementation. Decisions below were agreed during design discussion and are binding for v1 unless explicitly revisited. Items marked **OPEN** still need a decision before v1 ships.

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

The choice is made **per card definition**, not per project. Commons can be fungible while a `/10` parallel in the same set is individually tracked — matching how real products behave.

- Instance identity is an **opaque unique id only**. No serial numbers, no per-instance property bag.
- **Consequence:** a collection holds a mixed bag — count-based and instance-based entries — and every query must handle both shapes.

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

### 4.2 Opening is a pure function

```
open(packDefinition, context, rng) → OpeningResult
```

Pity counters, owned-collection state, and bad-luck protection arrive as an **explicit `OpeningContext` input**. State remains the caller's problem; determinism, replayability, and parallelism are preserved. Standard pity and duplicate-protection rules can ship as context-reading policies.

### 4.3 Result carries provenance

`OpeningResult` returns the cards **plus how each was obtained**: source slot, pool, and whether an upgrade or pity rule fired.

This serves reveal sequencing, analytics, audit trails, and "why did I get this?" debugging — **without core owning any presentation**. Result order is **authoring/slot order**; core defines no reveal ordering.

### 4.4 Odds authoring

The model stores **integer weights**. Authoring accepts designer-friendly `1 in N` forms and converts losslessly at load time, round-tripping for display.

---

## 5. Randomness and determinism

### 5.1 Contract

> **Same seed + same content + same algorithm version → same result**, across processes, platforms, and machines.

The algorithm version **travels with persisted seeds** so the PRNG can evolve without invalidating old replays.

### 5.2 Own PRNG

Core ships a small, specified, version-stable PRNG (xoshiro/PCG-class) behind a **pluggable interface**.

> **`System.Random` is not a safe foundation.** Microsoft's documentation explicitly declines to guarantee that a *seeded* `Random` produces the same sequence across .NET versions — the algorithm is implementation-defined. Seeded instances have retained the legacy algorithm in practice, but that is observed behaviour, not a contract. A consumer persisting a seed to replay or server-verify an opening months later would be relying on something Microsoft has reserved the right to change.

### 5.3 Implementation rules (codebase-wide discipline)

These are not style preferences — violating any of them silently breaks the §5.1 contract and will pass every test on the developer's own machine:

1. **Integer weights and integer arithmetic in the selection path.** JIT-level FMA contraction, vectorisation, and `Math` intrinsics can differ across platforms; a weight comparison near a boundary would resolve differently on ARM than x64.
2. **No unordered iteration anywhere in selection.** `HashSet`/`Dictionary` enumeration order leaking into pool ordering breaks reproducibility.
3. **Ordinal string comparison only.** See §3.1.

These belong in the contributor documentation.

---

## 6. Collections

Core defines **only the read/query surface** it needs — "do you own X", "how many", "which of this set" — as an interface the consumer implements over their own storage. Core ships no storage and owns no ownership state.

> **The interface must be bulk-shaped.** If duplicate protection asks "do I own this?" once per candidate per slot, that is an N+1 against the consumer's database, executed inside the selection loop. The interface hands back the owned-id set for a pool **once**, not per card.

---

## 7. Validation and content stability

### 7.1 Load time — fail on errors, warn on suspicions

Load-time checks can only see *inside* one catalogue.

**Errors (throw):** duplicate ids · malformed ids · broken base-card / abstract-card links · **alias collisions** (an alias matching a live id or another alias).
**Warnings (diagnostics):** ids differing **only by case** — a genuine footgun given ordinal comparison plus a global namespace.

The alias check is load-time **id-reuse detection** (§3.4) — the silent failure, caught in v1 without any tooling.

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
| `Fortuitous.Json` | ✅ | Higher OK | Content schema, source-generated converters, loader + validation |
| Content tooling | ✗ | — | Manifest baseline, verify command, CI recipe |
| `Fortuitous.Play` | ✗ | — | Gameplay, if ever |
| `Fortuitous.Trading` | ✗ | — | Transfer/marketplace, if ever |

**Core takes no serialization dependency.** Types are clean and attribute-free; `Fortuitous.Json` owns the schema and its versioning.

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
| 1 | Exact **PRNG algorithm** choice and specification | v1 implementation |
| 2 | Whether `AbstractCardId` needs its own **stability rules** (aliases cover `CardId`; abstract ids are currently unprotected) | v1 |
| 3 | Manifest **fingerprint scope** | Post-v1 tooling |

**Resolved:** card id aliases (§3.4) and rarity ordering (§2.5) — both former v1 blockers.
