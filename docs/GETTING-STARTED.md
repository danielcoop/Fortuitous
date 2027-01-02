# Getting started

The [README](https://github.com/danielcoop/Fortuitous#readme) shows the quickest way to open a pack. This
guide covers modelling a product you plan to ship, and the mistakes that are easy to make along the way.

Before you save a seed anywhere, read [the determinism guarantee](DETERMINISM.md).

## Contents

- [Packages](#packages)
- [Main types](#main-types)
- [Build a pack](#build-a-pack)
- [Import card data](#import-card-data)
- [Connect a player](#connect-a-player)
- [Read the result](#read-the-result)
- [Test your content](#test-your-content)
- [Common surprises](#common-surprises)

## Packages

| Package | Contains |
|---|---|
| `Fortuitous` | Domain model, builders, pack engine, PRNG, collection abstraction |
| `Fortuitous.Json` | Versioned content schema, source-generated converters, loader and writer. Also reads price lists |
| `Fortuitous.Scenarios` | Scripted randomness and provenance assertions, for your test project |
| `Fortuitous.Economy` | Pack and bundle prices in your own currencies, and free packs on a timer ([guide](ECONOMY.md)) |
| `Fortuitous.Storage` | Saves players, currency and numbered copies in your EF Core database. Servers and desktop only ([guide](STORAGE.md)) |
| `Fortuitous.Minting` | Numbers the copies of limited cards, such as #47 of 500, with no database ([guide](MINTING.md)) |
| `Fortuitous.Trading` | Describes and checks a trade between two players ([guide](TRADING.md)) |
| `Fortuitous.Generators` | Compile-time constants from a JSON content document ([guide](CONSTANTS.md)) |

The core package has one namespace per component, so the `using` lines at the top of a file show which
parts of the engine it uses:

| Namespace | What it is for |
|---|---|
| `Fortuitous.Cards` | Cards, sets and the catalogue: `CatalogueBuilder`, `Catalogue`, `CardDefinition`, `CardId`, `Rarity` |
| `Fortuitous.Packs` | Pack shapes: `PackDefinitionBuilder`, pools, filters, `Odds`, upgrades and pity rules |
| `Fortuitous.Opening` | Opening a pack and reading the result: `PackOpener`, `OpeningContext`, `OpeningResult` |
| `Fortuitous.Collections` | Telling the engine what the player owns: `ICardCollection`, `OwnedCards` |
| `Fortuitous.Randomness` | The generator: `Xoshiro256StarStar`, `IRandomSource` |

The runtime packages target **`netstandard2.1`**, except `Fortuitous.Storage`, which needs .NET 10. Unity
runs a .NET Standard 2.1 API profile and Godot 4.2+ targets .NET 8, and neither can use a `net10.0`
assembly. `Fortuitous.Generators` runs inside the compiler and is never deployed.

`Fortuitous.Json` uses only **source-generated** `System.Text.Json` converters, which it needs in order to
work under IL2CPP and Godot's AOT export. [Unity and Godot](PLATFORMS.md) says what is checked
automatically and what to check yourself before you ship to a device.

## Main types

```
Catalogue        your cards and sets, validated at construction
CardFilter       selects printings, by set, rarity, variant or tag
CardPool         a weighted set of printings a slot can draw from
PackDefinition   an ordered list of slots, each with a pool and an optional upgrade
OpeningContext   the player: collection, pity counters, duplicate-protection policy
```

You open a pack with one function: `PackOpener.Open(pack, context, random) → OpeningResult`.

The player's state goes in through the context, and the updated state comes back on the result. That is
why you can replay an opening, run many in parallel, or verify one on a server.

## Build a pack

### Names

Every authoring method takes a typed value, such as `CardId`, `SetId`, `Rarity`, `VariantDescriptor`,
`Tag` or `PityCounterKey`, and none takes a string. If you use a name more than once, declare it in one
place:

```csharp
static class Tier
{
    public static readonly Rarity Common = new("common");
    public static readonly Rarity Rare = new("rare");
}
```

If your content is in JSON, you do not need to write these by hand.
[`Fortuitous.Generators`](CONSTANTS.md) writes them for you.

A type cannot catch a misspelling, because `new Rarity("raer")` is a valid rarity. Instead, when you build
a pool, every name in its filter is checked against the catalogue, and an unknown one is refused. One bad
name among several is refused too. Otherwise the pool would still match the good names, and you could ship
it with a tier missing.

The snippets below assume you have constants like these. Pool, slot and pack names are still strings,
because they are only labels. You see them in results and error messages.

### Rarity

A card's rarity is a **label** and says nothing about how often you pull it. The pack decides that:

```csharp
var pack = builder
    .AddSlots(7, "common",  builder.Pool("commons",  set.Rarity(Tier.Common)))
    .AddSlots(3, "uncommon", builder.Pool("uncommons", set.Rarity(Tier.Uncommon)))
    .AddSlot("rare", builder.Pool("rares", set.Rarity(Tier.Rare)),
        new SlotUpgrade(1, 7, mythics))
    .Build();
```

Mythics are hard to pull here because only one slot can upgrade to one, and it does so one time in seven.
This means that:

- Changing your odds **never touches card data**. You edit the pack.
- The same card can be common in a starter pack and rare in a premium one.
- You can give a card a different rarity label if your packs need it ([Printed rarity](#printed-rarity)).

### Upgrades

Most modern products have more than one upgrade. A rare slot can become a mythic, and a mythic can become
a secret. An odds sheet gives the second number **relative to the first**:

```csharp
// "1 in 8 rares is a mythic. 1 in 25 of those is a secret."
var secret = new SlotUpgrade(1, 25, secrets, new PityRule(Pity.Secret, threshold: 200), null);
var mythic = new SlotUpgrade(1, 8,  mythics, new PityRule(Pity.Mythic, threshold: 30), secret);

var pack = builder
    .AddSlots(10, "common", commons)
    .AddSlot("rare", rares, mythic)
    .Build();
```

A chain of upgrades follows these rules:

- **Each tier's odds are relative to the tier below.** `1 in 25` is one in twenty-five *mythics*,
  not one in twenty-five packs. Nesting one upgrade inside the other is what says so.
- **Each tier has its own guarantee.** "Guaranteed mythic every 30, guaranteed secret every 200"
  is two `PityRule`s on one slot.
- **A guarantee counts attempts at its own tier.** The secret tier is only attempted when the
  mythic tier fires, so `threshold: 200` means 200 mythics. If you want it to mean 200 packs, put
  the rule on a tier that every pack reaches.
- **The result says how far the card went.** `card.UpgradeTier` is 0, 1 or 2, and `card.UpgradeSource`
  tells you whether *that* tier came from the roll or from the guarantee.

Two tiers of one slot cannot share a pity counter key, because one counter cannot record the misses of
both. A pack that tries will not build. Two separate *slots* can share a key.

### Odds

You can write odds the way an odds sheet does:

```csharp
var chase = builder.PoolBuilder("chase")
    .Add(Cards.LegendaryDragon, Odds.OneIn(8))  // exactly 1 in 8
    .Rest(set.RarityAtLeast(Tier.Rare))         // everything else shares the remainder
    .Build();
```

`CardPoolBuilder` gives all the shares a common denominator and converts them to whole-number weights
**exactly**, with no rounding. To show the odds to players, read them back with `CardPool.TryGetOdds`. A
pool uses weights *or* odds. It cannot use both, because a mixture has no single meaning.

### Filters

A filter has four axes: set, rarity, variant and tag. A card has to match every axis you use. Each method
on `CardFilter` adds an **alternative** within its own axis:

```csharp
CardFilter.Any
    .FromSet(Sets.Emberfall)         // set axis
    .Rarity(Tier.Common)             // rarity axis
    .WithoutVariant()                // variant axis: base printings only
    .Tagged(Tags.Core)               // tag axis
```

Calling a method twice widens its axis:
`Any.RarityAtLeast(Tier.Rare).Rarity(Tier.Promo)` means "rare or better, **or** a promo".

**Comparisons never match an unranked tier.** A rarity that is not on the catalogue's `RarityLadder` is
unranked, and `RarityAtLeast` and `RarityBetween` exclude it. A promo can therefore never reach a slot that
did not name it. The catch is that a slot meant to hold "anything good" leaves these tiers out without
telling you. Name them with `Rarity(...)` when you want them.

### Foils

Foils make it easy to get a pool wrong without noticing. A generated foil is a **separate
printing** with the same rarity as its base card, so a filter on rarity alone matches both:

```csharp
set.Rarity(Tier.Common)                    // every common, including every foil common
set.Rarity(Tier.Common).WithoutVariant()   // the 81 base commons, which is what you meant
set.Variant(Variants.Foil)                 // the foil slot: any rarity, foil finish
```

When we modelled a real set, the first line matched 162 printings instead of 81. You get no error, but the
pool is twice the size it should be, and common slots give out foils that belong in the foil slot.

## Import card data

### Printed rarity

Settle this first. Card databases give the rarity *printed on the card*. Your pack slots need the rarity
*used to fill the pack*, and the two are not always the same.

For example, Scryfall lists Magic's basic lands as **common**, which is what the card says. In a pack,
though, basics come from their own slot and never from the common slots. If you import the printed rarity as
it is, five basics land in the common pool and skew every common draw in the product.

To fix it, give them a tier of your own when you import them, and leave that tier off the ladder:

```csharp
.WithRarityLadder(Tier.Common, Tier.Uncommon, Tier.Rare, Tier.Mythic)   // Tier.Land is deliberately absent
```

A filter only reaches a tier that is off the ladder by naming it, so `RarityAtLeast(Tier.Rare)` can never
pick up a basic land by accident.

### Variants

You declare variants on the card. Each one becomes a separate printing, placed straight after its base
card:

```jsonc
{ "id": "blb-42", "name": "Ember Moth", "rarity": "common",
  "variants": [ { "variant": "foil", "idSuffix": "-foil" } ] }
```

A generated variant inherits the name, rarity, tags and abstract card. It never inherits `printRun` or
`previousIds`. If it took `previousIds`, several printings would claim the same old id, and the catalogue
would refuse to build.

### Card ids

You choose the ids. Within one catalogue, the library refuses duplicates, malformed ids and **alias
collisions**, and warns about ids that differ only by case. It cannot see your previous release. If you
reuse an id that meant a different card in a player's saved collection, nothing will tell you, unless you keep
a [content manifest](MANIFEST.md).

When you rename an id, declare the old one:

```csharp
set.AddCard(new("emberfall-042"), "Ember Moth", Tier.Common,
    previousIds: new[] { new CardId("emberfall-42") });
```

Looking up the old id then finds the renamed card, without telling you. If you want to update stored data,
`Catalogue.Resolve` reports when that happened.

## Connect a player

On a server, [`Fortuitous.Storage`](STORAGE.md) loads the collection and saves card counts and pity
counters for you. This section explains what it does, and how to do the same with your own save data.

### Owned cards

To tell the engine what the player owns, implement `ICardCollection`. It has one method, which the engine
calls **once per pool per opening**:

```csharp
public sealed class SaveFileCollection : ICardCollection
{
    public OwnedCards GetOwned(IReadOnlyList<CardId> ids)
    {
        // ids are the printings in one pool. Answer for all of them at once.
    }
}
```

With a method like `bool Owns(CardId)`, duplicate protection would query your database once for every
candidate in every slot. To check the number of calls in a test, use `RecordingCardCollection` from
`Fortuitous.Scenarios`.

**Your implementation must only read.** If the collection changes during an opening, or gives two different
answers, you cannot replay that opening, and nothing reports it. The safest choice is to give the engine an
immutable snapshot.

### Seeds

Every draw changes the generator's state, and a generator is **not thread-safe**. Register a `SeedSource` as
the singleton instead, and use the seed it gives you to make a new generator for each opening:

```csharp
builder.Services.AddSingleton<SeedSource>();

public OpeningResult Open(PackDefinition pack, OpeningContext context)
{
    var seed = _seeds.Next();                       // persist it with the opening
    return PackOpener.Open(pack, context, new Xoshiro256StarStar(seed));
}
```

Nothing warns you about a shared generator. Every pack still looks right, but each one depends on every
pack opened before it, so none can be replayed from the seed you saved. Seeds from `SeedSource` come
from the operating system's cryptographic generator, so a player who learns one seed cannot predict the
next pack.

### Pity counters

Pass in the counters you saved last time, and save the updated ones after each opening:

```csharp
var context = new OpeningContext(collection, savedCounters, DuplicateProtection.PreferNew(4));
var result = PackOpener.Open(pack, context, new Xoshiro256StarStar(seed));

Save(result.UpdatedPityCounters);   // ← without this the guarantee never arrives
```

The engine remembers nothing between openings, so an unsaved counter never moves. You may not hear about
it, because to a player it looks like bad luck.

Two more things about pity:

- **Thresholds count attempts, not packs.** An attempt is one slot resolving an upgrade that carries the
  rule. A pack with two such slots sharing a counter key advances it twice, so "guaranteed at 12" is not
  "guaranteed every 12 packs" unless the pack has exactly one such slot. On a multi-tier slot, a higher
  tier is attempted only when the tier below it fires, so its threshold counts those. See
  [Upgrades](#upgrades).
- **A counter key is saved data.** Declare each `PityCounterKey` once and never change its text. A
  key your storage does not hold reads as zero misses forever, so check them when you load your content:

```csharp
foreach (var key in pack.PityCounterKeys)
{
    if (!storage.KnowsCounter(key)) { /* your content and your storage disagree */ }
}
```

### Duplicate protection

There are three settings:

```csharp
DuplicateProtection.None            // off
DuplicateProtection.ExcludeOwned    // owned cards removed from the pool entirely
DuplicateProtection.PreferNew(4)    // unowned cards four times as likely
```

The pool is adjusted **before** the slot's one selection roll. Drawing a card, rejecting it and drawing
again would skew the odds you wrote. If the player already owns everything a slot could offer,
`ExcludeOwned` does not fail. It reports `DuplicateProtectionOutcome.Exhausted` on that card.

It has two limits:

- You set it on the **context**, so it applies to every slot. You cannot protect the rare slot and leave the
  commons unprotected.
- It only looks at what the player **already owned**. Cards drawn earlier in the same pack do not count as
  owned for later slots.

## Read the result

```csharp
foreach (var opened in result.Cards)      // slot order; core defines no reveal order
{
    opened.Card;                // the CardDefinition
    opened.SlotIndex;           // which slot produced it
    opened.PoolName;            // the pool it was drawn from: the upgrade pool if one fired
    opened.WasUpgraded;         // did this slot's upgrade fire at all
    opened.UpgradeTier;         // how far up the chain: 0 none, 1 the slot's own, 2 the next
    opened.UpgradeSource;       // Roll (luck) or Pity (bad-luck protection), at that tier
    opened.DuplicateProtection; // NotApplied, Applied, or Exhausted
}
```

You can use this for a reveal sequence, an analytics event or a "why did I get this?" screen. How it looks
is up to you.

To verify an opening later, save `result.ReplayRecord`. [What to
save](DETERMINISM.md#what-to-save) has the full list.

## Test your content

`Fortuitous.Scenarios` lets a test choose the outcome, so you do not have to search for a seed:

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

If the script runs out of values, or a value is out of range, it throws. That way, a script
that no longer matches your pack fails the test.

For a real product, you can also do what [example
10](https://github.com/danielcoop/Fortuitous/tree/main/examples/10-real-product-validation) does: open a few
hundred thousand packs and compare the rates you measure with the odds you published. This catches content
where every card and pool is valid but the overall rates are wrong.

**Check whether published odds are per slot or per pack.** If you compare a rate per pack with odds per
slot, you will see errors that do not exist.

## Common surprises

These are all deliberate. [Architecture](ARCHITECTURE.md) gives the reasons.

### Repeated cards in a pack

A pack can contain the same card twice, unless you ask it not to. Slots are independent, so three
common slots sharing a pool can all produce the same common. In a set of realistic size, about a quarter of
packs contain a repeat. Duplicate protection does not change this, because it only looks at what the player
already owned.

If you are modelling a physical product, you almost certainly want to turn this off for the pool:

```csharp
var commons = builder.PoolBuilder("commons")
    .AddAll(set.Rarity(Tier.Common).WithoutVariant())
    .WithoutReplacement()          // one pack never draws the same printing twice
    .Build();
```

It is **off by default** because turning it on changes the results for every seed that draws from that
pool. It takes no extra draws. A pack will not build if more of its slots can reach the pool than the pool
has entries.

### Replaying with a different collection

The same seed under a different collection is a different opening. Duplicate protection reshapes
the pool before the roll, which changes the range the generator draws from. To replay an opening, you need
the same context as well as the same seed.

### Limited cards

A card can be limited to a number of copies. Say so where you add it:

```csharp
set.AddCard(new("gold-001"), "Ignis", Tier.Mythic, PrintRun.Limited(500));
```

In JSON, write `"printRun": { "size": 500 }` and set `"schemaVersion": 3`. Duplicate protection then stops
treating a second copy as a duplicate, because #47 and #48 are different things to own. Each printing has
its own limit, so a base card can be limited to 500 and its foil to 50.

**An opening does not number the copies or stop at 500.** Openings share nothing, so they cannot know how
many have been pulled. Numbering is a second step. `Fortuitous.Minting` does it for a save file, and
`Fortuitous.Storage` for a database. See [Numbering copies](MINTING.md).

### Collections

A collection is a count per printing. It does not say which copies a player holds. Two players can swap cards
with [`Fortuitous.Trading`](TRADING.md).

### Your game's own data

A card has no fields for your game's own data. Keep art, stats, flavour text and anything else in your
own tables, keyed by `CardId`.

### Writing JSON

Content you write back out may look different. `JsonContent.Write` lists every entry in a pool, because a
built pool no longer knows whether it came from a filter or a set of odds. The new document opens
**identically** for every seed, even though it may not look like the one you wrote. Writing it again gives the
same bytes, so you can still compare versions.

### Unknown JSON properties

Unknown JSON properties are rejected. A document containing `"rarties"` fails to load. If the property were
ignored, every rarity would be left unset without an error. The downside is that an older loader cannot skip
fields that a later schema adds.
