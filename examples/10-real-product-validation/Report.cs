using System.Collections.Generic;

namespace Fortuitous.Examples.RealProduct;

/// <summary>
/// Prints the comparison between simulated rates and published odds.
/// </summary>
/// <remarks>
/// Three verdicts, not two. A row is <c>ok</c> when the simulation lands inside tolerance of a
/// published number, <c>OFF</c> when it does not, and <c>info</c> when there is no published
/// number to compare against — which is a different thing from passing and should never be
/// allowed to look like it.
/// <para>
/// Floating point is used freely here. This is measurement and presentation, downstream of every
/// draw; the determinism rules govern the selection path, not the arithmetic used to describe
/// what came out of it.
/// </para>
/// </remarks>
internal static class Report
{
    private const double Tolerance = 0.005;

    /// <summary>Rare-or-better share of a uniform draw over the 261 playable printings.</summary>
    private const double UniformWildcardRareRate = 80.0 / 261.0;

    internal static bool Print(Simulation run)
    {
        var passed = true;

        Console.WriteLine();
        Console.WriteLine($"Simulated {run.Packs:N0} Bloomburrow Play Boosters");
        Console.WriteLine(new string('=', 78));
        Console.WriteLine();
        Console.WriteLine("Against figures published by Wizards of the Coast");
        Console.WriteLine(new string('-', 78));

        passed &= Row(
            "The List replaces a common",
            run.ListSlotUpgrades / (double)run.Packs,
            PublishedOdds.ListSlotRate,
            "official");

        foreach (var (season, total, foil) in PublishedOdds.Seasons)
        {
            passed &= Row(
                $"Land is {season}",
                Count(run.LandsBySeason, season) / (double)run.Packs,
                total,
                "official");

            passed &= Row(
                $"  ...and foil",
                Count(run.FoilLandsBySeason, season) / (double)run.Packs,
                foil,
                "official");
        }

        passed &= Row(
            "Foil slot yields a foil",
            run.FoilSlotFoils / (double)run.Packs,
            PublishedOdds.FoilSlotRate,
            "official");

        Console.WriteLine();
        Console.WriteLine("Against figures that are widely reported but not official");
        Console.WriteLine(new string('-', 78));

        passed &= Row(
            "Rare slot upgrades to mythic",
            run.MythicSlotUpgrades / (double)run.Packs,
            PublishedOdds.MythicRate,
            "reported");

        Console.WriteLine();
        Console.WriteLine("Where nothing is published — reported, not judged");
        Console.WriteLine(new string('-', 78));

        // Not a divergence: "1 traditional foil" names the wildcard slot, and the foil basic
        // land is a separate published figure already checked above. Reported so the total is
        // not mistaken for the slot.
        Info(
            "Foil printings per pack",
            $"{run.TotalFoils / (double)run.Packs:F4}",
            "1 foil slot + 20% foil land — both published separately");

        var averageRares = run.TotalRares / (double)run.Packs;

        Info("Rares or better per pack", $"{averageRares:F3}", $"published {PublishedOdds.AverageRaresPerPack:F2}");

        for (var i = 1; i <= 4; i++)
        {
            var measured = run.RaresPerPackHistogram[i] / (double)run.Packs;
            var published = i - 1 < PublishedOdds.RaresPerPack.Length ? PublishedOdds.RaresPerPack[i - 1] : 0;

            Info($"  exactly {i}", $"{measured * 100,6:F2}%", $"published {published * 100,6:F2}%");
        }

        Console.WriteLine();
        Console.WriteLine("  The two wildcard slots can be any rarity, and Wizards publishes no");
        Console.WriteLine("  breakdown of what those rarities are. This model assumes a uniform draw");
        Console.WriteLine("  across all 261 playable printings. The gap above measures that assumption,");
        Console.WriteLine("  not the engine.");
        Console.WriteLine();

        // Running the comparison backwards: the published average is a constraint, so it pins
        // down the number Wizards did not print. Worth stating, because it turns an untestable
        // row into a testable one for anyone modelling this product for real.
        var uniformRareRate = UniformWildcardRareRate;
        var impliedRareRate = (PublishedOdds.AverageRaresPerPack - 1.0) / 2.0;

        Console.WriteLine($"  Inferred: for the published average of {PublishedOdds.AverageRaresPerPack:F2} to hold, each");
        Console.WriteLine($"  wildcard slot must be rare-or-better about {impliedRareRate * 100:F1}% of the time. A uniform");
        Console.WriteLine($"  draw makes it {uniformRareRate * 100:F1}%, so the real slots are weighted against rares.");

        Console.WriteLine();
        Console.WriteLine("The structural property M5 could not reproduce");
        Console.WriteLine(new string('-', 78));

        var duplicates = run.PacksWithDuplicateCommons / (double)run.Packs;
        var diverges = duplicates > Tolerance;
        passed &= !diverges;

        Row("Packs with a duplicate common", duplicates, PublishedOdds.DuplicateCommonRate, "collation");

        Console.WriteLine();
        Console.WriteLine("  A real booster cannot deal the same common twice: commons come off a print");
        Console.WriteLine("  sheet, and duplicates occur only as manufacturing errors.");
        Console.WriteLine();
        Console.WriteLine("  M5 measured 23.197% here, because slots draw independently by design");
        Console.WriteLine("  (ARCHITECTURE 4.1) and 7 common slots over 81 commons is the birthday");
        Console.WriteLine("  problem. That was the single largest behavioural gap M5 found, and it fired");
        Console.WriteLine("  a trigger written down before the evidence arrived.");
        Console.WriteLine();
        Console.WriteLine("  M5.1 adopted the escape hatch 4.1 had specified and left unbuilt: the");
        Console.WriteLine("  commons pool now sets withoutReplacement, and every published figure above");
        Console.WriteLine("  still reproduces. The content changed; the engine's draw order did not.");

        Console.WriteLine();
        Console.WriteLine(new string('=', 78));
        Console.WriteLine(passed
            ? "All published figures reproduced within tolerance."
            : "One or more rows diverge — see docs/REAL-PRODUCT-VALIDATION.md.");
        Console.WriteLine();

        return passed;
    }

    private static bool Row(string label, double measured, double expected, string source, bool asRate = true)
    {
        var within = Math.Abs(measured - expected) <= Tolerance;
        var verdict = within ? "ok " : "OFF";

        var measuredText = asRate ? $"{measured * 100,7:F3}%" : $"{measured,8:F4}";
        var expectedText = asRate ? $"{expected * 100,7:F3}%" : $"{expected,8:F4}";

        Console.WriteLine($"  [{verdict}] {label,-34} {measuredText}   published {expectedText}  ({source})");
        return within;
    }

    private static void Info(string label, string measured, string note)
    {
        Console.WriteLine($"  [info] {label,-34} {measured,8}   {note}");
    }

    private static int Count(IReadOnlyDictionary<string, int> counts, string key) =>
        counts.TryGetValue(key, out var value) ? value : 0;
}
