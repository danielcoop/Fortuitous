using Fortuitous.Cards;
using Fortuitous.Examples.InteractiveConsole;
using Fortuitous.Opening;
using Fortuitous.Randomness;

var catalogue = SampleContent.BuildCatalogue();
var packs = SampleContent.BuildPacks(catalogue);
var collection = PlayerCollection.Instance;

// Gives a seed when you do not type one. One seed source serves the whole session, and each opening
// gets a new generator built from its seed.
var seeds = new SeedSource();

// Off by default, so that 'open emberfall 12345' twice gives the same pack. With it on, the same
// seed gives a different opening once the collection has changed.
var duplicateProtection = false;

// Building the catalogue already checked it: duplicate ids and alias collisions would have thrown.
// These are only suspicions.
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

        case "protection":
            duplicateProtection = !duplicateProtection;
            Console.WriteLine();
            Console.WriteLine(duplicateProtection
                ? "  Duplicate protection on: unowned cards are four times as likely."
                : "  Duplicate protection off.");
            Console.WriteLine();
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

    // Typed text becomes a set id here, and nowhere else.
    var setId = new SetId(parts[1].ToLowerInvariant());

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
        seed = seeds.Next();
    }

    // Everything the opening reads is passed in: what the player owns, the pity counters from the
    // last opening, and the protection policy. A replay needs the seed *and* this context.
    var context = new OpeningContext(
        collection,
        collection.PityCounters,
        duplicateProtection ? DuplicateProtection.PreferNew(factor: 4) : DuplicateProtection.None);

    var result = PackOpener.Open(pack, context, new Xoshiro256StarStar(seed));

    collection.AddOpening(result);
    Display.PackOpening(result, seed);
}
