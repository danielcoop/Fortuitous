# M5 — Validating against reality

**Product modelled:** *Bloomburrow* Play Booster (Magic: The Gathering, Wizards of the Coast, August 2024).
**Card data:** [Scryfall](https://scryfall.com), `set:blb is:booster` — 261 playable printings (81 common, 100 uncommon, 60 rare, 20 mythic) plus 20 seasonal full-art basics. Matches the published 261-card main set exactly.
**Pack structure and odds:** ["Collecting Bloomburrow"](https://magic.wizards.com/en/news/feature/collecting-bloomburrow), Wizards of the Coast.
**Simulation:** [`examples/Fortuitous.Example.RealWorld`](../examples/Fortuitous.Example.RealWorld) — 200,000 packs, seed 20260829.

> This milestone exists to be failed. Its purpose (ROADMAP) is to be *the milestone most likely to invalidate earlier decisions* — so a clean sweep would have meant the test was too easy, not that the model was right.

---

## Result in one line

**Every figure Wizards publishes is reproduced within tolerance. One structural property of the real product is not reproducible at all**, and it fires a trigger that was written down before the evidence arrived.

| Published figure | Simulated | Published | Source |
|---|---|---|---|
| The List replaces a common | 1.531% | 1.500% | official |
| Land is spring / summer / autumn / winter | 39.88 / 30.05 / 20.05 / 10.02% | 40 / 30 / 20 / 10% | official |
| ...and foil | 8.00 / 6.01 / 4.02 / 2.05% | 8 / 6 / 4 / 2% | official |
| Foil slot yields a foil | 100.000% | 100% | official |
| Rare slot upgrades to mythic | 14.394% | 14.286% (1 in 7) | widely reported |
| **Packs with a duplicate common** | **23.197%** | **~0%** | collation |

---

## Finding 1 — Within-pack duplicates. **The trigger fired.**

A real booster cannot deal the same common twice. Commons come off a print sheet that physically cannot place one card in a pack twice; duplicates occur only as manufacturing errors, and a judge is called when they do.

Fortuitous draws each slot independently by design (ARCHITECTURE §4.1), so it produces a duplicate common in **23.2% of packs**. That figure is not a bug — it is the birthday problem over 81 commons in 7 slots, and the closed form gives 23.393% against a measured 23.197%, the difference being the 1.5% of seventh slots that The List replaces. The model is doing exactly what it was specified to do, and what it was specified to do does not match the product.

**Against the recorded trigger** (§4.1): *"adopt without-replacement if M5 finds either (1) a real product whose published pack structure cannot be reproduced without it — the product guarantees distinct cards within a slot group; or (2) a simulated pull-rate comparison where within-pack repetition puts the simulation outside the product's published odds."*

Condition **(1) is satisfied**, unambiguously and by the most mainstream collectible card product there is. Condition (2) is not: the duplicate commons do not move any *published* rate, because Wizards publishes nothing about commons. That asymmetry is worth noting — had the trigger been written with only condition (2), this would have been missed entirely, and the model would have shipped unable to represent the default behaviour of the entire category.

**Decision: adopt.** Draw-without-replacement becomes an opt-in pool property, exactly as §4.1's escape hatch describes: O(n), cannot fail, and with exactly describable probability effects. It is additive — no existing signature changes — which is why deferring the decision to here cost nothing.

**Not implemented in this milestone.** M5 was run with new code confined to `examples/`, and this is a core change. It is scheduled as its own roadmap item rather than folded in quietly.

---

## Finding 2 — Generated foils silently join every rarity-filtered pool

Variants are separate printings (§2.2), and a generated foil inherits its base card's rarity. `CardFilter` filters on set and rarity only — M2 deliberately left variant and tag axes out as speculative.

The consequence, in a real set: a pool authored as `rarities: ["common"]` matches **162** printings, not 81, because every foil is also a common. Every pool in this product had to be written as an explicit entry list instead — 823 enumerated entries where seven filters would have done.

This is the largest *authoring* friction M5 found. It is not a correctness problem — the enumerated pools are exactly right, and the importer generates them mechanically — but it means the filter API, which exists precisely to spare people this, cannot be used at all by any product that has foils. Which is nearly all of them.

**Decision: fix, in M6's API review.** `CardFilter` needs a variant axis (`Foil()` / `NonFoil()`, or a general variant predicate). A tag axis is the same shape of gap — see Finding 3 — and both should be settled together, before the API is frozen.

The M2 reasoning ("discover extension points; don't design them") was right to leave them out. This is the discovery.

---

## Finding 3 — No tag axis, so the seasonal lands could not be selected

The land slot draws from 20 seasonal full-art basics with a published per-season distribution. The seasons are a property of the printing, carried as tags — but `CardFilter` cannot filter on tags, so the land pool is enumerated explicitly too.

Tags exist on `CardDefinition` and were described in §2.1 as being *for* exactly this: "cycles, subsets, promos, and chase groupings". A tag that nothing can select on is close to decoration.

**Decision: fix, alongside Finding 2.**

---

## Finding 4 — Rarity as printed is not rarity as collated

Scryfall reports Bloomburrow's basic lands as **common**, which is true of the card. It is not true of the pack: basics come from a slot of their own and never from the common slots. Importing the printed rarity faithfully would have put five basics into the common pool and quietly wrong every common draw.

The importer relabels them to `land`, an off-ladder tier. This works cleanly, and it is a direct vindication of §2.5 — *rarity is a label, not a probability* — because a model that treated rarity as a probability could not have made this adjustment at all. Being off-ladder also means a "rare or better" filter can never reach them, which is §2.5's conservative rule doing useful work.

**Decision: document, no change.** But it belongs in the getting-started guide: the first thing anyone importing real data must decide is whether the publisher's rarity label is the one their pack slots need.

---

## Finding 5 — Integer odds converted exactly, with no rounding anywhere

The published land distribution is Spring 40% (32% non-foil, 8% foil), Summer 30% (24/6), Autumn 20% (16/4), Winter 10% (8/2), each split across five basics. Over a 1000-weight total this lands on whole numbers throughout — 64/16, 48/12, 32/8, 16/4 per basic — and the simulation reproduces all eight published percentages to within 0.05 points.

**No change.** Recorded because it is the decision most often argued against on ergonomic grounds: this is what integer weights bought.

---

## Finding 6 — Two product slots the model can express but the content cannot supply

- **The List slot.** 1.5% of packs replace a common with a card from *The List* — cards from other sets entirely. `SlotUpgrade` expresses the mechanic exactly; what it needs is a second product's card data. Modelled here with a stand-in pool.
- **The token / art card slot.** Published as 65% ad-or-token, 30% art card, 5% signature art card. These are collectible and would be perfectly ordinary `CardDefinition`s in a separate set — they are simply not in the game-card list Scryfall returns for boosters.

**Decision: accept.** Neither is a limitation of the model; both are the ordinary work of assembling content for a real product. Worth stating plainly because "the importer didn't cover it" and "the library can't do it" look identical from the outside.

---

## Finding 7 — The first divergence this simulation reported was the validator's fault

The initial run flagged **1.2008 foils per pack against a published 1.0**. The published claim is *"1 Traditional foil of any rarity"* — a statement about the **slot**, not the pack. A pack also carries a foil basic land 20% of the time, which Wizards publishes separately and which the simulation had already checked and passed. Counting every foil printing and comparing it to a slot-level claim produced a divergence that did not exist.

**No model change.** Recorded because it is the failure mode of this kind of validation work: published odds are stated at a particular granularity, and comparing against the wrong one manufactures bugs. Anyone repeating this exercise should expect it.

---

## The other two parked questions

### Per-slot duplicate protection (§4.2) — **not evaluable here**

The trigger was: *"adopt an opt-out only if a real product protects some slots and not others."* A physical booster has no collection-aware duplicate protection at all — it cannot know what the opener already owns. **The trigger cannot fire against a physical product, and that is a defect in the trigger rather than an answer.**

Duplicate protection is a digital-only mechanic, so the evidence would have to come from a digital product — MTG Arena, or a mobile TCG with published pity and duplicate rules. Recorded as still open, with the evidence source corrected.

**Decision: remains open; trigger re-scoped to a digital product.** Context-level protection stays the default meanwhile.

> **Update, 2026-08-30 — settled, and the re-scoped trigger is why it needed settling by hand.** Nobody went looking at MTG Arena or any other digital product, and there was no plan to. The question was heading for a third deferral, which would have made it the exact thing this document warns about two paragraphs up.
>
> So it was decided on the argument rather than the evidence: **v1 ships context-level protection and no per-slot opt-out** (ARCHITECTURE §4.2). Duplicate protection describes the player, not the pack. The opt-out would be an optional argument on a slot — additive to the API frozen in M6 — so deciding now forecloses nothing and a minor release can serve a product that needs it.
>
> **The correction to the correction.** M5 fixed this trigger by naming a better *evidence source*. That was not enough: the new trigger still required somebody to go and find a document, and nobody is assigned to go and find documents. The replacement trigger is **a consumer asking for it** — evidence that arrives on its own rather than evidence somebody must fetch. Worth carrying into the next trigger that gets written.

### Individually identifiable instances (§2.4) — **no evidence; deferral stands**

Bloomburrow contains no serialized or numbered parallels (`set:blb is:serialized` returns nothing). Every printing in the product modelled cleanly as a fungible count, and nothing in 200,000 simulated packs wanted instance identity.

That is genuinely no evidence rather than evidence of absence: the product class that would exercise it — serialized inserts numbered *#47 of 500* — simply is not present in this set. Sets that carry them exist.

**Decision: the post-v1 deferral stands.** If it is revisited before 1.0, the test is a set with serialized inserts, not this one.

---

## What M5 changed

| Outcome | Where |
|---|---|
| Adopt draw-without-replacement as an opt-in pool property | New roadmap item, before 1.0 |
| Add variant and tag axes to `CardFilter` | M6 API review |
| Per-slot duplicate protection: still open, trigger re-scoped to a digital product | ARCHITECTURE §12 |
| Instance identity: post-v1 deferral stands, evidence source named | ARCHITECTURE §2.4 |
| Rarity-relabelling guidance for importers | M6 getting-started guide |

Nothing in the domain model was invalidated. The two decisions that took damage — independent slots, and a filter API without variant or tag axes — were both recorded as deliberate exclusions with rationale, and both were reversed or scheduled by the evidence they were waiting for. That is the milestone working as designed.
