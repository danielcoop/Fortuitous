using System.Text.RegularExpressions;
using Fortuitous.Cards;
using Fortuitous.Json;
using Fortuitous.Opening;
using Fortuitous.Randomness;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Fortuitous.Tests.Guards;

/// <summary>
/// The JSON document in README.md is extracted and actually loaded, and its first C# example is
/// extracted and actually compiled.
/// </summary>
/// <remarks>
/// A getting-started example is the first code anyone runs, and a broken one costs more trust
/// than a missing one. This one had a real defect when written — a pool filtered for commons in
/// a set that had none, which fails at load — and nothing but running it would have said so.
/// <para>
/// Reading the document out of the README rather than duplicating it here is the point: a copy
/// would drift, and the copy is not what anybody pastes.
/// </para>
/// </remarks>
public class ReadmeExampleTests
{
    /// <remarks>
    /// Compiled as a program with the SDK's implicit usings, which is what pasting it into a new
    /// console project does.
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

        // The variant the document declares was expanded into its own printing.
        Assert.True(content.Catalogue.TryGetCard(new CardId("mewtwo-foil"), out var foil));
        Assert.Equal("foil", foil.Variant!.Value.Value);

        // The counter key the README shows is the one the pack actually declares, so a reader
        // copying it into their storage validation gets the right answer.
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

        // The comment in the README says "1 in 8 of this slot is a mythic". If that stops being
        // true, the document is still valid and the prose is a lie — which this catches.
        //
        // The claim is about the mythic *group*, not any one printing: the odds line filters for
        // mythics, and the set has two of them once the foil is generated, so the 1-in-8 splits
        // into 1-in-16 each. Asserting the group is what the sentence actually promises, and it
        // keeps working when someone adds a third mythic.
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
    /// Every Fortuitous member the README's C# samples call still exists on the public API.
    /// </summary>
    /// <remarks>
    /// The JSON sample above is <i>run</i>; the C# samples cannot be, short of hosting a
    /// compiler. What can be checked is the failure that actually happens: an API is renamed,
    /// and the first code anybody pastes no longer compiles. So the samples are matched against
    /// the approved public-API listing — the same file that makes an API change deliberate.
    /// <para>
    /// Names that are not Fortuitous's are allowlisted rather than pattern-matched away, on the
    /// same reasoning as <see cref="SelectionPathAuditTests"/>'s <c>foreach</c> allowlist: an
    /// exclusion rule wide enough to cover every BCL call is wide enough to cover a renamed
    /// <c>Fortuitous</c> one too. Adding a call to the README means adding it here, which is a
    /// sentence of work and the reason the check keeps meaning something.
    /// </para>
    /// </remarks>
    [Fact]
    public void Every_api_the_readme_calls_still_exists()
    {
        // Not Fortuitous's, and deliberately enumerated. `Save` and `collection` are the
        // README's stand-ins for the reader's own code, which is the point they are making.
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

    /// <summary>Strips line comments, so prose in a sample is not read as code.</summary>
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
