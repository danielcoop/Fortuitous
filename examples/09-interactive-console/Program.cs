using Fortuitous.Cards;
using Fortuitous.Examples.InteractiveConsole;
using Fortuitous.Opening;
using Fortuitous.Randomness;

var catalogue = SampleContent.BuildCatalogue();
var packs = SampleContent.BuildPacks(catalogue);
var collection = PlayerCollection.Instance;

// Where fresh seeds come from when you do not type one. One seed source for the whole session;
// a new generator per opening, built from the seed — never one generator reused across openings.
var seeds = new SeedSource();

// Off by default so 'open emberfall 12345' twice reproduces exactly. Switching it on is what
// makes the point that the context is an input: the same seed under a different collection is
// a different opening.
var duplicateProtection = false;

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

    // The one place typed text becomes a set id. Past here it cannot be mistaken for anything else.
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

    // State the opening reads is an explicit input, never hidden inside the opener: what the
    // player owns, the pity counters the last opening handed back, and the policy in force.
    // Replaying an opening means replaying the seed *and* this context.
    var context = new OpeningContext(
        collection,
        collection.PityCounters,
        duplicateProtection ? DuplicateProtection.PreferNew(factor: 4) : DuplicateProtection.None);

    var result = PackOpener.Open(pack, context, new Xoshiro256StarStar(seed));

    collection.AddOpening(result);
    Display.PackOpening(result, seed);
}
