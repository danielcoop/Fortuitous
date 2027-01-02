# Numbering copies

A card with a print run can give each copy its own number, such as **#47 of 500**. No number is issued
twice, and a card limited to 500 stops at 500. There are two ways to do it, with the same rules:

| | Use | Runs on |
|---|---|---|
| **Players share a database** | `CopyStore`, in `Fortuitous.Storage` | .NET 10 |
| **One player, one save file** | `CopyLedger`, in `Fortuitous.Minting` | `netstandard2.1`, the target Unity uses |

**Only the first can promise 500 in the world.** A ledger in each player's save file counts to 500 in
each save.

Nothing here involves a blockchain. A number is a row in your database.

## Which cards get numbers

| The card has | A player gets |
|---|---|
| no print run | an ordinary card, never numbered |
| `PrintRun.Unlimited` | Ignis #47 |
| `PrintRun.Limited(500)` | Ignis #47 of 500 |

## Number order

By default the first copy is #1, the next #2, and so on. **Shuffled**, the first might be #212 and the
next #38. Either way each number comes up exactly once, and all 500 are used.

```csharp
new CopyStore(db, catalogue, NumberOrder.Shuffled);       // in a database
ledger.Mint(openingId, playerId, result, shuffle: rng);   // in a save file
```

- **Shuffled, #1 is not reserved for whoever arrives first.** Anyone could still draw it first, by luck.
- **In order, a number shows how many have gone.** Shuffled, it does not.
- **In a database, a card keeps the order it started with.** Changing the setting affects only cards that
  nobody has pulled yet. The secret behind each card's order is in `FortuitousPrintRuns.ShuffleKey`:
  anyone who can read it can work out who gets #1, and changing it would repeat numbers.
- **`PrintRun.Unlimited` cards are always in order**, because there is no last number to shuffle up to.

## In a database

`CopyStore` numbers copies in your own EF Core `DbContext`, however many players open packs at once.
Every build is tested on **SQLite, PostgreSQL and MySQL**.

```
dotnet add package Fortuitous.Storage
```

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.AddFortuitousStorage();
    modelBuilder.AddFortuitousMinting();
}
```

**On MySQL, name an exact collation** in both calls, for the reason in [Saving players](STORAGE.md):
`"utf8mb4_0900_bin"`. Then create a migration. It adds `FortuitousPrintRuns`, `FortuitousOpenings` and
`FortuitousCopies`.

### Opening a pack

```csharp
var store = new PlayerStore(db, catalogue);
var numbers = new CopyStore(db, catalogue);

await using var transaction = await db.Database.BeginTransactionAsync();

var player = (await store.LoadAsync(userId)).Pay(prices, pack, now, Coins);   // see ECONOMY.md
var result = PackOpener.Open(pack, player.CreateContext(), rng);

await store.SaveAsync(player.Apply(result), openingId);
var copies = await numbers.MintAsync(openingId, userId, result);

await transaction.CommitAsync();    // the charge, the cards and the numbers, or none of them
```

- **`openingId` is your own id for this opening**, such as an order number. Choose it before opening,
  and send the same one when a request is retried.
- **Give `SaveAsync` and `MintAsync` the same id,** and save first. If you do not need prices, leave out
  `Pay` and the id in `SaveAsync`.
- **`MintAsync` needs a transaction**, and refuses to run without one.
- **After any exception, roll back.** Committing would keep the cards without their numbers.
- **Show the player nothing until the commit.**
- **Call it last.** Until the commit, anyone else who pulled the same numbered card waits.

If you turned on EF Core's automatic retries (`EnableRetryOnFailure`), it requires all of this to run
inside `db.Database.CreateExecutionStrategy().ExecuteAsync(...)`.

### What can go wrong

| Exception | It means | After rolling back |
|---|---|---|
| `PrintRunSoldOutException` | the pack held a limited card with none left | open again with a new seed |
| `OpeningAlreadySavedException` or `OpeningAlreadyMintedException` | this opening id was used before | show what `FindOpeningAsync` returns |
| `PlayerConflictException` | another save got in the way, here or in `SaveAsync` | load, open and save again |

**A pack does not know what is sold out**, so it can still draw it. Two things follow:

- **Put a card that cannot run out in the same pool, and limit how often you try again.** A pool
  holding only sold-out cards is refused every time. A pity rule that guarantees such a pool would
  leave the player unable to open anything.
- **If you publish your seeds, record the refused ones too.** Otherwise it can look as though you
  discarded results you did not like.

## In a save file

```
dotnet add package Fortuitous.Minting
```

```csharp
var ledger = CopyLedger.From(savedCopies);              // or CopyLedger.Empty

ledger = ledger.Mint(openingId, playerId, result);      // a new ledger; the old one is unchanged
var copies = ledger.FindOpening(openingId);             // Ignis #47 of 500

Save(ledger.Copies);                                    // however your game saves anything
```

- **Save every copy.** One left out looks as if it was never issued, and its number may come up again.
- **It throws `PrintRunSoldOutException` or `OpeningAlreadyMintedException`.** Keep the ledger you had, and nothing has happened.
- **An opening with no numbered card is not remembered,** so sending that one twice is not noticed.
- **It has been run in Unity,** in the editor and in a Windows IL2CPP build ([Unity and Godot](PLATFORMS.md)).

## Things to know

- **A print run cannot change once its first copy exists.** 500 becoming 5,000 breaks a promise to
  whoever holds #47, so numbering refuses. There is no call for doing it on purpose.
- **Removing the print run stops new numbers.** Copies already issued keep theirs.
- **Renamed cards carry on** from the last number, through `previousIds`.

In a database:

- **A number is never reused**, even if the player who had it is deleted. Deleting a player from
  `FortuitousPlayers` leaves their numbered copies in place.
- **The counts stay.** The engine reads those, and numbers are kept beside
  them. Cards saved before you added these tables have a count and no number.
- **`FortuitousOpenings` grows by one row per pack**, numbered cards or not. That row is what notices
  a request sent twice.
- **A copy can move to another player** and keeps its number ([Trading](TRADING.md)).
