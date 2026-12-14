using System.Text.RegularExpressions;
using Fortuitous.Tests.Json;
using FortuitousSmoke;

namespace Fortuitous.Tests.Guards;

/// <summary>
/// Keeps the device smoke check (platforms/godot-smoke) honest on the desktop, where it can run
/// on every build.
/// </summary>
/// <remarks>
/// A device run is only evidence if its expectations are the desktop's: "the device produced the
/// cards it was told to expect" proves nothing if somebody edited the expectation. So the expected
/// cards are checked against the golden file, the content against the golden content, and the
/// whole check is run here, so a device that disagrees is the device's problem.
/// </remarks>
public class DeviceSmokeCheckTests
{
    private static string ContentPath => RepositoryPath.Of("platforms", "godot-smoke", "content", "alpha.json");

    [Fact]
    public void The_smoke_check_passes_on_the_desktop()
    {
        var results = SmokeCheck.Run(File.ReadAllText(ContentPath));

        Assert.All(results, result => Assert.True(result.Passed, $"{result.Name}: {result.Detail}"));
        Assert.Equal(6, results.Count);
    }

    [Fact]
    public void Its_expected_cards_are_the_golden_files()
    {
        var golden = File.ReadAllText(RepositoryPath.Of("tests", "Fortuitous.Tests", "Golden", "booster-fresh.golden.txt"));

        for (var seed = 0; seed < SmokeCheck.ExpectedCards.Length; seed++)
        {
            var block = Regex.Match(golden, $@"^seed {seed}\r?\n((?:  .*\r?\n)+)", RegexOptions.Multiline).Groups[1].Value;
            var cards = Regex.Matches(block, @"card=(\S+)").Select(m => m.Groups[1].Value).ToArray();

            Assert.Equal(cards, SmokeCheck.ExpectedCards[seed]);
        }
    }

    [Fact]
    public void Its_content_is_the_golden_content()
    {
        // The JSON transcription of GoldenContent, which JsonContentTests already proves opens
        // identically to the code-first content the golden file was written from.
        static string Normalise(string json) => Regex.Replace(json, @"\s+", string.Empty);

        Assert.Equal(Normalise(JsonContentSamples.GoldenEquivalent), Normalise(File.ReadAllText(ContentPath)));
    }
}
