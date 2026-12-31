# Fortuitous — Architecture

**Status:** Live, and checked against the code on 2026-12-31. Everything here is built unless it says otherwise; [ROADMAP.md](ROADMAP.md) has what remains. Decisions below are binding for v1 unless explicitly revisited. One item is still **OPEN** (§12), and it does not block `1.0.0`.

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
| Serial/mint numbering (`#47 of 500`) | Requires stateful, contended, persistent sequence allocation in core | Yes — and used: `Fortuitous.Minting` does it outside core (M17) |
| **Which individual copies a player owns** (§2.4) — a printing can declare its print run since M12 | Every collection query must handle two shapes at once; the read interface would carry that cost before any consumer had asked for it | Yes — additive to a count-based interface |
| Presentation / reveal ceremony | Inherently UI; core cannot know the medium | Yes — provenance gives UI everything it needs |
| Persistence / storage | Core defines queries, never storage | Yes — and used: `Fortuitous.Storage` does it outside core (M14) |
| Pack prices and currency | What a pack costs is a fact about a game's economy, not about the pack | Yes — and used: `Fortuitous.Economy` does it outside core (M20) |

**The line:** core is opinionated about *collecting* (cards, packs, odds, what a player owns) and silent about everything game-specific. This is what keeps `Fortuitous.Play` genuinely optional.

---

## 2. Domain model

The vocabulary used here, in error messages and in the API is defined in one place:
[GLOSSARY.md](GLOSSARY.md).

### 2.0 `Catalogue` is the aggregate root

A `Catalogue` is the consistency boundary for content. **Every rule that involves more than one
card is checked when a catalogue is built, and nowhere else.** That is what lets everything
downstream — pools, packs, openings, the JSON loader — trust the content without checking it again.
A pool resolves its cards against a built catalogue, and the loader hands its content to the same
builder that code-first content uses.

Its invariants, enforced in its constructor and raised as `CatalogueValidationException`:

1. **Set ids are unique.**
2. **A printing belongs to the set it was authored into.**
3. **Card ids are unique across the catalogue**, not just within a set (§3.1).
4. **A previous id is never the live id of another card.** This is id-reuse detection, and the one
   failure that would otherwise silently corrupt persisted collections (§3.4).
5. **A previous id is claimed by at most one card.**

Rules about a single value belong to that value's type: a blank id, an uninitialised rarity, or a
rarity listed twice on the ladder is refused when the value is constructed, before a catalogue
exists. Suspicious but legal content is reported as a `CatalogueDiagnostic`, not refused:
`CaseOnlyIdCollision`, `CaseOnlyAbstractCardCollision`, `RarityNotOnLadder`.

**Adding a cross-card rule means adding it here and in `Catalogue`'s constructor.** A check placed
anywhere else — in a builder, in the loader, in a pool — splits the consistency boundary. Content
built by the other route would then skip the check without anything noticing.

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

> **REVISED 2026-12-30 — a printing now declares its print run (M12).** `CardDefinition.PrintRun` is null for an ordinary card, or says that copies are told apart: `PrintRun.Unlimited`, or `PrintRun.Limited(500)`. It lives in core rather than in a side table because it is a published fact about the printing, like rarity, and because duplicate protection reads it (§4.2). Each printing states its own; a generated variant does not inherit one. **What has not changed:** a collection is still a count per printing, no opening produces a numbered copy, and core still never assigns one. That is `Fortuitous.Minting` (M17), outside core, because it allocates from shared, finite state. The reasoning below is the original deferral, and it still explains why §6 was not widened.

**A collection is a count per printing.** Which copies a player holds is not modelled.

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

#### The authoring surface is typed only *(added 2026-12-25)*

Every public authoring, filtering, pity, collection and assertion member takes the value type — `CardId`, `SetId`, `Rarity`, `VariantDescriptor`, `AbstractCardId`, `Tag`, `PityCounterKey` — and none has a string overload. Strings enter in exactly two places: a value type's constructor, and a JSON document. This **reverses M9 item 4**, which put `Rarity` overloads *beside* the string ones.

**Why remove rather than add.** While both forms exist, autocomplete offers the string one and examples get copied from it, so the typed one protects only the people who already knew to want it. And the choice had a deadline: adding a typed overload is possible forever, removing a string one is a major version after `1.0.0`.

**Why no implicit conversion from string.** It would restore every raw string while looking typed. `NoRawStringAuditTests` fails on one, and on any new string parameter that is not on its short list of labels.

**What stays text.** Pool, slot and pack names, because they only reach provenance and diagnostics; display names; and the content id, which is opaque by design (§5.4).

**Enums remain rejected**, for the reasons recorded at M9: `ToString()` casing, IL2CPP metadata stripping, and renames that silently change persisted text.

**The accepted cost** is a longer first example, because the names have to be declared before they are used. `Fortuitous.Generators` (§8) removes it for content authored in JSON.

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

> **Escape hatch, since adopted (M5.1, below):** when several slots draw from the *same pool*, drawing **without replacement** within that pool for one pack gives no-duplicates at O(n), cannot fail, and has exactly describable probability effects. This is a pool-level property, not a cross-slot rule.

#### The visible consequence, and when the escape hatch gets revisited

Unless a pool draws without replacement, slot independence means **a pack can contain the same card several times** — three common slots sharing a pool can all produce the same common. Duplicate protection (§4.2) does not change this: it protects against what the player *already owned*, not against the pack in progress, because doing otherwise would be exactly the cross-slot constraint excluded above.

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

> **BUILT 2026-08-30 (M5.1).** `CardPool.DrawsWithoutReplacement`, set through `CardPoolBuilder.WithoutReplacement()` or `"withoutReplacement": true` in a document. Three things are worth recording about how it landed, because each was a decision rather than an implementation detail:
>
> **It reshapes before the single roll, exactly as duplicate protection does.** Entries this pack has already taken are removed, then the one selection roll is taken against the reduced total. The alternative — draw, notice a repeat, draw again — is the rejection sampling this section excludes: it consumes a variable number of values, shifts every later draw, and skews the authored weights. Removal instead means the remaining odds are the authored ones renormalised over what is left, which is the "exactly describable probability effects" promised above. **The draw order of CONTRIBUTING §4 is untouched.**
>
> **Opt-in is what made it additive after the M6 API freeze.** Turning it on changes the pool's total weight before the roll, and therefore the bound handed to the generator — so it changes results for every seed drawing from that pool. Leaving it off changes nothing at all, which is why M5.1 could land after 1.0 readiness without invalidating a single persisted seed. All five pre-existing golden files are byte-identical across this change; a sixth pins the new behaviour under a non-empty context.
>
> **Exhaustion is a build-time error, not a runtime degradation.** A pack with more slots reaching a pool than the pool has entries would run out, so `PackDefinition` refuses it. Duplicate protection handles its analogous case at runtime — reporting `Exhausted` and drawing anyway — and that precedent deliberately does not transfer: protection depends on the *player's collection*, which core cannot see until an opening happens, while exhausting a without-replacement pool depends only on *content*, which is fully known when the pack is built. A fact knowable at build time is reported at build time (§7.1), and it costs no public API — a runtime fallback would have needed a new provenance value, permanent once shipped.
>
> **Verified against the product that triggered it:** the *Bloomburrow* simulation's duplicate-common rate falls from **23.197% to 0.000%** over 200,000 packs, with every published figure still reproduced.

#### Upgrades chain

A slot's upgrade may carry an upgrade of its own, so one slot can be several tiers deep:

```
rare  --1 in 8-->  mythic  --1 in 25-->  secret
       pity: 30              pity: 200
```

Until this existed a slot carried **exactly one two-way branch**, and the ordinary shape of a modern trading-card product had to flatten into a single weighted pool. That cost two things: every card reported the same pool in provenance, so a product could not tell a mythic pull from a secret one in its own analytics; and because `PityRule` hangs off `SlotUpgrade`, only one tier per slot could carry bad-luck protection — "guaranteed mythic every 30, guaranteed secret every 200" was not expressible at all.

> **BUILT 2026-08-31 (ROADMAP M11).** Five questions were recorded when the item was written, deliberately left open so the work would start from the problem rather than from a shape somebody liked. Each is answered here with the argument, not the preference.
>
> **Chain, not list.** `SlotUpgrade.Upgrade` nests; `PackSlot.Upgrades` was rejected. The chain reads the way the product does — "if it upgraded, it might upgrade again" — and, decisively, it keeps each tier's odds **relative to the tier below**, which is how published odds sheets are written. A flat list cannot say whether "1 in 25" means of all packs or of mythics, and the ambiguity would be resolved differently by each author reading it. The chain says one in twenty-five *mythics*, and nothing else.
>
> **A tier is reached when the tier below it fires, and one upgrade roll is consumed per tier reached.** This is the one change to a documented property, and it is the reason the item said the draw order "must be decided deliberately rather than fallen into". A chained slot consumes a *variable* number of upgrade rolls — between one and the chain's depth. That is still deterministic given the same inputs, which is what §5.1 promises; `NextBounded`'s rejection loop already consumes a variable number of raw draws for the same reason. What it is **not** is a draw taken conditionally on an outcome the engine has already decided, which is the thing CONTRIBUTING §4 forbids and which pity still obeys.
>
> **A slot with one upgrade consumes exactly one roll, as it always did.** The M5.1 precedent applies unchanged: a feature that invalidated persisted seeds to buy a shape nobody had asked for would not be worth having. All six golden files pinned before this change are **byte-identical** after it, and the seventh pins the new behaviour.
>
> **Pity is per tier, and counts attempts at that tier.** Each tier carries its own rule and its own counter key. §4.2's "attempts, not packs" rule is what settles the reading: an attempt at the second tier happens when the second tier is reached, so "guaranteed at 30" on a second tier means thirty mythics rather than thirty packs — which is consistent with that tier's odds already being relative to the tier below. A guarantee *below* still reaches the tier above it: "reached" means the lower tier fired, not that it fired on its roll, or a player whose protection finally paid out would be denied the tier above and the guarantee would be worth less than the same result arrived at by luck.
>
> **Two tiers of one chain may not share a counter key**, and that is a build-time error. Sharing a key *between slots* stays deliberate and documented (§4.2). Within one chain there is no coherent reading — the lower tier firing zeroes the counter, and the tier above writes it again inside the same slot resolution, so it records neither tier's misses. Knowable when the pack is built, therefore reported when the pack is built (§7.1).
>
> **Composition needed no new thinking**, exactly as predicted: whichever pool the chain lands on feeds the existing reshaping path — removal, then duplicate protection, then the single selection roll — unchanged. The chain decides *which* pool; it takes no part in what happens to that pool afterwards.
>
> **Additive throughout.** Four members added across two assemblies, nothing removed or changed: `SlotUpgrade.Upgrade` and its five-argument constructor, `OpenedCard.UpgradeTier`, and `OpeningResultAssert.UpgradedToTier`.

### 4.2 Opening is a pure function

```
open(packDefinition, context, rng) → OpeningResult
```

Pity counters, owned-collection state, and bad-luck protection arrive as an **explicit `OpeningContext` input**. State remains the caller's problem; determinism, replayability, and parallelism are preserved. Standard pity and duplicate-protection rules ship as context-reading policies.

**State goes out as well as in.** Counters advance during an opening, so the result carries them back out (`UpdatedPityCounters`); the engine holds nothing between openings. A caller who ignores them leaves the guarantee frozen at its first attempt, which is indistinguishable from bad luck.

**Pity thresholds count attempts, not packs.** An attempt is one slot resolving an upgrade that carries the rule. A pack with two slots sharing a counter key advances it twice, so "guaranteed at 12" is not "guaranteed every 12 packs" unless the pack has exactly one such slot. Attempts are the honest unit — the alternative would make a guarantee depend on a pack's shape rather than on the rule.

> **Read through an upgrade chain (§4.1), this rule settles the deeper tiers without needing a new one.** A tier is attempted when it is reached, and it is reached when the tier below it fires — so a guarantee on a second tier counts *mythics*, not packs, which is consistent with that tier's odds already being stated relative to the tier below. A slot can therefore advance two counters in one resolution, and in opposite directions: the lower tier firing zeroes its counter while the tier above misses and advances its own. `PackDefinition.PityCounterKeys` walks the whole chain for exactly this reason — a chain-blind implementation would hand a consumer half the keys, and the storage check below would pass while the deeper guarantee silently never arrived.

**Counter keys are free strings, and a pack must be able to declare them.** Keys are addressed by name rather than by slot so that several slots, and several products, can deliberately share one guarantee — and because a counter outlives any particular pack definition in the caller's storage. The cost is a silent failure mode: a key that does not match what was persisted reads as zero misses forever, which again looks exactly like bad luck.

> **Decided:** a pack exposes the counter keys it uses, so a consumer can validate them against storage at load time. Core cannot *prevent* a mismatch — absence is legitimate for a new player, so the engine can never throw on it — but it can make the mismatch checkable, which is the posture §3.2 already takes toward id stability. The rejected alternative was deriving keys structurally from pack and slot names: that removes typos, but renaming a pack or a slot then silently orphans stored progress, trading one silent failure for a worse one.

**Duplicate protection is context-level and applies to every slot.** Policies read the context, and whether a product softens duplicates is a fact about the player, not about the pack. A per-slot opt-out — "the rare slot is protected, commons are not" — is a real product shape and would be a **new design decision**, not a tweak: it moves the policy back onto the pack definition, where this section deliberately does not put it.

> **RESOLVED 2026-08-30 — decided rather than deferred again; v1 ships context-level protection and no opt-out.** The question had been parked twice: once behind M5's trigger, and once behind a re-scoped trigger naming a *digital* product with published duplicate rules. Nobody went looking, and **a question waiting on evidence nobody is gathering is not deferred, it is forgotten** — which is precisely the failure §12's trigger discipline exists to prevent. Parking it a third time would be the thing M5's own retrospective warned about.
>
> So it is settled on the argument. Duplicate protection describes the player, not the pack; that is the whole reason it lives on the context. Nothing observed so far contradicts it.
>
> **Deciding now costs almost nothing, which is what makes it safe to decide.** The opt-out's shape would be an *optional argument on a slot* — additive to the API frozen in M6. Shipping without it forecloses nothing: a product that needs it can be served in a minor release, and no consumer breaks.
>
> **What would reopen it:** a consumer whose product protects some slots and not others, asking for it. That is a better trigger than either of the previous two, because it names *a person asking* rather than a document somebody has to go and find — and M5 learned the hard way that a trigger nobody can fire is not a trigger.

**A limited printing is not a duplicate of itself** *(M12, 2026-12-30)*. Owning `#47 of 500` does not make `#48` a repeat, so an owned printing with a limited run stays in the pool, and counts as new under `PreferNew`. The rule keys on *limited*, not on *tracked*: where there is no number, a second copy really is just another copy.

> **It holds only while the pool offers something new.** Applied without that condition, a player who had finished the ordinary cards would be left with a pool of one and pull the limited card from every pack, which is the opposite of what a print run promises. So a pool whose every printing is owned is `Exhausted` exactly as before, and drawn at its authored odds. No content without a limited run can tell the difference, so no existing seed moves.

### 4.3 Result carries provenance

`OpeningResult` returns the cards **plus how each was obtained**: source slot, pool, whether an upgrade fired and whether it was a roll or a pity rule, how far up the slot's upgrade chain it went, and what duplicate protection did to the draw.

> **The tier is reported structurally, not only by pool name.** Each tier of a chain is its own pool, so `PoolName` already distinguishes them — but only to somebody who knows the product's pool names, which makes "how often does the chain go all the way" a string-matching question against content. `UpgradeTier` answers it directly: 0 for no upgrade, 1 for the slot's own, 2 for the tier nested in that. `UpgradeSource` describes **that** tier — the one that produced the card — because "was this a lucky pull or did my protection pay out" is a question about the card in the player's hand. The tiers below it fired by definition, or the chain would not have reached this one; how each of *them* fired is deliberately not reported, on §11.1 grounds. Widening that later is additive.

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

Core ships a small, specified, version-stable PRNG behind a **pluggable interface**, `IRandomSource`. It is xoshiro256\*\* seeded through SplitMix64, and its id is `xoshiro256**/1`.

> **`System.Random` is not a safe foundation.** Microsoft's documentation explicitly declines to guarantee that a *seeded* `Random` produces the same sequence across .NET versions — the algorithm is implementation-defined. Seeded instances have retained the legacy algorithm in practice, but that is observed behaviour, not a contract. A consumer persisting a seed to replay or server-verify an opening months later would be relying on something Microsoft has reserved the right to change.

> **A generator is per opening; a seed source is what is shared.** `Xoshiro256StarStar` holds four words of mutable state with no synchronisation, deliberately: it is created per opening from a persisted seed, and a lock would only make the wrong use — one instance shared across requests — look supported. A *thread-safe* shared generator would still break §5.1, because concurrent openings would interleave their draws in arrival order and none would match its seed. What a host legitimately needs to share is the supply of seeds, so core ships `SeedSource` (2026-12-14): stateless, thread-safe, safe as a singleton, drawing from the operating system's cryptographic generator so seeds cannot be predicted from one another. Seeds are inputs, not algorithm, so `SeedSource` sits outside `AlgorithmId`.

### 5.3 Implementation rules (codebase-wide discipline)

These are not style preferences — violating any of them silently breaks the §5.1 contract and will pass every test on the developer's own machine:

1. **Integer weights and integer arithmetic in the selection path.** JIT-level FMA contraction, vectorisation, and `Math` intrinsics can differ across platforms; a weight comparison near a boundary would resolve differently on ARM than x64.
2. **No unordered iteration anywhere in selection.** `HashSet`/`Dictionary` enumeration order leaking into pool ordering breaks reproducibility.
3. **Ordinal string comparison only.** See §3.1.
4. **Draw order is part of the contract.** Per slot: one upgrade roll for each tier reached, then the selection roll (§4.1).

[CONTRIBUTING.md](../CONTRIBUTING.md) has the full rules, and `SelectionPathAuditTests` enforces the first three on every build.

### 5.4 The replay record

Server-side verification is a stated use case, and §5.1 now needs four things reproduced, not three. Two of them are the caller's by construction — the pack definition and the seed — but the other two are known only to the engine at the moment it runs.

**Decided: the result reports what the opening actually used.** Specifically:

- the **algorithm id** of the random source that produced it, so a replay can refuse rather than silently diverge when the PRNG has moved on;
- the **ownership snapshot** it actually read — the `OwnedCards` per pool, not the player's whole collection; and
- the **pity counters as they stood when it read them** — the inputs, not the outputs; and
- the **content id**, when the caller supplies one (`OpeningContext.WithContentId`).

> **The third element was added during M3, not decided here first.** The original decision named two. Implementing it exposed that they are not sufficient: an opening that fires a pity guarantee cannot be reproduced from algorithm and ownership alone, because the counter it read is what decided the outcome. `UpdatedPityCounters` records what the counters *became*, which is what the next opening needs — not what this one saw. The same argument that justifies the ownership snapshot applies unchanged: the relevant subset is small, bounded by the keys the pack declares, and without it the record is not actually a replay record.

The snapshot matters more than it first appears. Reproducing an opening naively means reproducing *the entire collection as it stood*, which is unbounded and, for a mature player, absurd to persist per opening. But the engine only ever asks about the cards in the pools it touched, so what actually influenced the outcome is small and bounded by pack size. Recording it turns replay from "snapshot the player" into "store a handful of ids".

> **The content id was added in M9 (2026-12-14).** Content was the one term of §5.1 with nothing recorded, so a content patch made every persisted seed replay differently with no signal. Core owns no content and cannot compute an identifier — what a "version" of a consumer's content is, and whether it is a release number or a hash, is theirs (§7.2's manifest and M13's canonical hash are where core may one day offer one). So it carries an opaque, caller-supplied string, compared ordinally, that **selection never reads**: the id names the content, it is not content, and letting it influence the draw would make it a fifth term. It enters on `OpeningContext` because that is the one per-opening input the caller already builds; a fourth constructor parameter was rejected because it makes `new OpeningContext()` ambiguous against the existing overload.

**This does not make core own persistence.** It returns data and stops, exactly as provenance does (§4.3). What a consumer stores, where, and for how long remains entirely theirs — §11.2 is intact.

**Consequence for the PRNG interface.** The engine receives an `IRandomSource`, not a seed, so it cannot report a seed and will not try to — a caller who wants to replay must persist the seed alongside the record. It *can* report an algorithm id, which means the id becomes part of the random-source interface rather than a constant on one implementation. Test doubles report their own id, which is a feature: a result stamped as scripted is visibly not a replayable one.

> **Not adopted: a sealed "replay envelope" type.** Bundling pack id, seed, algorithm, context and result into one serializable record is the obvious next step and is deliberately not taken. It would require core to have opinions about how packs and players are identified in the consumer's system — which is persistence policy, and §11.2 says core owns none. The record hands back the pieces; assembling them is the consumer's.

---

## 6. Collections

Core defines **only the read/query surface the engine itself needs**: given the printings in a pool, which does the player own, and how many. The consumer implements it over their own storage, or uses `Fortuitous.Storage` (§8). Core ships no storage and owns no ownership state.

> **REVISED 2026-08-29 — narrowed to match what shipped.** The original wording promised three questions — "do you own X", "how many", "which of this set". The first two are what duplicate protection needs and what `ICardCollection` answers. **"Which of this set" was never implemented**, and on inspection it is not a question the *engine* ever asks — it is a question a consumer's UI asks about its own storage, which the consumer can answer directly without routing through an interface designed for the selection loop. It is removed rather than built, under §11.1: discover extension points, don't design them. The console example computes set completion from the catalogue and its own storage, which is the shape this predicts.

> **The interface must be bulk-shaped.** If duplicate protection asks "do I own this?" once per candidate per slot, that is an N+1 against the consumer's database, executed inside the selection loop. The interface hands back the owned-id set for a pool **once**, not per card.

**The interface is count-shaped**, per §2.4: a collection is a count per printing, and which copies are held is not asked. The eventual mixed-bag interface is additive to this one, which is the reason the deferral is safe.

> **Implementations must be pure reads, and core cannot enforce it.** The engine calls `GetOwned` during an opening. A collection that mutates under a running opening — or differs between two calls in one opening — breaks replayability with no signal, and ASP.NET Core is a stated integration target where concurrent openings are routine. This sits in the same class as §3.2: core can document and warn, it cannot prevent. A consumer wanting a hard guarantee should hand the engine an immutable snapshot rather than a live repository.

---

## 7. Validation and content stability

### 7.1 Load time — fail on errors, warn on suspicions

Load-time checks can only see *inside* one catalogue.

**Errors (throw):** duplicate set or card ids · malformed ids · a card authored into a set it does not name · **alias collisions** (an alias matching a live id or another alias). §2.0 lists them as invariants.
**Warnings (diagnostics):** card ids, or abstract card ids, differing **only by case** — a genuine footgun given ordinal comparison plus a global namespace · a rarity that is not on the ladder.

> **Corrected 2026-12-31.** This list used to include broken base-card and abstract-card links. No such check exists or is needed: a printing does not refer to a base card, and an abstract card id is a label that nothing looks up (§12).

The alias check is load-time **id-reuse detection** (§3.4) — the silent failure, caught in v1 without any tooling.

#### A filter may not name what the catalogue does not hold *(added 2026-12-25)*

Types cannot catch a misspelling: `new Rarity("raer")` is a valid rarity. A filter matching *nothing* always failed, but every axis is a list of alternatives, so a filter with **one** misspelt name of several still matched the others and built a pool with a tier missing. Building a pool now refuses a set the catalogue does not hold, a rarity neither on the ladder nor on any card, a variant or tag no card carries, and a comparison bound that is unranked and so could never match.

It is an error rather than a diagnostic because nothing legitimate looks like it: a ranked tier with no cards yet is still a known name. It lives where a pool is built and not in `CardFilter.SelectFrom`, because asking a catalogue "any foils?" is a fair question with an empty answer.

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

**OPEN:** fingerprint scope (ROADMAP M13). Leading candidate is **set + name + variant**, treated as a **matching bucket rather than a key** (four Forests in one set share a fingerprint), with a waiver path for legitimate renames. Name-only collides across reprints; whole-definition causes alarm fatigue that trains people to bulk-accept.

**Deferred to post-v1** so the baseline format is not designed against a moving content schema.

---

## 8. Packaging

| Package | v1 | Target | Contents |
|---|---|---|---|
| `Fortuitous` | ✅ | `netstandard2.1` | Domain model, builder API, pack engine, PRNG, collection abstraction |
| `Fortuitous.Scenarios` | ✅ | `netstandard2.1` | Scripted RNG, outcome forcing, assertion helpers over provenance |
| `Fortuitous.Generators` | ✅ | `netstandard2.0` analyzer | Compile-time typed constants from a content document ([CONSTANTS.md](CONSTANTS.md)). References nothing of ours and is never deployed; it repeats one loader rule, the id of a generated variant, and a test holds the two together |
| `Fortuitous.Json` | ✅ | `netstandard2.1` | Content schema and price lists, source-generated converters, loader + validation. Depends on `Fortuitous.Economy` |
| Content tooling | ✗ | — | Manifest baseline, verify command, CI recipe |
| `Fortuitous.Storage` | ✅ | `net10.0` | The write side, on EF Core: applying a result, persisting counts, pity counters, currency, free packs and numbered copies ([STORAGE.md](STORAGE.md)) |
| `Fortuitous.Minting` | ✅ | `netstandard2.1` | Numbers the copies of cards with a print run, `#47 of 500`, as an immutable ledger with no database ([MINTING.md](MINTING.md)) |
| `Fortuitous.Economy` | ✅ | `netstandard2.1` | What a pack costs: prices in the game's own currencies, and free packs on a timer ([ECONOMY.md](ECONOMY.md)) |
| Verifiable openings | ✗ | — | Commit-reveal and a canonical replay envelope. Candidate only — ROADMAP M15 |
| `Fortuitous.Play` | ✗ | — | Gameplay, if ever |
| `Fortuitous.Trading` | ✗ | — | Transfer/marketplace, if ever |

> **`Fortuitous.Scenarios` was called `Fortuitous.Testing` until 2026-08-31.** The old name described *where* a consumer would reference it rather than *what it does*, and that was wrong in both directions: it read as though the package were only for unit tests, and it said nothing about the package actually being an instrument for driving the engine under stated conditions — a scripted generator, a known collection, a forced extreme, and an assertion about the provenance that came back. A support engineer replaying a player's reported opening is doing that too, and would have had no reason to look in a package called `.Testing`.
>
> **Renaming was free exactly once, and this was it.** The package is one of the three the frozen surface covers (M6), so the name is part of that surface — but nothing has been published, so no consumer holds a reference to the old identity. After M8 tags 1.0 this would be a package deprecation, a type-forwarding shim, or a major version. *Scenario* was chosen over the alternatives because it is already this repository's word for the thing being built: the golden files are described as five **scenarios**, and each is exactly what this package assembles — known content, known context, known generator, asserted outcome. `Fortuitous.Verification` was rejected for colliding with the *Verifiable openings* candidate in this table, and `Fortuitous.Harness` and `Fortuitous.TestKit` for restating the objection that prompted the rename.
>
> **Core stays one assembly, and `Fortuitous.Json` is not split into reading and writing** *(recommended by the August 2026 structure review, and unchanged since)*. Splitting core would make internal members public for good, starting with `CardPool`'s constructor, and would give Unity more DLLs to place; §8.1's namespaces and `StructureAuditTests` show and enforce the same boundaries. Splitting `Fortuitous.Json` would save an amount nobody has measured. Revisit the second if the writer is shown to cause an IL2CPP size or stripping problem, or when content tooling (§7.2) gives it a home.
>
> **A satellite package may target higher than core, and one of them must.** EF Core needs a modern .NET, and `net10.0` is the oldest still in support. That is a different situation from the one that pulled `Fortuitous.Json` down to `netstandard2.1`: a game has to load its content, so a loader Unity cannot consume defeats the point — but a game does not run EF Core. The rule is not "everything matches core", it is "anything on the path a game must walk matches core".
>
> **`Fortuitous.Storage` shipped before instance identity (M12)** *(2026-12-30)*, reversing the order recorded in the roadmap. The objection stands: a schema of counts cannot hold `#47 of 500`. It is accepted because the tables are internal, so their shape is not public API; because a count row per printing is still right for every fungible card, so instances can be a table beside it; and because the package is a prerelease. That is how it turned out: numbered copies arrived the same day, in tables of their own. Its other choices follow core's rules. The engine is handed a snapshot, never a query, because §6 requires a pure read. A save carries the version it was loaded at, because two openings that read the same pity counter would both grant the guarantee. It shares the consumer's `DbContext`, because charging for a pack and granting it must not come apart.
>
> **`Fortuitous.Minting` runs after an opening, never inside one** *(2026-12-30)*. Taking a number changes shared state, so an opening that did it would stop being a pure function and could not be replayed. The cost is that a pack can draw a card that is sold out. The whole opening is then refused, rather than granting a copy without a number, which would make the published run size untrue. Leaving sold-out cards out of the draw would be kinder and remains possible, but it changes core and cannot replace the refusal, because two players can still race for the last copy. The key that makes a retry safe is the caller's own opening id: the replay record cannot serve, since it holds no seed and two openings can have identical ones.
>
> **The EF Core half moved into `Fortuitous.Storage`** *(2026-12-30, after `rc.3`)*. It shipped as part of `Fortuitous.Minting`, on the argument that a game with no numbered cards should get no extra tables. That argument was wrong: the tables appear only when `AddFortuitousMinting` is called, whichever package holds it. It also made numbering unavailable to any game that does not run EF Core. `Fortuitous.Minting` is now the rules, with no database, and `CopyStore` in Storage applies the same rules to a shared one. **There is no interface joining them.** The two do not work alike, one being a value and the other a transaction, and an interface would be a permanent commitment that nobody has asked to implement.
>
> **Shuffled numbers are a permutation of the counter, not a random pick** *(2026-12-30)*. Choosing among the numbers left means reading which are taken, and MySQL answers that inside a transaction with what the transaction first saw, so two players could choose the same one. Instead the counter works exactly as before and a secret per-card key turns "the nth issued" into a number. Nothing is looked up and nothing can collide. The cost is a second contract that can never change: the permutation, pinned by `NumberShuffleTests`, because a run part-way through would begin to repeat. `CopyLedger` holds every copy in memory and has no such problem, so it does pick at random, from an `IRandomSource` the caller passes.
>
> **`Fortuitous.Economy` decides a price, and never whether real money changed hands** *(2026-12-30)*. It is immutable, and the time is an input, for the reason randomness is: a rule that read the clock could not be tested or repeated. A game with a server must pass the server's time. The purse is saved under the player's version, not one of its own, because an opening changes both, and two versions would let one half succeed. An opening id makes a retry safe. `FortuitousOpenings` already existed for numbering, so saving shares it, with a column saying the numbers are still to come. Real payments, refunds and receipts are excluded: they carry legal and security duties that belong to the game. Shortening a wait is a method that charges nothing, because what it costs is the game's decision. Prices in JSON are a document of their own, with their own version, because they change more often than cards.
>
> **Packages like these exist because core refuses things, not despite it.** The write side is available to a satellite package precisely because §11.2 keeps persistence policy out of core; a canonical replay envelope, not yet built, is available because §5.4 declined to define one. Neither is a gap in core to be filled in later — they are the shape core's refusals leave behind, and a package is where the opinion is allowed to live.

### 8.1 Namespaces: one per component

Core's public types live in **one namespace per component**, and each namespace is the folder its
source sits in:

| Namespace | Holds |
|---|---|
| `Fortuitous.Cards` | Ids (`CardId`, `SetId`, `AbstractCardId`), `Rarity`, `VariantDescriptor`, `Tag`, `PrintRun`, `CardDefinition`, `Catalogue` and its builders, `RarityLadder`, diagnostics |
| `Fortuitous.Packs` | `PackDefinition`, `PackSlot`, `SlotUpgrade`, `CardPool`, `CardFilter`, `Odds`, `PityRule`, `PityCounterKey` |
| `Fortuitous.Opening` | `PackOpener`, `OpeningContext`, `OpeningResult`, `OpenedCard`, `OpeningReplayRecord`, pity counters and duplicate protection |
| `Fortuitous.Collections` | `ICardCollection`, `OwnedCards`, `CardCollections` |
| `Fortuitous.Randomness` | `IRandomSource`, `RandomSource`, `Xoshiro256StarStar`, `SeedSource` |

Every other package has a single namespace, named after the package: a package is already a component.

Components depend on each other in **one direction**:

```
Cards  ←  Packs  ←  Opening  →  Collections → Cards
                       ↓
                   Randomness
```

`Cards` and `Randomness` depend on nothing; `Opening` is the engine and nothing depends on it.
`StructureAuditTests` enforces this on every build, together with "namespace = folder", reading the
source the way `SelectionPathAuditTests` does. A doc link may point anywhere, but is written fully
qualified so it costs the file no `using`: a file's `using` block states what its *code* depends on.

> **Why per component, decided 2026-12-14.** Fortuitous is a library
> of functionality, and its structure should be obvious to someone implementing against it: the
> namespace a type is in says which part of the engine it belongs to, every `using` block states which
> components a file depends on, and a new type has to answer "which component is this?" before it
> can be written. The review recommended staying flat on the grounds that consumers navigate by type
> name; the owner weighed that and chose legibility, while it was still free — namespaces are part of
> the frozen surface, so after the 1.0 tag this would have been a 2.0 change. The cost is a few
> `using` lines per consumer file.
>
> **`Cards`, not `Identity` and `Content`.** The first cut mirrored the old folders, with ids in
> `Fortuitous.Identity` and the catalogue in `Fortuitous.Content`. Both names read as something else
> to the people the library is for: "Identity" is where a game's *user* identity lives
> (`Microsoft.AspNetCore.Identity`), and "content" is already this repository's word for a JSON
> document (`JsonContent`, `LoadedContent`). Renaming `Identity` alone would have put `CardId` in
> `Cards` and the card itself in `Content`. One `Fortuitous.Cards` holds the card, its ids, its set,
> its rarity and the catalogue they live in — the namespace a newcomer would guess. It costs the ids
> their own layer at the bottom of the dependency order, which nothing outside core could observe.
>
> **`Randomness`, not `Random`.** The folder was `Random/`. A namespace `Fortuitous.Random` would hide
> `System.Random` from every file under `Fortuitous.*` — tests, examples and consumers that adopt the
> library's own naming — and the .NET design guidelines advise against namespaces named after common
> types for exactly that reason. The folder was renamed with it, so the rule "namespace = folder"
> holds without exceptions.

**Core takes no serialization dependency.** Types are clean and attribute-free; `Fortuitous.Json` owns the schema and its versioning.

> **`Fortuitous.Json` targets `netstandard2.1`, not something higher.** The table originally permitted a higher target, on the reasoning that only core needed maximum reach. That reasoning does not survive contact with the actual use: a game loads its content, so a loader Unity and Godot cannot consume would leave the primary audience hand-writing their own — and core's whole target choice (§9) would buy them nothing. The M0 verification that the `System.Text.Json` source generator works on `netstandard2.1` exists for exactly this.

---

## 9. Platform constraints

**Core targets `netstandard2.1` only** — a single target, maximum reach, zero conditional compilation.

This is driven by the integration targets: **Unity** runs a .NET Standard 2.1 API profile (Unity 6's CoreCLR/.NET 8 work is still landing), and **Godot 4.2+** targets .NET 8. A `net10.0`-only core would be unusable in both — and game developers are the primary audience.

> **Unity is verified; Godot is supported by target only (2026-12-14).** Users are expected on Unity, so the 1.0 gate is one IL2CPP device build (`platforms/unity-smoke`). It passed the same day: Unity 6000.7.0f1, IL2CPP, stripping High, Windows x64, every opening identical to the golden files. Godot keeps everything the target gives it — nothing here is Unity-specific — but no Godot export is run, and the docs say so rather than implying it. Re-adding a Godot export is cheap: the smoke check in `platforms/shared` is engine-neutral.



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

Packages a game does not run may target higher. `Fortuitous.Storage` does (§8).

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

> **TAKEN 2026-08-31 (M7).** The cache is built. `PackOpener` reshapes a pool once per opening and hands the same reshaped pool — and the same outcome — to every later slot drawing from it. Numbers and method in [BENCHMARKS.md](BENCHMARKS.md); what the section has to record:
>
> **A protected opening went from 34.5 µs and 56 KB to 14.5 µs and 28.7 KB** — 58% of the time and 49% of the allocation, against a forecast of ~38% and ~36%. It over-delivered because M6's instrument varied only the *common* slots: the three uncommon slots were rebuilding a 100-entry pool three times in **both** of its rows, so their repeats cancelled out of the subtraction. The cache does not care which pool a slot shares. The allocation column reconciles to within a kilobyte of a figure derived entirely from M6's own numbers, which is the part worth trusting.
>
> **The instrument now reads flat.** One slot against seven sharing a protected pool differ by 55 ns and 0.42 KB — six ordinary draws and their provenance, and nothing else. Slot count no longer moves the cost, which is the property the change was for.
>
> **Nothing observable moved.** Every golden file is byte-identical and the public API listing is unchanged; the reshape is a pure function of the pool, the policy and the ownership snapshot, none of which can move inside an opening. `ReshapedPoolCacheTests` pins it two ways a golden file cannot: a pack whose slots hold equal-but-distinct pool objects misses the identity-keyed cache on every slot and therefore still runs the pre-M7 path, and opening both packs on the same seed compares the new behaviour against the old one directly rather than against a recollection of it.
>
> **Without-replacement pools (§4.1) are excluded by construction, and that is the one real interaction.** Such a pool changes after every draw, so its reshaped form is per draw rather than per opening; caching it would hand a later slot a card an earlier slot had already taken — a correctness bug wearing a performance change's clothes. Three tests fail if that exclusion is ever removed, which was verified by removing it.
>
> **The remaining gap is a different question.** Protection still costs 21× an unprotected opening, because reshaping an 81-entry pool is not free — it is now merely done the fewest times a correct implementation can do it. Making it cheaper is unmeasured and unscheduled (ROADMAP M16), and should get its own baseline before anyone writes code for it.

---

## 11. Design principles

1. **Discover extension points; don't design them.** Extensibility is cheap to add and expensive to remove once public.
2. **Core owns no persistence, and therefore no persistence policy.**
3. **Purity over convenience.** State is an explicit input, never hidden.
4. **Determinism is a public contract**, not an implementation detail.
5. **Opinionated about collecting; silent about gameplay.** What a pack costs is `Fortuitous.Economy`, outside core.

---

## 12. Open questions

| # | Question | Blocks |
|---|---|---|
| 2 | Manifest **fingerprint scope** | Deferred — ROADMAP M13 |
> **RESOLVED 2026-08-31 (M8) — Q1 is an explicit non-guarantee plus one diagnostic, not alias machinery.** The question was whether `AbstractCardId` needs the protection `CardId` gets from `previousIds`. It does not, and the reason is not that the hazard is unimportant but that the two ids do different jobs.
>
> **Aliases protect a storage key.** A `CardId` is what a consumer's collection is keyed by (§6 — `ICardCollection.GetOwned` takes card ids and nothing else), so reusing one silently changes what a player owns, and no amount of care by the consumer detects it. That is the failure alias resolution and the load-time collision check exist to prevent.
>
> **An abstract card id is never a key, and core never reads it.** It is carried on `CardDefinition`, round-tripped by `Fortuitous.Json`, and consulted by nothing: no resolution path, no `CardFilter` axis, no index on `Catalogue`. Reusing one merges two groupings inside a consumer's own UI — visible, and fixable by correcting content. Building alias machinery for it would be designing an extension point nobody has asked for, which §11.1 exists to prevent.
>
> **What did survive is the case-collision hazard, which is identical in kind.** Ordinal comparison over a human-written string makes `charizard` and `Charizard` two families where the author meant one, and nothing about the content looks wrong. `Catalogue` now reports `CaseOnlyAbstractCardCollision`, exactly as it already reports `CaseOnlyIdCollision`. This adds **no public API** — `CatalogueDiagnostic` and `Diagnostics` already existed — so the frozen surface is untouched.
>
> **Two things deliberately not reported.** An abstract id equal to a card id is normal convention (naming the family after its base printing), and a diagnostic firing on correct content is one people learn to ignore. And one abstract id shared by many printings is the *intended* case, since generated variants inherit their base card's abstract id.
>
> **The non-guarantee is documented where a consumer will meet it** — on `AbstractCardId` itself, including what to do if they persist one anyway: treat it as their own data and migrate it themselves.


**Resolved:** PRNG algorithm choice (§5.2, M0) · card id aliases (§3.4) · rarity ordering (§2.5) · fungibility scope (§2.4) · replay record (§5.4) · collection surface (§6) · **within-pack duplicates (§4.1, M5 — adopting without-replacement)** · **`CardFilter` variant and tag axes (M6 — added; see below)** · **per-slot duplicate protection (§4.2 — decided, not adopted; see below)** · **`AbstractCardId` stability (§12 Q1, M8 — non-guarantee plus a diagnostic; see above)**.

> **RESOLVED 2026-08-30 (M6) — added, as four axes rather than a predicate.** M5 established the need (Findings 2 and 3); what M6 had to settle was the shape. `CardFilter` gains `Variant(...)`, `WithoutVariant()`, and `Tagged(...)` (typed since 2026-12-25, §3.1), governed by the same rule as the existing methods: each call adds an *alternative* within its own axis, and the four axes are ANDed.
>
> **A general predicate was rejected.** `Func<CardDefinition, bool>` would cover every case including ones nobody has, and would take the filter out of the JSON schema entirely — a filter that can only be written in C# is not a filter a content pipeline can author, which is where M5 actually felt the pain. The declarative form round-trips through `Fortuitous.Json` unchanged.
>
> **Two things deliberately not added.** There is no `AnyVariant()`: naming the descriptors covers every case observed, and "any treatment at all" is speculative. And tags are **ORed only** — a printing carrying *both* of two tags cannot be asked for. Every method on the type adds an alternative, and an AND-ing tag method would be the single exception to the rule that makes the type readable. If a product needs it, that is a new decision (§11.1).

---

## 13. Decision log

Decisions revisited after the initial design discussion. Each is recorded in place with its full reasoning; this is the index.

| Date | Decision | Section | Direction |
|---|---|---|---|
| 2026-12-31 | Core stays one assembly and `Fortuitous.Json` stays one package. Recommended in August 2026 and followed since; recorded here when the structure review was deleted | §8 | Confirmed |
| 2026-12-30 | Coverage is now gated over **`Fortuitous.Storage`, `Fortuitous.Minting` and `Fortuitous.Economy`** too, at the same floors | [COVERAGE.md](COVERAGE.md) | Extended — was core and `Fortuitous.Json` only |
| 2026-12-30 | **`Fortuitous.Economy`**: prices in several currencies and free packs, with real money excluded. Currency is taken only when named; one opening id is charged once. Includes bundles, a JSON price document in `Fortuitous.Json`, and an optional history | §8, ROADMAP M20 | New — a seventh package |
| 2026-12-30 | **Numbers can be given out shuffled**, by a keyed permutation of the counter. In order stays the default; a card keeps the order it started with | §8 | **Revised** — M17 first shipped in order only |
| 2026-12-30 | **EF Core moves out of `Fortuitous.Minting` into `Fortuitous.Storage`**, and Minting becomes `netstandard2.1`. `Minter` is now `CopyStore`; `MintingConflictException` is now `PlayerConflictException` | §8 | **Reversed** — the same day it shipped in `rc.3`. Breaking for its users; the tables are unchanged |
| 2026-12-30 | **`Fortuitous.Minting`** numbers copies, in order, after the opening. A sold-out card refuses the whole pack; a run size cannot change once copies exist; unlimited runs are numbered too | §8, ROADMAP M17 | New — a sixth package. **Revised** M12's plan, which called unlimited copies unnumbered and proposed the replay record as the retry key |
| 2026-12-30 | **A printing declares its print run** (`PrintRun`), in core and in content. Not inherited by generated variants; a run of 1 is legal | §2.4, ROADMAP M12 | **Revised** — v1 was to be fungible-only. Additive |
| 2026-12-30 | **Duplicate protection never treats a limited printing as a duplicate**, but only while the pool holds something new | §4.2 | New — the condition was missing from the plan, and without it a finished collection pulls the limited card every time |
| 2026-12-30 | Content schema **version 3**: an optional `printRun`. Versions 1 and 2 are still read | §7, CONTRIBUTING | New |
| 2026-12-30 | **`Fortuitous.Storage`** ships in `1.0.0-rc.2`, on EF Core and `net10.0`, storing counts | §8 | **Reversed** — was blocked on M12. A migration may be needed when instances arrive |
| 2026-12-25 | **The authoring surface is typed only.** String overloads removed; `Tag` and `PityCounterKey` added; no implicit conversions | §3.1 | **Reversed** — M9 item 4 kept strings beside the typed overloads. Breaking, taken before the 1.0 tag while it was free |
| 2026-12-25 | A pool whose filter **names something the catalogue does not hold** is refused, including one bad name among several | §7.1 | New — would be a breaking change after 1.0 |
| 2026-12-25 | **`Fortuitous.Generators`**: typed constants generated from a content document, as a separate analyzer package. Colliding names get no constant rather than a chosen winner | §8 | New — a fourth package |
| 2026-12-25 | `Catalogue.GetCard` / `GetSet` throw on a missing id, beside `TryGetCard` / `TryGetSet` | §3.1 | New — additive |
| 2026-12-14 | **Godot dropped from the 1.0 verification gate.** Unity is where users are expected; Godot stays a `netstandard2.1` consumer, documented as unverified | §9 | Narrowed — the Godot export is no longer required before `1.0.0` |
| 2026-12-14 | **`Catalogue` named as the aggregate root**, with its invariants listed (§2.0), and a glossary added. Docs only; the behaviour already existed, unnamed | §2.0 | New — names an existing design |
| 2026-12-14 | **`OpeningReplayRecord.ContentId`**, supplied through `OpeningContext.WithContentId`: the content term of §5.1, recorded. Opaque, caller-supplied, never read by selection | §5.4 | New — additive, before the 1.0 tag |
| 2026-12-14 | Generators stay unsynchronised and per opening; **`SeedSource`** is added as the thread-safe thing a host shares. A locked generator was rejected: it stops state corruption but still breaks replay when shared | §5.2 | New — additive, before the 1.0 tag |
| 2026-12-14 | Core's public types move from one flat `Fortuitous` namespace to **one namespace per component**, each matching its folder: `Cards`, `Packs`, `Opening`, `Collections`, `Randomness`. `Identity/` and `Content/` merge into `Cards/`; `Random/` becomes `Randomness/` so the namespace does not shadow `System.Random` | §8.1 | **Revised** — breaking, taken before the 1.0 tag while it was free |
| 2026-08-31 | Upgrades **chain** (`SlotUpgrade.Upgrade`) rather than listing on the slot, so each tier's odds stay relative to the tier below | §4.1, ROADMAP M11 | New — built ahead of the 1.0 tag |
| 2026-08-31 | **One upgrade roll per tier reached**, so a chained slot consumes a variable number of draws; a single-upgrade slot consumes exactly one, and all six existing golden files are byte-identical | §4.1, §5.3 rule 4 | **Revised** — the draw order was documented as one roll per slot |
| 2026-08-31 | Pity is **per tier** and counts attempts at that tier; a guarantee below still reaches the tier above | §4.1, §4.2 | New — follows from "attempts, not packs" |
| 2026-08-31 | Two tiers of one chain sharing a pity counter key is a **build-time error**; sharing between slots stays legitimate | §4.1, §7.1 | New |
| 2026-08-31 | `OpenedCard.UpgradeTier` reports the tier structurally; `UpgradeSource` describes that tier only, and per-tier history is not reported | §4.3, §11.1 | New |
| 2026-08-31 | Content schema **version 2**: one optional nested field. Version 1 is still read; a document may not use a field newer than the version it declares | §7, CONTRIBUTING | New — the first schema bump |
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
| 2026-08-31 | Reshaped pool cached per pool within one opening (M7): −58% time, −49% allocation, golden files byte-identical. Without-replacement pools excluded, their reshape being per draw | §10, §4.1 | **Implemented on the measurement** |
| 2026-08-31 | `Fortuitous.Testing` renamed **`Fortuitous.Scenarios`**: the package names what you build with it, not the project you build it in | §8 | **Renamed before first publication** |
| 2026-08-31 | `AbstractCardId` gets an explicit **non-guarantee** and a `CaseOnlyAbstractCardCollision` diagnostic; alias machinery rejected because it is never a storage key | §12 Q1, M8 | **Resolved** — the last question blocking a tag |
| 2026-08-31 | First published version is **`1.0.0-rc.1`**, not `1.0.0`: no device build and no external consumer have happened, and the `-rc` is what those two facts sound like as a version | §9, M8 | New |
| 2026-08-31 | An `AlgorithmId` bump is a **major version** whatever SemVer permits, and is the changelog's opening line | §5.2, M8 | New — written down before it was needed |
| 2026-08-31 | Coverage measured and gated over **core and `Fortuitous.Json` only**, generated code excluded; floors are a ratchet, not a target | §7.2 shape | New — `coverlet.collector` had been referenced but never collected |
| 2026-08-31 | A rarity absent from the ladder raises a **`RarityNotOnLadder` diagnostic**, reported once per tier with a printing count; still not an error, because unranked tiers are legitimate | §2.5, §7.1 | New |
| 2026-08-30 | Per-slot duplicate-protection opt-out **decided, not adopted**: v1 is context-level. Parked twice on triggers nobody fired; re-triggered on a consumer asking | §4.2, §12 Q3 | **Resolved** — by argument, the evidence having never been sought |
| 2026-08-30 | Draw-without-replacement **built** as an opt-in pool property; reshapes before the single roll, so no extra draws and no seed invalidated | §4.1, M5.1 | Implemented as specified |
| 2026-08-30 | Exhausting a without-replacement pool is a build-time error; duplicate protection's runtime `Exhausted` precedent deliberately not followed | §4.1, §7.1 | New |
