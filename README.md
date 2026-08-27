# Fortuitous

An open-source .NET library for building collectible card experiences: authoring cards and sets, defining packs, and opening them deterministically.

## Status

Early. The walking skeleton works end-to-end — you can define a set, define a pack, open it, and inspect where every card came from — but the API is not stable and there is no release yet.

## Getting started

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download) to build. The library targets `netstandard2.1` so it can be consumed from Unity and Godot.

```csharp
var catalogue = new CatalogueBuilder()
    .WithRarityLadder("common", "uncommon", "rare", "mythic")
    .AddSet("base", "Base Set", set => set
        .AddCard("bulbasaur", "Bulbasaur", "common")
        .AddCard("charmander", "Charmander", "common")
        .AddCard("pikachu", "Pikachu", "uncommon")
        .AddCard("charizard", "Charizard", "rare")
        .AddCard("mewtwo", "Mewtwo", "mythic"))
    .Build();

var packs = new PackDefinitionBuilder(catalogue, "Booster");
var pack = packs
    .AddSlots(3, "common", packs.PoolByRarity("common"))
    .AddSlot("uncommon", packs.PoolByRarity("uncommon"))
    .AddSlot("rare", packs.PoolByRarity("rare"), new SlotUpgrade(1, 8, packs.PoolByRarity("mythic")))
    .Build();

var result = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed: 12345));

foreach (var card in result.Cards)
{
    Console.WriteLine(card); // charizard from 'rare' (pool 'rare')
}
```

## Try it

An interactive console example lives in [`examples/`](examples/):

```
dotnet run --project examples/Fortuitous.Example.Console
```

Then `open emberfall`, or `open emberfall 12345` twice to watch the same seed reproduce the same pack exactly. `collection` shows what you own.

## Design

Three decisions shape everything else:

**Opening is a pure function.** `Open(pack, context, rng)` has no hidden state — pity counters and player collections arrive as explicit inputs. Openings are replayable, parallelisable, and verifiable server-side.

**Determinism is a contract, not a convenience.** The same seed, content, and algorithm version produce the same result across processes, platforms, and machines. Fortuitous ships its own specified PRNG rather than using `System.Random`, whose seeded sequence Microsoft explicitly declines to guarantee across .NET versions.

**Rarity is a label; probability lives in packs.** A card isn't rare because it carries a low weight — it's rare because the pack has one rare slot and ten common ones. Rebalancing pack maths never touches card data, and the same card can be common in one product and rare in another.

Results carry **per-slot provenance**: which slot produced each card, which pool it was drawn from, and whether an upgrade fired. That serves reveal sequencing, analytics, and audit — without the library taking any position on presentation.

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for the full design, including what is deliberately excluded and why.

## Testing

`Fortuitous.Testing` lets tests state the outcome they want instead of hunting for a seed that produces it:

```csharp
// The 1-in-8 upgrade always fires, whatever the pack looks like.
var result = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysLowest);
OpeningResultAssert.Upgraded(result, slotIndex: 4);
```

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) — particularly the determinism discipline, which is easy to violate by accident and invisible in local testing.

## License

[MIT](LICENSE)
