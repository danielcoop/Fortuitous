# Saving players

`Fortuitous.Storage` saves what a player owns, card counts and pity counters, in your own EF Core
`DbContext`. It needs .NET 10 and any relational EF Core provider. It is for servers and desktop apps:
**Unity and Godot cannot run it**, and a game client implements `ICardCollection` over its own save
file instead.

```
dotnet add package Fortuitous.Storage --prerelease
```

## Setting it up

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.AddFortuitousStorage();
}
```

Then create a migration as usual. It adds `FortuitousPlayers`, `FortuitousCards` and
`FortuitousPityCounters`.

## Opening a pack

```csharp
var store = new PlayerStore(db, catalogue);

var player = await store.LoadAsync(userId);
var result = PackOpener.Open(pack, player.CreateContext(DuplicateProtection.ExcludeOwned), rng);

wallet.Coins -= price;                          // your own change, in the same context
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
**Load again, open again, save again.** The refused opening was never stored, so it never happened;
do not show its cards to the player before the save succeeds.

If you run `SaveAsync` inside a transaction of your own, the player it returns is only true once you
commit.

## Things to know

- **Your database must tell `Ember` from `ember`.** Fortuitous compares ids exactly. SQLite and
  PostgreSQL do by default; SQL Server and MySQL usually do not, so either give those columns a
  case-sensitive collation or never use ids that differ only by case.
- **Player ids, card ids and pity counter keys can be up to 128 characters,** so that they fit a
  database key. Longer ones are refused by name.
- **Renamed cards are handled.** Copies saved under an id listed in `previousIds` are counted with the
  current card. Their row stays as it was.
- **Cards removed from content are kept,** under the id they were saved with.
- **Deleting a player's row in `FortuitousPlayers` deletes their cards and counters too.**
- **It stores a count per printing.** When numbered copies arrive (ROADMAP M12), the plan is to add a
  table for them and leave these counts alone, but that is not built, and a migration may be needed.
