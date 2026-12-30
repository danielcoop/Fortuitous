# Numbering copies

`Fortuitous.Minting` gives each copy of a card its own number, such as **#47 of 500**, in your own EF
Core `DbContext`. No number is issued twice, and a card limited to 500 stops at 500, however many
players open packs at once. Every build is tested on **SQLite, PostgreSQL and MySQL**. It needs
.NET 10, so it is for servers: **Unity and Godot cannot run it**.

```
dotnet add package Fortuitous.Minting --prerelease
```

Nothing here involves a blockchain. A number is a row in your database.

## Which cards get numbers

| The card has | A player gets |
|---|---|
| no print run | an ordinary card, never numbered |
| `PrintRun.Unlimited` | Ignis #47 |
| `PrintRun.Limited(500)` | Ignis #47 of 500 |

Numbers go up in the order packs are committed, starting at #1.

## Setting it up

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.AddFortuitousStorage();
    modelBuilder.AddFortuitousMinting();
}
```

**On MySQL, name an exact collation** in both calls, for the reason in [STORAGE.md](STORAGE.md):
`"utf8mb4_0900_bin"`. Then create a migration. It adds `FortuitousPrintRuns`, `FortuitousOpenings` and
`FortuitousCopies`.

## Opening a pack

```csharp
await using var transaction = await db.Database.BeginTransactionAsync();

var player = await store.LoadAsync(userId);
var result = PackOpener.Open(pack, player.CreateContext(), rng);

wallet.Coins -= price;
await store.SaveAsync(player.Apply(result));
var copies = await minter.MintAsync(openingId, userId, result);

await transaction.CommitAsync();    // the charge, the cards and the numbers, or none of them
```

- **`openingId` is your own id for this opening**, such as an order number. Choose it before opening,
  and send the same one when a request is retried.
- **`MintAsync` needs a transaction**, and refuses to run without one.
- **After any exception, roll back.** Committing would keep the cards without their numbers.
- **Show the player nothing until the commit.**
- **Call it last.** Until the commit, anyone else who pulled the same numbered card waits.

If you turned on EF Core's automatic retries (`EnableRetryOnFailure`), it requires all of this to run
inside `db.Database.CreateExecutionStrategy().ExecuteAsync(...)`.

## What can go wrong

| Exception | It means | After rolling back |
|---|---|---|
| `PrintRunSoldOutException` | the pack held a limited card with none left | open again with a new seed |
| `OpeningAlreadyMintedException` | this opening id was used before | show what `FindOpeningAsync` returns |
| `MintingConflictException` | the database cancelled this to let another through | try again |

`SaveAsync` can still throw `PlayerConflictException`, and the answer is the same as for the last one.

**A pack does not know what is sold out**, so it can still draw it. Two things follow:

- **Put a card that cannot run out in the same pool, and limit how often you try again.** A pool
  holding only sold-out cards is refused every time. A pity rule that guarantees such a pool would
  leave the player unable to open anything.
- **If you publish your seeds, record the refused ones too.** Otherwise it can look as though you
  discarded results you did not like.

## Things to know

- **A print run cannot change once its first copy exists.** 500 becoming 5,000 breaks a promise to
  whoever holds #47, so `MintAsync` refuses. There is no call for doing it on purpose.
- **Removing the print run stops new numbers.** Copies already issued keep theirs.
- **Renamed cards carry on** from the last number, through `previousIds`.
- **A number is never reused**, even if the player who had it is deleted. Deleting a player from
  `FortuitousPlayers` leaves their numbered copies in place.
- **The counts in `Fortuitous.Storage` stay.** The engine reads those, and numbers are kept beside
  them. Cards saved before you added this package have a count and no number.
- **`FortuitousOpenings` grows by one row per pack**, numbered cards or not. That row is what notices
  a request sent twice.
- **Moving a copy to another player is not supported** (ROADMAP M18).
