# Getting started

The [README](../README.md) shows the shortest path from nothing to an opened pack. This guide is
for the next day — modelling a product you actually intend to ship, and the handful of places where
the obvious move is the wrong one.

Read [DETERMINISM.md](DETERMINISM.md) before you persist a seed anywhere.

---

## Contents

1. [Install and target frameworks](#1-install-and-target-frameworks)
2. [The five types you need](#2-the-five-types-you-need)
3. [Modelling a product](#3-modelling-a-product)
4. [Importing real card data](#4-importing-real-card-data)
5. [Wiring in the player](#5-wiring-in-the-player)
6. [Reading a result](#6-reading-a-result)
7. [Testing your content](#7-testing-your-content)
8. [Things that will surprise you](#8-things-that-will-surprise-you)

---

## 1. Install and target frameworks

| Package | Contains |
|---|---|
| `Fortuitous` | Domain model, builders, pack engine, PRNG, collection abstraction |
| `Fortuitous.Json` | Versioned content schema, source-generated converters, loader and writer. Also reads price lists |
| `Fortuitous.Scenarios` | Scripted randomness and provenance assertions — reference it from your test project |
| `Fortuitous.Economy` | Pack and bundle prices in your own currencies, and free packs on a timer ([ECONOMY.md](ECONOMY.md)) |
| `Fortuitous.Storage` | Saves players, currency and numbered copies in your EF Core database — servers and desktop only ([STORAGE.md](STORAGE.md)) |
| `Fortuitous.Minting` | Numbers the copies of limited cards, #47 of 500, with no database ([MINTING.md](MINTING.md)) |
| `Fortuitous.Generators` | Compile-time constants from a JSON content document — see [CONSTANTS.md](CONSTANTS.md) |

Core is split into one namespace per component, so the `using` lines at the top of a file say which
parts of the engine it touches:

| Namespace | What you reach for it for |
|---|---|
| `Fortuitous.Cards` | Cards, sets and the catalogue: `CatalogueBuilder`, `Catalogue`, `CardDefinition`, `CardId`, `Rarity` |
| `Fortuitous.Packs` | Pack shapes: `PackDefinitionBuilder`, pools, filters, `Odds`, upgrades and pity rules |
| `Fortuitous.Opening` | Opening a pack and reading the result: `PackOpener`, `OpeningContext`, `OpeningResult` |
| `Fortuitous.Collections` | Telling the engine what the player owns: `ICardCollection`, `OwnedCards` |
| `Fortuitous.Randomness` | The generator: `Xoshiro256StarStar`, `IRandomSource` |

The first three target **`netstandard2.1`**, which is a deliberate choice rather than a legacy one: Unity
runs a .NET Standard 2.1 API profile and Godot 4.2+ targets .NET 8, and neither can consume a
`net10.0` assembly. Anything that runs .NET Standard 2.1 or newer can consume them. `Fortuitous.Generators` runs inside the compiler and is never deployed.

The `Fortuitous.Json` loader uses **source-generated** `System.Text.Json` converters throughout,
which is what keeps it working under IL2CPP and Godot's AOT export. See
[PLATFORMS.md](PLATFORMS.md) for what is verified automatically and what you should check yourself
before shipping to a device.

## 2. The five types you need

```
Catalogue        your cards and sets, validated at construction
CardFilter       selects printings — by set, rarity, variant, tag
CardPool         a weighted set of printings a slot can draw from
PackDefinition   an ordered list of slots, each with a pool and an optional upgrade
OpeningContext   the player: collection, pity counters, duplicate-protection policy
```

And one function: `PackOpener.Open(pack, context, random) → OpeningResult`.

There is no hidden state anywhere in that line. State goes in on the context and comes back out on
the result, which is what makes an opening replayable, parallelisable and verifiable server-side.

## 3. Modelling a product

### Names are typed values, declared once

Every authoring method takes a typed value — `CardId`, `SetId`, `Rarity`, `VariantDescriptor`, `Tag`,
`PityCounterKey` — and there is no overload that takes a string. Declare each name you use more than
once in one place:

```csharp
static class Tier
{
    public static readonly Rarity Common = new("common");
    public static readonly Rarity Rare = new("rare");
}
```

If your content is in JSON, do not write these by hand: [CONSTANTS.md](CONSTANTS.md) generates them.

A type cannot catch a misspelling, because `new Rarity("raer")` is a valid rarity. So building a pool
checks every name in its filter against the catalogue and refuses one it has never heard of. That
includes one bad name among several, which would otherwise still match the others and ship a pool
with a tier missing.

The snippets below assume constants like these. Pool, slot and pack names stay strings: they are
labels, and only ever appear in provenance and diagnostics.

### Rarity is a label; probability lives in the pack

This is the decision most likely to be fought at first, and the one that pays off fastest. A card
does not carry a pull probability. It carries a **label**, and the pack decides how often that
label appears:

```csharp
var pack = builder
    .AddSlots(7, "common",  builder.Pool("commons",  set.Rarity(Tier.Common)))
    .AddSlots(3, "uncommon", builder.Pool("uncommons", set.Rarity(Tier.Uncommon)))
    .AddSlot("rare", builder.Pool("rares", set.Rarity(Tier.Rare)),
        new SlotUpgrade(1, 7, mythics))
    .Build();
```

A mythic is not rare because it has a low weight. It is rare because one slot in the pack upgrades
to it one time in seven. Consequences worth knowing up front:

- Rebalancing your economy **never touches card data**. You edit the pack.
- The same card can be common in a starter pack and rare in a premium one.
- You can relabel a card's rarity for collation purposes without lying about the card — see §4.

### Products with more than two tiers

Most modern products do not stop at one upgrade. The rare slot becomes a mythic, and a mythic
sometimes becomes a secret — and the odds sheet writes the second number **relative to the first**:

```csharp
// "1 in 8 rares is a mythic. 1 in 25 of those is a secret."
var secret = new SlotUpgrade(1, 25, secrets, new PityRule(Pity.Secret, threshold: 200), null);
var mythic = new SlotUpgrade(1, 8,  mythics, new PityRule(Pity.Mythic, threshold: 30), secret);

var pack = builder
    .AddSlots(10, "common", commons)
    .AddSlot("rare", rares, mythic)
    .Build();
```

Four things follow, and they are all what an odds sheet already assumes:

- **Each tier's odds are relative to the tier below.** `1 in 25` is one in twenty-five *mythics*,
  not one in twenty-five packs. That is why upgrades nest rather than sitting in a flat list — a
  list cannot say which of the two it means.
- **Each tier has its own guarantee.** "Guaranteed mythic every 30, guaranteed secret every 200"
  is two `PityRule`s on one slot, which a single upgrade could not express.
- **A guarantee counts attempts at its own tier.** The secret tier is only attempted when the
  mythic tier fires, so `threshold: 200` means 200 mythics. If you want it to mean 200 packs, put
  the rule on a tier that every pack reaches.
- **Provenance says how far it went.** `card.UpgradeTier` is 0, 1 or 2, and `card.UpgradeSource`
  tells you whether *that* tier came from the roll or from the guarantee.

Two tiers of one slot may not share a pity counter key — the pack refuses to build — because one
counter cannot record the misses of both. Two separate *slots* sharing a key is fine and
deliberate.

### Odds authoring, and why it is exact

Designers write odds sheets, not weights. So write odds:

```csharp
var chase = builder.PoolBuilder("chase")
    .Add(Cards.LegendaryDragon, Odds.OneIn(8))  // exactly 1 in 8
    .Rest(set.RarityAtLeast(Tier.Rare))         // everything else shares the remainder
    .Build();
```

`CardPoolBuilder` puts every authored share over a common denominator and converts to integer
weights **exactly** — no rounding anywhere — and `CardPool.TryGetOdds` reads the authored form back
out for display. A pool is authored in weights *or* odds, never a mixture, because a pool that was
half one and half the other has no single meaning.

### Filters: four axes, ANDed

Every method on `CardFilter` adds an **alternative** within its own axis, and the axes are combined
with AND.

```csharp
CardFilter.Any
    .FromSet(Sets.Emberfall)         // set axis
    .Rarity(Tier.Common)             // rarity axis
    .WithoutVariant()                // variant axis — base printings only
    .Tagged(Tags.Core)               // tag axis
```

Calling a method twice widens its axis rather than narrowing the filter:
`Any.RarityAtLeast(Tier.Rare).Rarity(Tier.Promo)` reads as "rare-or-better **or** a promo".

**Comparisons never match an unranked tier.** A rarity that is not on the catalogue's
`RarityLadder` is unranked, and `RarityAtLeast` and `RarityBetween` exclude it. This is
deliberately conservative — a promo can never leak into a slot that did not name it — and the cost
is that a slot meaning "anything good" silently excludes side tiers. Name them with `Rarity(...)`
when you want them.

### If your product has foils, use the variant axis

This is the single most common way to get a pool quietly wrong. A generated foil is a **separate
printing** that inherits its base card's rarity, so:

```csharp
set.Rarity(Tier.Common)                    // every common — including every foil common
set.Rarity(Tier.Common).WithoutVariant()   // the 81 base commons, which is what you meant
set.Variant(Variants.Foil)                 // the foil slot: any rarity, foil finish
```

Modelling a real set, the first line matched 162 printings where 81 were wanted. Nothing about that
looks wrong from the outside; the pool just has twice as many entries and every common draw is
skewed toward printings that should have been in the foil slot.

## 4. Importing real card data

### Decide whether the publisher's rarity is the rarity your pack needs

**This is the first thing to settle, and it is not a data-cleaning question.** Card databases report
rarity *as printed*. Your pack slots need rarity *as collated*, and they are not always the same
label.

The worked example: Scryfall reports Magic's basic lands as **common**, which is true of the card.
It is not true of the pack — basics come from a slot of their own and never from the common slots.
Importing the printed rarity faithfully puts five basics into the common pool and quietly wrongs
every common draw in the product.

The fix is to relabel them on import to a tier of your own, off the ladder:

```csharp
.WithRarityLadder(Tier.Common, Tier.Uncommon, Tier.Rare, Tier.Mythic)   // Tier.Land is deliberately absent
```

An off-ladder tier can only be reached by naming it explicitly, so `RarityAtLeast(Tier.Rare)` can never
reach a basic land by accident. This is the conservative comparison rule from §3 doing useful work.

### Variants are generated at authoring time

A card declares its variants and they expand into separate printings, immediately after the base
card in authoring order:

```jsonc
{ "id": "blb-42", "name": "Ember Moth", "rarity": "common",
  "variants": [ { "variant": "foil", "idSuffix": "-foil" } ] }
```

Generated variants inherit name, rarity, tags and abstract card. They never inherit `printRun` or `previousIds` —
copying an alias onto several printings would make all of them claim one retired id, and the
catalogue refuses to build.

### Ids must be stable, and core can only help so much

Ids are yours. Core validates what it can see inside one catalogue — duplicates, malformed ids,
broken links, and **alias collisions** — and warns about ids differing only by case. It cannot see
your previous release, so it cannot tell you that an id you reused used to mean something else in a
player's saved collection.

Declare renames rather than performing them:

```csharp
set.AddCard(new("emberfall-042"), "Ember Moth", Tier.Common,
    previousIds: new[] { new CardId("emberfall-42") });
```

Lookups fall back through aliases silently; `Catalogue.Resolve` reports when a redirection happened,
if you want to migrate stored data.

## 5. Wiring in the player

### `ICardCollection` is bulk-shaped on purpose

One method, asked **once per pool per opening**:

```csharp
public sealed class SaveFileCollection : ICardCollection
{
    public OwnedCards GetOwned(IReadOnlyList<CardId> ids)
    {
        // ids are the printings in one pool. Answer for all of them at once.
    }
}
```

If this were `bool Owns(CardId)`, duplicate protection would call it once per candidate per slot —
an N+1 against your database, executed inside the selection loop. It is asked outside that loop
instead, and `RecordingCardCollection` in `Fortuitous.Scenarios` counts the calls so a regression is
visible in a test rather than in production.

**Implementations must be pure reads.** A collection that mutates under a running opening, or
answers differently between two calls within one opening, breaks replayability with no signal at
all. Hand the engine an immutable snapshot if you want a hard guarantee.

### Share a seed source, never a generator

A generator is mutable state that every draw advances, and it is **not thread-safe**. Register a
`SeedSource` as the singleton instead, and build a generator per opening from the seed it hands
out:

```csharp
builder.Services.AddSingleton<SeedSource>();

public OpeningResult Open(PackDefinition pack, OpeningContext context)
{
    var seed = _seeds.Next();                       // persist it with the opening
    return PackOpener.Open(pack, context, new Xoshiro256StarStar(seed));
}
```

A shared generator does not fail loudly. Every pack still looks right; each one just depends on
every pack opened through that generator before it, so none of them can be replayed from the seed
you saved. Seeds from `SeedSource` come from the operating system's cryptographic generator, so a
player who learns one seed cannot predict the next pack.

### Pity counters advance only if you save them

```csharp
var context = new OpeningContext(collection, savedCounters, DuplicateProtection.PreferNew(4));
var result = PackOpener.Open(pack, context, new Xoshiro256StarStar(seed));

Save(result.UpdatedPityCounters);   // ← without this the guarantee never arrives
```

The engine holds nothing between openings. A caller who ignores `UpdatedPityCounters` leaves the
counter frozen at zero forever, which is indistinguishable from bad luck and will be reported as
one.

Two more things about pity:

- **Thresholds count attempts, not packs.** An attempt is one slot resolving an upgrade that carries
  the rule. A pack with two such slots sharing a counter key advances it twice, so "guaranteed at
  12" is not "guaranteed every 12 packs" unless the pack has exactly one such slot. On a multi-tier
  slot, a higher tier is only attempted when the tier below it fires, so its threshold counts those
  — see [Products with more than two tiers](#products-with-more-than-two-tiers).
- **A counter key is saved data.** Declare each `PityCounterKey` once and never change its text: a
  key your storage does not hold reads as zero misses forever. Validate them at load time:

```csharp
foreach (var key in pack.PityCounterKeys)
{
    if (!storage.KnowsCounter(key)) { /* your content and your storage disagree */ }
}
```

### Duplicate protection reweights; it never redraws

```csharp
DuplicateProtection.None            // off
DuplicateProtection.ExcludeOwned    // owned cards removed from the pool entirely
DuplicateProtection.PreferNew(4)    // unowned cards four times as likely
```

The pool is reshaped **before** the single selection roll. Rejection sampling would skew the odds
you authored, so it is not used. When a player owns everything a slot could offer, `ExcludeOwned`
reports `DuplicateProtectionOutcome.Exhausted` on that card rather than failing.

Two properties worth knowing:

- It is **context-level**: it applies to every slot. "The rare slot is protected, commons are not"
  is a real product shape and is not currently expressible.
- It protects against what the player **already owned**, not against the pack in progress. Cards
  drawn earlier in the same pack do not count as owned for later slots.

## 6. Reading a result

```csharp
foreach (var opened in result.Cards)      // slot order; core defines no reveal order
{
    opened.Card;                // the CardDefinition
    opened.SlotIndex;           // which slot produced it
    opened.PoolName;            // the pool actually drawn from — the upgrade pool if one fired
    opened.WasUpgraded;         // did this slot's upgrade fire at all
    opened.UpgradeTier;         // how far up the chain: 0 none, 1 the slot's own, 2 the next
    opened.UpgradeSource;       // Roll, or Pity — luck, or bad-luck protection, at that tier
    opened.DuplicateProtection; // NotApplied, Applied, or Exhausted
}
```

That is enough to drive a reveal sequence, an analytics event, and a "why did I get this?" screen
without the library taking any position on presentation.

For verification rather than presentation, use `result.ReplayRecord` — see
[DETERMINISM.md §3](DETERMINISM.md#3-what-to-persist-in-order-to-replay) for what to persist.

## 7. Testing your content

Reference `Fortuitous.Scenarios` and **stop hunting for seeds**:

```csharp
// Force the mechanic, whatever the content looks like.
var result = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysLowest);
OpeningResultAssert.Upgraded(result, slotIndex: 10);

// Or script the draws directly, in the engine's draw order: per slot, one upgrade roll
// per tier of the slot's chain that is reached, then the selection roll.
var scripted = new ScriptedRandomSource(0, 3, 0, 7);

// A slot several tiers deep reports how far up it went.
OpeningResultAssert.UpgradedToTier(result, slotIndex: 10, tier: 2);
```

Both exhaustion and out-of-range scripted values throw, so a script that drifts out of step with
your pack fails loudly rather than silently testing something else.

For a real product, consider what `examples/10-real-product-validation` does: open a few hundred
thousand packs and compare the measured rates against the odds you published. It catches the class
of error that no unit test does — content that is individually correct and collectively wrong.

One warning from doing exactly that: **published odds are stated at a particular granularity.**
Comparing a pack-level measurement against a slot-level claim manufactures bugs that do not exist.
The first divergence that exercise reported was the validator's fault, not the model's.

## 8. Things that will surprise you

Each of these is deliberate and recorded in [ARCHITECTURE.md](ARCHITECTURE.md) with its rationale.

**A pack can contain the same card twice — unless you ask it not to.** Slots are independent, so
three common slots sharing a pool can all produce the same common; in a realistically sized set that
is about a quarter of packs. Duplicate protection does not change it, because that protects against
what the player already owned rather than against the pack in progress.

If you are modelling a physical product, you almost certainly want the pool property that turns this
off:

```csharp
var commons = builder.PoolBuilder("commons")
    .AddAll(set.Rarity(Tier.Common).WithoutVariant())
    .WithoutReplacement()          // one pack never draws the same printing twice
    .Build();
```

It is **opt-in** because turning it on changes results for every seed drawing from that pool — it
removes entries before the selection roll, which changes the bound handed to the generator. It costs
no extra draws, and a pack with more slots reaching the pool than the pool has entries is refused
when you build it rather than failing mid-opening.

**The same seed under a different collection is a different opening.** Duplicate protection reshapes
the pool before the roll, which changes the bound handed to the generator. The context is a term of
the determinism contract, not a decoration on it.

**A card can be limited to so many copies.** Say so where you add it:

```csharp
set.AddCard(new("gold-001"), "Ignis", Tier.Mythic, PrintRun.Limited(500));
```

or `"printRun": { "size": 500 }` in JSON, at `"schemaVersion": 3`. Duplicate protection then stops
treating a second copy as a duplicate, because #47 and #48 are different things to own. Each printing
states its own run, so a foil can be limited to 50 beside a base card limited to 500.

**It does not number the copies or stop at 500.** Openings share nothing, so they cannot know how many
have been pulled. Keep that count in your own storage, and check it before you grant the card.

**A collection is a count per printing.** Which copies a player holds is yours to record.

**Core carries no consumer data.** No art, no stats, no flavour text, no game-specific fields. Those
live in your own side tables keyed by `CardId`. This is what keeps a card data-shaped and gameplay a
genuinely optional layer.

**Writing content back out normalises it.** `JsonContent.Write` emits pools as explicit entries,
because a built pool no longer knows whether a filter or a set of odds produced it. Round-tripping
preserves **behaviour**, not authoring shape — the normalised document opens identically for every
seed, and normalisation is idempotent, so the output still works as a baseline to diff against.

**Unknown JSON properties are rejected, not ignored.** A document containing `"rarties"` fails to
load rather than defaulting every rarity silently. The cost is that a v1 loader cannot skip fields a
later schema adds, which `schemaVersion` gating already implied.
