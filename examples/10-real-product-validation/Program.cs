using Fortuitous.Cards;
using Fortuitous.Examples.RealProduct;
using Fortuitous.Json;
using Fortuitous.Randomness;

// Modelling a real product end to end (ROADMAP M5): real card data from Scryfall, a pack
// structure published by Wizards of the Coast, and simulated pull rates compared against the
// odds they published.
//
// The point of this milestone is not to pass. It is to find out where the model resists, and
// this one does resist in two places — both reported below and recorded in docs/M5-FINDINGS.md.

var packs = args.Length > 0 && int.TryParse(args[0], out var requested) ? requested : 200_000;
var seed = args.Length > 1 && ulong.TryParse(args[1], out var requestedSeed) ? requestedSeed : 20260829UL;

var path = Path.Combine(AppContext.BaseDirectory, "bloomburrow.json");
var content = JsonContent.Read(File.ReadAllText(path));

Console.WriteLine();
Console.WriteLine($"Loaded {content.Catalogue.Cards.Count} printings from {Path.GetFileName(path)}");

// Foils are separate printings, generated at load from the 'variants' each card declares.
var foils = content.Catalogue.Cards.Count(c => c.Variant is not null);
Console.WriteLine($"  {content.Catalogue.Cards.Count - foils} declared, {foils} generated as foil variants");

foreach (var diagnostic in content.Diagnostics)
{
    Console.WriteLine($"  content warning — {diagnostic}");
}

if (!content.TryGetPack("Bloomburrow Play Booster", out var booster))
{
    Console.Error.WriteLine("The content document does not define the Play Booster.");
    return 1;
}

Console.WriteLine($"  pack '{booster.Name}': {booster.Slots.Count} slots");
Console.WriteLine($"  seed {seed}, algorithm {new Xoshiro256StarStar(0).AlgorithmId}");

var run = new Simulation();
run.Run(booster, seed, packs);

return Report.Print(run) ? 0 : 1;
