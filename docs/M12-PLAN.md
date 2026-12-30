# M12 — Individually identifiable instances: implementation plan

**Status: done, 2026-12-30.** Decisions below were taken on 2026-08-31 and are left as written.

> **What the work settled.**
>
> - **A variant does not inherit its base card's print run**, and **a run of 1 is legal**.
> - **`PrintRun`**, with `PrintRun.Limited(500)` and `PrintRun.Unlimited`. A default value is refused
>   rather than read as unlimited. A run of zero is refused where it is written, not at catalogue build.
> - **"Never suppressed" needed a limit of its own.** Read literally, a player who owned every other
>   card in a pool would be left with only the limited one and pull it from every pack. A limited card
>   is spared only while the pool holds something new; once everything is owned the pool is exhausted
>   and drawn as authored, like any other (ARCHITECTURE §4.2).
> - **The `netstandard2.1` consumer now uses every public type**, and a test keeps it that way.

M12 makes a printing able to say *"there are only 500 of me, and copies of me are told apart"*. It
does **not** assign anybody a serial number — that is M17, and it lives outside core. The line
between the two is the most important thing in this document.

---

## What M12 delivers

| | In scope |
|---|---|
| ✅ | A printing declares whether its copies are individually tracked, and how many exist |
| ✅ | Duplicate protection stops suppressing printings whose copies are genuinely distinct |
| ✅ | Content documents can express both, at schema version 3 |
| ❌ | Assigning `#47 of 500` to anyone — M17, `Fortuitous.Minting` |
| ❌ | Any change to `ICardCollection` — see *The collection surface is not touched* below |
| ❌ | Any change to the selection path, the replay record, or the draw order |

---

## Decisions taken

### 1. Fungibility is declared per printing, not per set

As ARCHITECTURE §2.4 already recorded. A set holding open-print commons *and* a serialized `/10`
parallel is the ordinary product shape, and a per-set axis cannot express it. Per-printing subsumes
the per-set case: mark every printing in a set as tracked and the whole set is a limited run.

### 2. Core carries the print run

`CardDefinition` gains it, and it ships in the content document — even though core never reads it.

Three reasons, in order of weight:

- **M13's manifest fingerprint hashes content, and does not hash side files.** A run size held
  outside content could change from 500 to 5000 undetected — for the number that determines what a
  player's `#47 of 500` is worth.
- **A second file keyed by `CardId` is the drift hazard §3.4 exists to prevent.**
- It is a **published fact about the printing**, like rarity — not art, stats or a game-specific
  field, which is what §2.6's side-table rule is aimed at.

The standing objection is §11.1: nobody asked for run sizes, and core reads neither piece. The
`AbstractCardId` precedent — carried by core, consulted by nothing — was accepted a little
grudgingly. The difference is that this one has a named consumer in the same design rather than
being kept because it was already there.

### 3. Duplicate protection: limited printings stay eligible

Owning `#47` does not make `#48` a duplicate. The rule keys on **limited**, not on tracked,
because the reason the exception exists is that *the number is the collectible* — where there is no
number, a second copy really is just another copy and today's behaviour is right.

| Printing | Protection behaviour |
|---|---|
| Fungible | Unchanged |
| Tracked, unlimited | Unchanged — a second copy is a duplicate |
| Tracked, **limited** | Never suppressed |

**No existing seed moves.** No content in this repository has a limited printing, so the rule cannot
fire against anything that exists today. That is the M5.1 shape exactly: opt-in by content, changing
results only where a consumer opts in.

### 4. Delivery stops at the schema, not at minting

A capability the document format cannot express is half-shipped — §8's own argument for pulling
`Fortuitous.Json` down to `netstandard2.1` was that *a game has to load its content*. So JSON is in.

Minting is out, deliberately. It is where the concurrency, exhaustion and idempotency problems live,
it is the only part no golden file can verify, and landing it alongside the model would give a
failure two candidate explanations. That is the argument that separated M5.1 from M7.

---

## The collection surface is not touched

The obvious design adds an opt-in `ICardInstanceCollection` so a consumer can report *which*
instances are owned. **The engine never asks that question**, so it is not being built:

| Mechanic | Needs instance-level reads? |
|---|---|
| Duplicate protection (rule 3) | No — only whether the print run is limited |
| Draw without replacement | No — operates on printings |
| Pity | No |
| Provenance | No — `OpenedCard.Card` already exposes the definition |
| Replay record | No — the ownership it reads stays counts |

§6 has already made this call once, and the wording transfers unchanged: *"'Which of this set' was
never implemented, and on inspection it is not a question the engine ever asks… It is removed rather
than built, under §11.1."*

**Consequence worth stating.** The bet the whole M12 deferral rested on — that going from counts to
counts-plus-instances is *additive* to a frozen `ICardCollection` — is still untested, because
nothing yet needs it. When M14 or M17 has a real caller, a satellite package may hold the instance
surface entirely and core may never widen at all. That is a better outcome than widening it now on
speculation.

---

## Work items

### 1. Core model

A `PrintRun` value type, and one new property on `CardDefinition`, expressing three states in a
single member:

| Value | Meaning |
|---|---|
| `null` | Fungible — every card that exists today |
| Unlimited | Instance-tracked, unnumbered |
| Limited, *n* | Instance-tracked and numbered; `IsLimited` is true |

- Authoring through `SetBuilder.AddCard`.
- **Overloads, not new optional parameters**, on both `SetBuilder.AddCard` and `CardDefinition`'s
  constructor. The M11 `SlotUpgrade` precedent: an optional parameter *changes* an existing
  signature rather than adding one, and the surface is frozen.
- Validation at catalogue build: a run of zero is refused — a printing that can never exist.

### 2. Duplicate protection

Rule 3, applied in `DuplicateProtection`, under both `ExcludeOwned` and `PreferNew`.

### 3. JSON schema version 3

One optional field on a card document. Version 2 set the precedent and it carries over unchanged:
versions 1 and 2 still read, and a document that *uses* the field while declaring an older version
is refused with its path and the version it needs. The writer emits it only when set, so
normalisation stays idempotent.

### 4. Tests

- Model and validation, including the variant question below
- Protection across all three printing kinds
- JSON round-trip, version gating, and error paths naming their document path
- **One new golden file** pinning the protection rule under a non-empty context
- Public API listing regenerated and reviewed as a design decision, not a test fix
- `Fortuitous.Consumer.NetStandard21` exercises the new members at `LangVersion 8.0` — and this is
  the moment to close the coverage gap measured on 2026-08-31, where that project reached only
  **22 of 50 public types** while CONTRIBUTING claims it compiles against the whole surface

### 5. Docs, on completion

ARCHITECTURE §2.4 revised in place from "deferred" to what shipped · §4.2 for the protection rule ·
§8 packaging table gains `Fortuitous.Minting` as a candidate · §13 rows for the four decisions ·
ROADMAP M12 → done and M17 reshaped into `Fortuitous.Minting` · CHANGELOG · GETTING-STARTED ·
CLAUDE.md key shapes.

---

## Sequence

1. **Model, validation, tests**
2. **Protection rule and its golden file** — and verify the seven existing golden files here, before
   anything else lands
3. **JSON version 3** and round-trip tests
4. **API listing and the consumer project**
5. **Docs**

Steps 1 and 2 are the only ones that can move a golden file, so they go first and alone. If the
safety net catches something there should be exactly one candidate explanation — the M5.1-before-M7
argument, applied again.

---

## How we will know it worked

Predictions, recorded before the work so they can be checked rather than rationalised afterwards:

- **All seven existing golden files stay byte-identical.** If one moves, the protection rule is
  reaching further than intended — that is a determinism break, not a file to regenerate.
- **The public API listing grows and loses nothing.** Anything removed or changed is a breaking
  change nobody asked for.
- **Coverage stays above the 84% line / 73% branch floors** on both measured assemblies.
- The `netstandard2.1` consumer compiles at `LangVersion 8.0` — the check that the new members are
  reachable from Unity and Godot.

---

## Sub-decisions to settle during implementation

- **Does a generated variant inherit its base card's print run?** Variants inherit name, rarity,
  tags and abstract card, but deliberately not `previousIds`. A foil `/50` alongside a base `/500`
  is the normal product shape, so the lean is **not inherited** — declared per variant, like
  `previousIds`. Decide it explicitly rather than falling into it.
- **Naming** of the type and property, which is permanent once shipped.
- **Whether a run of 1 is legal** — a true one-of-one. Probably yes, and worth a test either way.

---

## The seam with M17, recorded now

Minting `#47 of 500` is allocation from a finite sequence held in persisted, globally shared,
concurrently accessed state. If `PackOpener.Open` called a minter, three things break at once: the
opening stops being a pure function (§4.2), replay breaks because replaying would allocate a
different number or collide with the first, and the opening needs a transaction.

So the seam is two steps, and M17 never plugs into the engine:

```
PackOpener.Open(...)     pure, unchanged, replayable
   ↓ the result names the printings pulled
mint(...)                stateful, transactional, outside core
```

`OpenedCard.Card` already exposes the definition, so *"did this pull need minting?"* is answerable
from the result with **no new provenance API at all**.

Four problems M17 owns, none of which core is entitled to answer:

- **Allocation strategy** — sequential `#47 of 500`, or an opaque unique id.
- **Exhaustion.** Neither existing precedent transfers. Without-replacement exhaustion is a
  build-time error because it is knowable from content alone; duplicate protection reports
  `Exhausted` and draws anyway. Minting can do neither — when 500 of 500 are issued there is no
  number left to hand out, so it must refuse. That is a genuinely new third answer.
- **Concurrency** — two players pulling the same serialized card must not both receive `#47`. The
  same optimistic-concurrency problem already recorded for pity counters.
- **Idempotency** — a retried opening must not mint twice. That needs a stable key, and the replay
  record is the natural candidate since it already identifies which opening this was.

**Targeting**, under §8's rule that *anything on the path a game must walk matches core*: the
contract and in-memory allocators at `netstandard2.1`, because a single-player game may mint
locally; a durable SQL-backed allocator at `net8.0`+, which is M14's territory.
