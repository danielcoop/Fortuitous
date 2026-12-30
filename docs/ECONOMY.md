# Prices and free packs

`Fortuitous.Economy` works out what opening a pack costs: a free one if the player has one, and a price
in your game's own currencies if not. It needs no database and never reads the clock.
`Fortuitous.Storage` saves it with the player.

**It handles no real money.** Your game takes the payment, then adds what was bought.

```
dotnet add package Fortuitous.Economy --prerelease
```

It targets `netstandard2.1`, which Unity uses. It has been compiled for that, not run in Unity.

## Saying what packs cost

```csharp
var prices = new PriceListBuilder()
    .FreePacks(Free.Shared, FreePackRule.Every(TimeSpan.FromHours(12), holdUpTo: 2))
    .Pack(booster, pack => pack.Free(Free.Shared).Price(Coins, 100).Price(Gems, 5))
    .Pack(premium, pack => pack.Free(Free.Shared).Price(Gems, 20))
    .Build();
```

| Rule | What the player gets |
|---|---|
| `FreePackRule.Every(12 hours, holdUpTo: 2)` | One more every 12 hours, until they hold two |
| `FreePackRule.Daily(2, resetsAtUtc)` | Two each day. Unused ones do not add up |

- **Packs that use the same `FreePackId` share it.** Above, a player gets two free openings in all. For
  two of each, give each pack its own id.
- **A new player has a full supply.** For fewer, save
  `purse.WithFreePacks(new FreePackSupply(id, 0, now))` when you create them. The same call gives a gift.
- **The timer never restarts.** Using a pack 11 hours into a wait leaves one hour to go.
- **Never rename the text of a `CurrencyId` or `FreePackId`.** Balances are saved under it.

## Paying

```csharp
if (await store.WasSavedAsync(openingId))
{
    return AlreadyDone();                                       // the request was sent twice
}

var player = await store.LoadAsync(userId);
player = player.Pay(prices, booster, DateTimeOffset.UtcNow, Coins);
var result = PackOpener.Open(booster, player.CreateContext(), rng);
await store.SaveAsync(player.Apply(result), openingId);         // the charge and the cards, or neither
```

- **A free pack is always used first**, whatever currency you name.
- **Leave the currency out for a "free pack" button.** With no free pack it throws, and never charges.
- **`openingId` is your own id for this opening**, such as an order number. The same id is never charged
  twice. It adds one small row per opening.
- **For your button and countdown,** `prices.Quote(player.Purse, booster, now)` returns the free packs
  left, when the next one arrives, and the prices.

| Exception | It means |
|---|---|
| `NoFreePackException` | none left, and no currency was named. It says when the next one arrives |
| `InsufficientFundsException` | not enough of that currency |
| `OpeningAlreadySavedException` | this opening id was used before. Nothing was saved |
| `PlayerConflictException` | another save got in the way. Load, pay, open and save again |

## Use your server's clock

**Never use a time that the player's device sent.** Moving a phone's clock forward would give free packs.

In a game with no server, nothing can prevent that. A clock moved *back* gains nothing.

## Setting up the database

```csharp
modelBuilder.AddFortuitousStorage();
modelBuilder.AddFortuitousEconomy();
```

Pass the same collation to both on MySQL ([STORAGE.md](STORAGE.md)), then create a migration. It adds
`FortuitousBalances`, `FortuitousFreePacks` and `FortuitousOpenings`.

**With numbered cards,** save first and then number, with the same `openingId`, in one transaction
([MINTING.md](MINTING.md)). If a card is sold out, rolling back returns the money and the free pack too.

## In a save file

```csharp
purse = purse.Pay(prices, booster, now, Coins);
Save(purse.Balances, purse.FreePacks);                  // however your game saves anything
purse = Purse.From(savedBalances, savedFreePacks);
```

## Things to know

- **Adding bought currency:** `player.WithPurse(player.Purse.Add(Gems, 500))`, then save. Payment
  providers can report one payment twice, so record each payment in your own table in the same save.
- **Changing the price list takes nothing away.** If you lower a limit, players keep what they have and
  gain no more until they are below it.
- **Only balances are kept, not a history.** If you need one, add your own row to the same context.
- **Paying to shorten the timer is not built in.**
