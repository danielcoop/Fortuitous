using System.Text.RegularExpressions;
using Fortuitous.Cards;
using Fortuitous.Json;
using Fortuitous.Opening;
using Fortuitous.Randomness;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Fortuitous.Tests.Guards;

/// <summary>
/// Loads the JSON document in README.md, and compiles its first C# example.
/// </summary>
/// <remarks>
/// These are the first code anyone tries, so they have to work. They are read out of the README,
/// because a copy here could differ from what people paste.
/// </remarks>
public class ReadmeExampleTests
{
    /// <remarks>
    /// Compiled as a program with the SDK's implicit usings, as if it were pasted into a new
    /// console project.
    /// </remarks>
    [Fact]
    public void The_getting_started_example_compiles()
    {
        var readme = File.ReadAllText(RepositoryPath.Of("README.md"));
        var example = Regex.Match(readme, "```csharp\r?\n(.*?)```", RegexOptions.Singleline).Groups[1].Value;

        Assert.Contains("PackOpener.Open", example);

        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Append(typeof(CardId).Assembly.Location)
            .Distinct()
            .Select(path => MetadataReference.CreateFromFile(path));

        var errors = CSharpCompilation.Create(
                "Readme",
                [
                    CSharpSyntaxTree.ParseText("global using System; global using System.Collections.Generic;"),
                    CSharpSyntaxTree.ParseText(example),
                ],
                references,
                new CSharpCompilationOptions(OutputKind.ConsoleApplication))
            .GetDiagnostics()
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

        Assert.Empty(errors);
    }

    [Fact]
    public void The_json_document_in_the_readme_loads()
    {
        var content = JsonContent.Read(ExtractJsonBlock());

        Assert.True(content.TryGetPack("Booster", out var pack));
        Assert.Equal(4, pack.Slots.Count);

        // The variant in the document became a printing of its own.
        Assert.True(content.Catalogue.TryGetCard(new CardId("mewtwo-foil"), out var foil));
        Assert.Equal("foil", foil.Variant!.Value.Value);

        // The pack uses the counter key that the README shows, so a reader can copy it into their
        // own storage check.
        Assert.Equal(new[] { Key("mythic") }, pack.PityCounterKeys);
    }

    [Fact]
    public void The_readme_pack_opens()
    {
        var content = JsonContent.Read(ExtractJsonBlock());
        content.TryGetPack("Booster", out var pack);

        for (ulong seed = 0; seed < 16; seed++)
        {
            var result = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed));

            Assert.Equal(4, result.Cards.Count);
            Assert.All(result.Cards, c => Assert.Equal("base", c.Card.Set.Value));
        }
    }

    [Fact]
    public void The_chase_pool_reads_back_as_the_odds_the_readme_claims()
    {
        var content = JsonContent.Read(ExtractJsonBlock());
        content.TryGetPack("Booster", out var pack);

        // The README says "1 in 8 of this slot is a mythic", so this checks that the text is true.
        //
        // It checks the mythics as a group. There are two of them once the foil is generated, so
        // each has 1 in 16.
        var chase = pack.Slots[3].Upgrade!.Pool;

        ulong mythicWeight = 0;

        for (var i = 0; i < chase.Entries.Count; i++)
        {
            if (chase.Entries[i].Card.Rarity.Value == "mythic")
            {
                mythicWeight += chase.Entries[i].Weight;
            }
        }

        Assert.Equal(chase.TotalWeight, mythicWeight * 8);
    }

    /// <summary>
    /// Every Fortuitous member that the README's C# samples call still exists in the public API.
    /// </summary>
    /// <remarks>
    /// This catches a rename that would break the samples, by comparing them with the approved API
    /// listing.
    /// <para>
    /// Names that are not Fortuitous's are listed one by one, because a pattern wide enough to
    /// cover every .NET call could also hide a renamed Fortuitous one. If you add a call to the
    /// README, add it here.
    /// </para>
    /// </remarks>
    [Fact]
    public void Every_api_the_readme_calls_still_exists()
    {
        // Not Fortuitous's. `Save` and `collection` stand for the reader's own code.
        var notOurs = new HashSet<string>(StringComparer.Ordinal)
        {
            "Console", "WriteLine", "File", "ReadAllText", "Save", "Length",

            // The constants the samples declare for themselves, or have generated for them.
            "Base", "Common", "Uncommon", "Rare", "Mythic", "Mewtwo", "Rarities",
        };

        var approved = File.ReadAllText(Path.Combine(
            Path.GetDirectoryName(RepositoryFile("README.md"))!,
            "tests", "Fortuitous.Tests", "PublicApi", "Fortuitous.approved.txt"))
            + File.ReadAllText(Path.Combine(
                Path.GetDirectoryName(RepositoryFile("README.md"))!,
                "tests", "Fortuitous.Tests", "PublicApi", "Fortuitous.Json.approved.txt"))
            + File.ReadAllText(Path.Combine(
                Path.GetDirectoryName(RepositoryFile("README.md"))!,
                "tests", "Fortuitous.Tests", "PublicApi", "Fortuitous.Scenarios.approved.txt"));

        var samples = Regex.Matches(
            File.ReadAllText(RepositoryFile("README.md")),
            "```csharp\r?\n(.*?)```",
            RegexOptions.Singleline);

        Assert.True(samples.Count > 0, "README.md no longer contains a ```csharp block.");

        var missing = new List<string>();

        foreach (Match sample in samples)
        {
            var code = StripComments(sample.Groups[1].Value);

            // Member accesses and type names: `.Foo(`, `.Foo`, `new Foo(`, `Foo.Bar`.
            foreach (Match call in Regex.Matches(code, @"(?:\.|new\s+)([A-Z][A-Za-z0-9_]*)"))
            {
                var name = call.Groups[1].Value;

                if (!notOurs.Contains(name) && !approved.Contains(name, StringComparison.Ordinal))
                {
                    missing.Add(name);
                }
            }
        }

        Assert.True(
            missing.Count == 0,
            "README.md calls these, and they are not on the approved public API: " +
            string.Join(", ", missing.Distinct(StringComparer.Ordinal)) +
            ". Either the sample is stale, or the name belongs in this test's allowlist.");
    }

    /// <summary>Strips line comments, so that text in a sample is not read as code.</summary>
    private static string StripComments(string code) => Regex.Replace(code, "//[^\n]*", " ");

    /// <summary>Pulls the single ```jsonc block out of README.md.</summary>
    private static string ExtractJsonBlock()
    {
        var readme = File.ReadAllText(RepositoryFile("README.md"));
        var match = Regex.Match(readme, "```jsonc\\r?\\n(.*?)```", RegexOptions.Singleline);

        Assert.True(match.Success, "README.md no longer contains a ```jsonc block.");

        return match.Groups[1].Value;
    }

    private static string RepositoryFile(string name) => RepositoryPath.Of(name);
}
