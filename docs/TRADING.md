# Trading cards

Two players swap cards, and both sides move together or not at all. `Fortuitous.Trading` describes a trade
and checks it. `TradeStore`, in `Fortuitous.Storage`, carries it out in your database.

```
dotnet add package Fortuitous.Storage      # a server: brings Fortuitous.Trading with it
dotnet add package Fortuitous.Trading      # a game that only shows offers
```

## Setting it up

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.AddFortuitousStorage();
    modelBuilder.AddFortuitousMinting();     // only if your game numbers cards
    modelBuilder.AddFortuitousTrading();
}
```

**On MySQL, name an exact collation** in every call, for the reason in [Saving players](STORAGE.md). Then create
a migration. Trading adds one table, `FortuitousTrades`.

## Making a trade

```csharp
var trade = Trade.Between("ada", "ben")
    .Gives("ada", AshNewt, 2)
    .GivesCopy("ben", Ignis, 47)        // exactly #47 of 500
    .Build();

var done = await new TradeStore(db, catalogue).CompleteAsync(tradeId, trade);
```

- **`tradeId` is your own id for this trade.** Choose it when the offer is made, and send the same one when a
  request is retried. It happens once.
- **A numbered copy must be named.** It keeps its number and the opening it came from.
- **One side can be empty**, which makes it a gift.
- **`CompleteAsync` reads both players itself and calls `SaveChangesAsync`,** so it also saves whatever else is
  waiting in the context, in one transaction.
- **It returns both players as they are now**, in `done.FirstPlayer` and `done.SecondPlayer`, so you need not
  load them again. In a transaction of your own, that is only true once you commit.
- **Pity counters, currency and free packs do not move.**

## What can go wrong

Nothing has moved after any of these.

| Exception | It means | What to do |
|---|---|---|
| `TradeRefusedException` | somebody no longer has the card; `Problems` says who and which | drop the offer and say so |
| `TradeAlreadyCompletedException` | this trade id was used before | tell the players it is done |
| `PlayerConflictException` | one of them opened a pack or traded at the same moment | call it again with the same id |

Inside a transaction of your own, roll back first, and start a new one before trying again.

## Offers are yours

A `Trade` is what two players agreed on. Keeping an offer until it is answered, and checking that **both
players really said yes**, is up to your game. The library cannot know who is asking.

**An offer does not lock its cards.** Ada can offer one card to three people, and the first to accept gets it.
The others are refused.

To show an offer, ask whether a player can still give their side:

```csharp
var problems = trade.FindProblems("ben", ben.Collection, copies);    // copies: from CopyStore or CopyLedger
```

Each problem has a `Kind` for your own wording:

| Kind | Meaning |
|---|---|
| `NotEnoughCopies` | they have fewer than the trade gives away |
| `NumberNeeded` | the ones they have are numbered, and the trade does not say which |
| `CopyNotHeld` | the trade names a copy they do not have |

That is for the screen. `CompleteAsync` always checks again.

## Things to know

- **Duplicate protection sees the change.** A player who trades their last copy away can pull that card again
  as new.
- **Renamed cards are handled**, whichever of the card's ids the trade uses.
- **`FindOpeningAsync` names who has a copy now**, and not who pulled it.
- **`FortuitousTrades` grows by one row per trade.** It keeps the id and the two players, and not the cards. If
  you want a history, save your own row in the same context.
- **There is no marketplace, and no currency in a trade.**
- **Nothing here carries out a trade without a database.** Two save files on two devices cannot agree on who has
  a card.
