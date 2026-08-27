using Fortuitous;
using Fortuitous.Example.ConsoleApp;

var catalogue = SampleContent.BuildCatalogue();
var packs = SampleContent.BuildPacks(catalogue);
var collection = PlayerCollection.Instance;

// Load-time validation already ran when the catalogue was built: duplicate ids and alias
// collisions would have thrown. Suspicions surface here rather than throwing.
foreach (var diagnostic in catalogue.Diagnostics)
{
    Display.Error($"content warning — {diagnostic}");
}

Console.WriteLine();
Console.WriteLine("Fortuitous — example");
Console.WriteLine("Type 'help' for commands, 'exit' to quit.");
Display.Sets(catalogue, packs);

while (true)
{
    Console.Write("> ");
    var line = Console.ReadLine();

    if (line is null)
    {
        // Redirected or closed stdin.
        break;
    }

    var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    if (parts.Length == 0)
    {
        continue;
    }

    var command = parts[0].ToLowerInvariant();

    if (command is "exit" or "quit")
    {
        break;
    }

    switch (command)
    {
        case "help":
            Display.Help();
            break;

        case "sets":
            Display.Sets(catalogue, packs);
            break;

        case "collection":
            Display.Collection(catalogue, collection);
            break;

        case "open":
            Open(parts);
            break;

        default:
            Display.Error($"Unknown command '{parts[0]}'. Type 'help'.");
            break;
    }
}

void Open(string[] parts)
{
    if (parts.Length < 2)
    {
        Display.Error("Usage: open <setid> [seed]");
        return;
    }

    var setId = parts[1].ToLowerInvariant();

    if (!packs.TryGetValue(setId, out var pack))
    {
        Display.Error($"No pack defined for set '{parts[1]}'. Type 'sets'.");
        return;
    }

    ulong seed;

    if (parts.Length >= 3)
    {
        if (!ulong.TryParse(parts[2], out seed))
        {
            Display.Error($"'{parts[2]}' is not a valid seed. Seeds are whole numbers.");
            return;
        }
    }
    else
    {
        seed = unchecked((ulong)Random.Shared.NextInt64());
    }

    // The seed is the only source of variation: same seed and same content give the same pack,
    // which is why it is printed alongside the result.
    var result = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed));

    collection.AddOpening(result);
    Display.PackOpening(result, seed);
}
