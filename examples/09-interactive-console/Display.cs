using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Packs;

namespace Fortuitous.Examples.InteractiveConsole;

/// <summary>
/// Console rendering. Presentation lives entirely here: Fortuitous returns what was drawn and
/// how, and takes no position on how it should be shown or in what order it should be revealed.
/// </summary>
internal static class Display
{
    internal static void PackOpening(OpeningResult result, ulong seed)
    {
        Console.WriteLine();
        Console.WriteLine($"{result.Pack.Name}  (seed {seed})");
        Console.WriteLine(new string('-', 60));

        // Results arrive in slot order. Reordering to build suspense would be a presentation
        // decision, and the provenance below is what would drive it.
        foreach (var opened in result.Cards)
        {
            var marker = opened.WasUpgraded ? "*" : " ";
            var name = opened.Card.Variant is null
                ? opened.Card.Name
                : $"{opened.Card.Name} [{opened.Card.Variant.Value.Value}]";

            Console.Write($" {marker} ");
            WriteRarity(opened.Card.Rarity);
            Console.Write($"  {name}");
            Console.WriteLine();

            // A slot can be several tiers deep, so provenance says how far up it went as well as
            // how the last tier fired. Tier 1 is the slot's own upgrade; tier 2 is the one
            // nested in it.
            var tier = opened.UpgradeTier > 1 ? $" to tier {opened.UpgradeTier}" : string.Empty;

            var origin = opened.UpgradeSource switch
            {
                UpgradeSource.Roll => $"upgraded{tier}, drew from pool '{opened.PoolName}'",
                UpgradeSource.Pity =>
                    $"upgraded{tier} by bad-luck protection, drew from pool '{opened.PoolName}'",
                _ => $"pool '{opened.PoolName}'",
            };

            var duplicates = opened.DuplicateProtection switch
            {
                DuplicateProtectionOutcome.Applied => ", new cards favoured",
                DuplicateProtectionOutcome.Exhausted => ", you already own every card it could offer",
                _ => string.Empty,
            };

            WriteDim($"      from slot '{opened.SlotName}' — {origin}{duplicates}");

            if (SampleContent.FlavourText.TryGetValue(opened.Card.Id, out var flavour))
            {
                // Flavour text comes from the example's own side table, not from the card.
                WriteDim($"      \"{flavour}\"");
            }
        }

        Console.WriteLine();

        var upgrades = result.Cards.Count(c => c.WasUpgraded);
        if (upgrades > 0)
        {
            var byPity = result.Cards.Count(c => c.UpgradeSource == UpgradeSource.Pity);
            var how = byPity > 0 ? $" ({byPity} by bad-luck protection)" : string.Empty;
            Console.WriteLine($" * {upgrades} slot upgrade(s) fired{how}.");
        }

        foreach (var key in result.UpdatedPityCounters.Keys)
        {
            // The counters are handed back, not kept: storing them is the consumer's job.
            WriteDim($"   pity '{key}': {result.UpdatedPityCounters.MissesFor(key)} miss(es) since the last upgrade");
        }

        Console.WriteLine();
    }

    internal static void Collection(Catalogue catalogue, PlayerCollection collection)
    {
        Console.WriteLine();

        if (collection.IsEmpty)
        {
            Console.WriteLine("Your collection is empty. Try: open emberfall");
            Console.WriteLine();
            return;
        }

        foreach (var set in catalogue.Sets)
        {
            var owned = 0;
            var obtainable = 0;

            foreach (var card in set.Cards)
            {
                obtainable++;

                if (collection.CountOf(card.Id) > 0)
                {
                    owned++;
                }
            }

            Console.WriteLine();
            Console.WriteLine($"{set.Name}  —  {owned}/{obtainable} printings");
            Console.WriteLine(new string('-', 60));

            foreach (var card in set.Cards)
            {
                var count = collection.CountOf(card.Id);

                if (count == 0)
                {
                    WriteDim($"   ·  {Pad(card.Rarity.Value, 9)} {NameOf(card)}");
                    continue;
                }

                Console.Write($"  {count,2}x ");
                WriteRarity(card.Rarity);
                Console.WriteLine($" {NameOf(card)}");
            }
        }

        Console.WriteLine();
        Console.WriteLine(
            $"{collection.TotalCards} card(s), {collection.DistinctPrintings} distinct, " +
            $"from {collection.PacksOpened} pack(s).");
        Console.WriteLine();
    }

    internal static void Sets(Catalogue catalogue, IReadOnlyDictionary<string, PackDefinition> packs)
    {
        Console.WriteLine();

        foreach (var set in catalogue.Sets)
        {
            var slots = packs.TryGetValue(set.Id.Value, out var pack)
                ? $"{pack.Slots.Count}-card booster"
                : "no pack defined";

            Console.WriteLine($"  {Pad(set.Id.Value, 12)} {Pad(set.Name, 14)} {set.Cards.Count} printings, {slots}");
        }

        Console.WriteLine();
    }

    internal static void Help()
    {
        Console.WriteLine();
        Console.WriteLine("  sets                  List the available sets");
        Console.WriteLine("  open <setid>          Open a pack from that set");
        Console.WriteLine("  open <setid> <seed>   Open a pack from a fixed seed, reproducibly");
        Console.WriteLine("  collection            Show what you own");
        Console.WriteLine("  protection            Toggle duplicate protection on or off");
        Console.WriteLine("  help                  Show this");
        Console.WriteLine("  exit                  Quit");
        Console.WriteLine();
        Console.WriteLine("  Openings are a pure function of (pack, context, seed), so the same seed");
        Console.WriteLine("  gives the identical pack every time — as long as the context matches too.");
        Console.WriteLine("  Turn 'protection' on and the collection becomes part of that context: the");
        Console.WriteLine("  same seed then produces a different pack as your collection fills up.");
        Console.WriteLine();
        Console.WriteLine("  The rare slot is two tiers deep: mythic 1 in 8, and then the secret tier");
        Console.WriteLine("  1 in 4 of THOSE — with a separate guarantee on each. Try 'open emberfall");
        Console.WriteLine("  12345' for one that goes all the way up.");
        Console.WriteLine();
    }

    internal static void Error(string message)
    {
        var previous = Console.ForegroundColor;
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"  {message}");
        Console.ResetColor();
        Console.ForegroundColor = previous;
        Console.WriteLine();
    }

    private static string NameOf(CardDefinition card) =>
        card.Variant is null ? card.Name : $"{card.Name} [{card.Variant.Value.Value}]";

    private static void WriteRarity(Rarity rarity)
    {
        var previous = Console.ForegroundColor;

        Console.ForegroundColor = rarity.Value switch
        {
            "secret" => ConsoleColor.Red,
            "mythic" => ConsoleColor.Magenta,
            "rare" => ConsoleColor.Yellow,
            "uncommon" => ConsoleColor.Cyan,
            "promo" => ConsoleColor.Green,
            _ => ConsoleColor.Gray,
        };

        Console.Write(Pad(rarity.Value, 9));
        Console.ForegroundColor = previous;
    }

    private static void WriteDim(string text)
    {
        var previous = Console.ForegroundColor;
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine(text);
        Console.ForegroundColor = previous;
    }

    private static string Pad(string value, int width) =>
        value.Length >= width ? value : value + new string(' ', width - value.Length);
}
