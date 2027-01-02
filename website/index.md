# Fortuitous

Fortuitous is an open-source .NET library for collectible card games. Use it to define cards and sets,
build booster packs, and open them with repeatable results.

```
dotnet add package Fortuitous
```

- [Getting started](../docs/GETTING-STARTED.md) shows how to model a product, connect a player and test
  your content.
- The [API reference](api/toc.yml) covers every public type.
- The [examples](https://github.com/danielcoop/Fortuitous/tree/main/examples) are programs you can run,
  from a first pack to a Unity game.

## Optional packages

| Package | What it adds |
|---|---|
| `Fortuitous.Json` | Loads and writes content as JSON, and reads price lists |
| `Fortuitous.Generators` | Generates [typed constants](../docs/CONSTANTS.md) from a JSON content file |
| `Fortuitous.Economy` | [Pack prices, bundles and free packs](../docs/ECONOMY.md) in your game's own currencies |
| `Fortuitous.Minting` | [Numbered copies](../docs/MINTING.md) of limited cards, such as #47 of 500 |
| `Fortuitous.Storage` | [Saves players](../docs/STORAGE.md), their currency and numbered copies with EF Core |
| `Fortuitous.Trading` | [Trades](../docs/TRADING.md) between two players, numbered copies included |
| `Fortuitous.Scenarios` | Scripted randomness and assertions for your tests |
