# Saving players

`Fortuitous.Storage` saves what a player owns, card counts and pity counters, in your own EF Core
`DbContext`. It needs .NET 10 and a relational EF Core provider: every build is tested on **SQLite,
PostgreSQL and MySQL**. It is for servers and desktop apps:
**Unity and Godot cannot run it**, and a game client implements `ICardCollection` over its own save
file instead.

```
dotnet add package Fortuitous.Storage
```

## Setting it up

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.AddFortuitousStorage();
}
```

**On MySQL, name an exact collation**, because its default treats `Ada` and `ada` as one id:

```csharp
modelBuilder.AddFortuitousStorage("utf8mb4_0900_bin");
```

SQLite and PostgreSQL need nothing.

| Database | EF Core 10 provider it is tested with |
|---|---|
| SQLite | `Microsoft.EntityFrameworkCore.Sqlite` |
| PostgreSQL | `Npgsql.EntityFrameworkCore.PostgreSQL` |
| MySQL 8 | `Microting.EntityFrameworkCore.MySql`, a fork of Pomelo, which has no release for EF Core 10 |

Others should work and are not tested. SQL Server needs a collation too, such as
`Latin1_General_BIN2`.

Then create a migration as usual. It adds `FortuitousPlayers`, `FortuitousCards` and
`FortuitousPityCounters`.

## Opening a pack

```csharp
var store = new PlayerStore(db, catalogue);

var player = await store.LoadAsync(userId);
var result = PackOpener.Open(pack, player.CreateContext(DuplicateProtection.ExcludeOwned), rng);

profile.PacksOpened++;                          // your own table, in the same context
await store.SaveAsync(player.Apply(result));    // both, or neither
```

- **`LoadAsync` returns a snapshot.** It cannot change while a pack is being opened, which the engine
  requires and a live query cannot promise.
- **`Apply` changes nothing in the database.** For ten packs, open and apply ten times, then save once.
- **`SaveAsync` calls `SaveChangesAsync`,** so it also saves whatever else is waiting in the context.
- **Seeds and replay records are yours to keep.** This package stores neither.

## Two saves at once

Two requests can load the same player, one miss short of a guarantee, and both grant it. So each
player has a version, and the second save throws `PlayerConflictException` with nothing written.
**Load, open and save again.** The refused opening was not stored, so do not show its cards to the player
until the save succeeds.

The database can also cancel a save itself, when two block each other. That arrives as the same
exception, with the same answer. If the save was inside a transaction of your own, roll that back and
start a new one before trying again.

If you run `SaveAsync` inside a transaction of your own, the player it returns is only true once you
commit.

## Things to know

- **A database that ignores case cannot mix up two players.** If it answers with a different player than
  the one asked for, `LoadAsync` throws rather than handing over their cards.
- **Player ids, card ids and pity counter keys can be up to 128 characters,** so that they fit a
  database key. Longer ones are refused by name.
- **Renamed cards are handled.** Copies saved under an id listed in `previousIds` are counted with the
  current card. Their row stays as it was.
- **Cards removed from content are kept,** under the id they were saved with.
- **Deleting a player's row in `FortuitousPlayers` deletes their cards and counters too.**
- **Prices and free packs** are saved with the player if you call `AddFortuitousEconomy`
  ([Prices and free packs](ECONOMY.md)). It also lets `SaveAsync` take an id for the opening, so that a request sent
  twice is saved once.
- **`PlayerStore` keeps a count per printing, for limited cards too.** Which copy is #47, and stopping
  at 500, is `CopyStore`, in this package ([Numbering copies](MINTING.md)). It has tables of its own, which you
  get only by calling `AddFortuitousMinting`.
- **Trades between players** are `TradeStore`, also in this package ([Trading](TRADING.md)).
