# M17 — `Fortuitous.Minting`: implementation plan

**Status: done, 2026-12-30.** The owner took recommendation A on all three choices. The text below is the
plan as it was agreed.

> **What the work settled.**
>
> - **`MintAsync` checks and takes a number in one `UPDATE`**, as planned, and it held: 50 openings at
>   once against a run of 20 issued exactly #1 to #20 on PostgreSQL and MySQL.
> - **It found a bug in `Fortuitous.Storage`.** Two first saves of one new player, loaded inside a
>   transaction on MySQL, failed with a database error instead of `PlayerConflictException`. Fixed.
> - **Removing a card's print run is allowed**, unlike changing its size. It stops new numbers and
>   leaves the old ones.
> - **The EF Core half then moved to `Fortuitous.Storage`**, after `rc.3`, on the owner's question. The
>   database-free version dropped under *Where it lives* was built after all, as `CopyLedger`.
>   Reasoning in ARCHITECTURE §8. Below, `Minter` is now `CopyStore`.
> - **Choice 2 was reopened by the owner the same day:** B is now an option beside A, which stays the
>   default. It proved no harder with two players at once, because the counter is unchanged and only
>   what it is turned into differs (ARCHITECTURE §8).

M12 lets a card say *"there are 500 of me"*. M17 hands out the numbers: this player got `#47 of 500`,
and nobody gets a 501st. "Token" means a row in the consumer's own database. Nothing here involves a
blockchain.

---

## Choices for the owner

### 1. What happens to a pack that contains a sold-out card?

The engine does not know what is sold out, so a pack can still draw it.

| | Result |
|---|---|
| **A. Refuse the whole pack (recommended)** | Nothing is saved, and the game opens another with a new seed. No change to core |
| B. Give the card without a number | Simple, but a 501st copy now exists, so "500" was not true |
| C. Leave sold-out cards out of the draw | The best experience, but it changes core, and two players can still race for the last copy, so A is needed anyway |

A comes first and C can be added later. A has two costs:

- **A pool holding nothing but sold-out cards would be refused every time**, for instance when a pity
  rule guarantees it. Games must put an ordinary card in such a pool and limit how often they retry.
- **A game that publishes its seeds must record the refused one too**, or a player could suspect it
  of picking results.

### 2. In what order are numbers given out?

| | Result |
|---|---|
| **A. In order: #1, #2, #3 (recommended)** | Simple, and one counter is the whole state. The first players get the low numbers, and a number shows how many have gone |
| B. At random from what is left | Fairer if low numbers are prized. Needs its own recorded randomness, and is harder to get right with two players at once |

### 3. Do `PrintRun.Unlimited` cards get numbers?

| | Result |
|---|---|
| **A. Yes: `#47`, with no "of" (recommended)** | Every tracked copy has an identity, by one mechanism |
| B. No, limited cards only | Smaller, but then `Unlimited` still does nothing a game can see |

M12-PLAN calls unlimited copies "unnumbered". A would change that.

---

## How it would look

A sketch. The names are not final.

```csharp
modelBuilder.AddFortuitousStorage();
modelBuilder.AddFortuitousMinting();

await using var transaction = await db.Database.BeginTransactionAsync();

await store.SaveAsync(player.Apply(result));
var copies = await minter.MintAsync(openingId, userId, result);   // Ignis #47 of 500

await transaction.CommitAsync();    // the charge, the cards and the numbers, or none of them
```

- **`openingId` is the game's own id for this opening**, chosen before the pack is opened and sent
  again if the request is retried.
- **`MintAsync` refuses to run outside a transaction.** Otherwise a failure between the two calls
  would leave a card without its number.
- **Do not show the cards before the commit.**

---

## The four problems

**Two players, one last copy.** Each card has one counter row. Taking a number is a single `UPDATE`
that adds one *only while the counter is below the run size*. The database makes the second player
wait for the first, and then either gives the next number or refuses. If the first is rolled back,
its number is free again, so there are no gaps.

**Sold out.** `MintAsync` throws an exception naming the card. The game rolls back and opens again.

**The same opening sent twice.** Each opening id is stored once, even when the pack held no numbered
card. A repeat throws, and the rollback also undoes the repeated cards and charge. The game can then
look up the numbers the first request got.

> **This corrects M12-PLAN**, which suggested the replay record as the key. It cannot be: it holds no
> seed, so two different openings can have identical records.

**Deadlocks.** Counters are taken in card id order. Any deadlock that remains is reported as a
conflict to retry, as `PlayerConflictException` is today.

---

## What it stores

| Table | One row per | Holds |
|---|---|---|
| `FortuitousPrintRuns` | numbered card | the run size, and how many are issued |
| `FortuitousCopies` | copy | card, number, player, opening |
| `FortuitousOpenings` | opening id | the player. Grows by one row per pack |

- **Counts stay in `FortuitousCards`.** The engine reads those. The copies are the detail beside them.
- **A renamed card keeps its counter.** It is found through `previousIds`. Starting again at #1 would
  issue every number twice.
- **A changed run size is refused**, up or down, because 500 quietly becoming 5,000 breaks a promise
  to players. The first version has no call for changing it on purpose.
- **A number is never issued again**, even if the player who held it is deleted.

---

## Where it lives

A package of its own, `net10.0` on EF Core, tested on SQLite, PostgreSQL and MySQL. It is separate from
`Fortuitous.Storage` so that a game with no numbered cards gets no extra tables. Core does not change.

**Dropped from the M12 plan:** a `netstandard2.1` contract with an in-memory version for
single-player games. A promise of 500 copies means something only when players share one database, and
nobody has asked for the other. It can be added later.

**Not included:** trading (M18), blockchains, and numbering copies saved before this package was added.

---

## Work, in order

1. **Tables and the counter**, with the two-players test on all three databases. This is the part most
   likely to be wrong, so nothing is built on it until it passes.
2. **`MintAsync`**: sold out, repeated openings, renamed cards, changed run sizes.
3. **Looking up copies**, by player and by opening.
4. **Example `14-numbered-copies`**: open, get numbers, sell out, retry.
5. **Package, API listing, coverage gate, CI and docs.** A new package id also has to be allowed by the
   NuGet publishing policy.

## How we will know it worked

- 50 openings at once against a run of 20 issue exactly #1 to #20, on PostgreSQL and MySQL.
- A rolled-back opening leaves no gap.
- An opening sent twice changes nothing the second time: not the cards, the charge or the numbers.
- Every golden file and core's API listing stay exactly as they are.
