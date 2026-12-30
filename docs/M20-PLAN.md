# M20 — `Fortuitous.Economy`: implementation plan

**Status: done, 2026-12-30.** The owner took recommendation A on all three choices and renamed it from
`Fortuitous.Currency`. The text below is the plan as it was agreed.

> **What the work settled.**
>
> - **Currency is taken only when the call names it.** The plan had `Pay` fall back to the price by
>   itself, so a second tap on a "free pack" button would have spent coins.
> - **A repeated request must be recognised before paying.** The money is already gone, so it would
>   have been told "not enough gems" about a pack it had opened. `WasSavedAsync` was added for this.
> - **One opening id for saving and numbering works by marking the row** as saved and awaiting its
>   numbers. Rows from before `rc.4` default to "numbered", which is what they are.
> - **A smaller starting supply is set by the game**, with `WithFreePacks`, and not by the rule. A rule
>   could not start the timer for a player who has never been saved.

> **Added at the owner's request after the first review:**
>
> - **Bundle prices**, which never use free packs. Mixing the two would need a rule for half a bundle.
> - **Price lists in JSON**, as a document of their own with its own version. Inside the content
>   document they would have needed schema version 4, and a sale would mean shipping the card file.
>   The cost is that `Fortuitous.Json` now depends on `Fortuitous.Economy`.
> - **`ShortenWait` and `SkipWait`**, which charge nothing: the game decides what they cost. A full
>   supply is refused, so that a game which charges first does not charge for nothing.
> - **A history**, off unless asked for, because it only grows. Each step is recorded as it is made
>   rather than worked out from the saved balance, which would hide a purchase and a payment in one save.

A game says what each pack costs, and gives players free ones on a timer. When a player opens a pack,
Fortuitous uses a free one if they have it, takes the price if not, and refuses if they have neither.

**Already agreed with the owner:** several currencies, not one. Free packs come back on a timer or at a
daily reset. Real-money payments, refunds and store receipts stay out.

---

## Choices for the owner

### 1. A request is sent twice because the answer was lost. Is the player charged twice?

Two taps at the same moment are already safe: `PlayerStore` lets one save win. A retry *after* the
first finished is different. Today only `CopyStore` notices, and only games with numbered cards use it.

| | Result |
|---|---|
| **A. Charged once (recommended)** | `SaveAsync` can take the opening's id and refuses one it has seen. Costs one small row per pack |
| B. Leave it to the game | Less to build, but every game that sells packs has to solve it |

### 2. What does a new player start with?

| | Result |
|---|---|
| **A. A full set of free packs (recommended)** | Someone new can open two at once. A game can choose a lower number |
| B. None, and the timer starts | Someone new has nothing to do for 12 hours |

### 3. Can a pack have more than one price?

| | Result |
|---|---|
| **A. Yes: 100 coins *or* 5 gems (recommended)** | The game says which one the player picked |
| B. One price per pack | Simpler, but changing it later would break everyone's code |

---

## How it would look

A sketch. The names are not final.

```csharp
// Once, at start-up.
var daily = new FreePackId("daily");

var prices = new PriceListBuilder()
    .FreePacks(daily, FreePacks.Every(TimeSpan.FromHours(12), holdUpTo: 2))
    .Pack(booster, pack => pack.Free(daily).Price(Coins, 100).Price(Gems, 5))
    .Pack(premium, pack => pack.Free(daily).Price(Gems, 20))
    .Build();

// For each opening.
var player = await store.LoadAsync(userId);
player = player.Pay(prices, booster, now);              // the free one first, or throws
var result = PackOpener.Open(booster, player.CreateContext(), rng);
await store.SaveAsync(player.Apply(result), openingId);
```

Without a database, the same rules work on a `Purse` that the game keeps in its own save file:
`purse = purse.Pay(prices, booster, now)`.

- **Packs can share free openings.** Above, a player gets two in total, not two of each. A game that
  wants two of each gives each pack its own `FreePackId`.
- **`prices.Quote(purse, booster, now)`** says what opening would cost and when the next free one
  arrives, so a game can draw its button and countdown.
- **The daily form** is `FreePacks.Daily(2, resetsAt: ...)`. Unused ones do not carry over. The reset
  is one moment for everybody, given in UTC, so moving time zone gains nothing.

---

## The rules

**Time is passed in, never read.** Fortuitous never looks at the clock, as it never makes its own
randomness. That keeps results repeatable and tests instant.

**The timer keeps what is owed.** A player holding one, eleven hours into the next, who spends it still
waits one hour and not twelve. A player holding two is not accruing, so the timer starts when one is spent.

**A clock that goes backwards gives nothing and takes nothing.**

**On a player's own device, a clock moved forward gives free packs.** An offline game cannot prevent
this. The docs must say so first, and say that a server must pass its own time and never the device's.

**Amounts are whole numbers and never negative.** A balance that would overflow is refused.

**Changing the price list never rewrites what a player holds.** Raising a limit lets them gather more.
Lowering it does not confiscate: they keep what they have and gain nothing until they are below it.

**A refused pack costs nothing.** If a numbered card is sold out, the rollback returns the coins or the
free pack with everything else.

---

## What it stores

| Table | One row per | Holds |
|---|---|---|
| `FortuitousBalances` | player and currency | the amount |
| `FortuitousFreePacks` | player and free-pack id | how many were held, and when that was true |
| `FortuitousOpenings` | opening id | the player. Exists already, for numbered cards |

- **They appear only if the game calls `AddFortuitousEconomy()`.**
- **They share the player's version number**, so two saves at once cannot spend the same coins. Adding
  gems during a pack opening is therefore a conflict to retry, like any other.
- **`FortuitousOpenings` gets used from two places**, `SaveAsync` and `MintAsync`. An opening that goes
  through both must be recorded once, not refused by the second. This is the part most likely to go
  wrong, so it is built first.

## Where it lives

The same split as numbered copies: the rules in `Fortuitous.Economy`, `netstandard2.1` with no
database, and saving in `Fortuitous.Storage`. Core does not change.

**Not included**
- **Paying with real money.** The game takes the payment, then adds the gems. A payment provider can
  report one payment twice, so the game must record each payment in the same transaction.
- **Spending currency to shorten a timer.** It can be added later without changing the above.
- **A history of transactions.** Only balances are kept. A game that needs one writes its own row in the
  same transaction.
- **Prices in the JSON content document.** They change more often than cards do. Can be added later.

---

## Work, in order

1. **One opening id, two users:** `SaveAsync(player, openingId)` together with `MintAsync`, on all three
   databases.
2. **`Purse` and the price list**, with the timer and daily rules.
3. **Storage:** tables, loading, saving, `player.Pay`.
4. **Example `15-paying-for-packs`.** Examples 13 and 14 then use this in place of their `Wallet`.
5. **Package, API listing, coverage gate, CI and docs.** A new package id has to be allowed by the NuGet
   publishing policy.

## How we will know it worked

- 50 requests at once from a player who can afford 3 packs open exactly 3, on PostgreSQL and MySQL.
- A request sent twice charges once, with and without numbered cards.
- A pack refused as sold out leaves the balance and the free packs exactly as they were.
- Looking at the timer every minute for a week gives exactly the same free packs as never looking until
  they are needed.
- Every golden file and core's API listing stay exactly as they are.
