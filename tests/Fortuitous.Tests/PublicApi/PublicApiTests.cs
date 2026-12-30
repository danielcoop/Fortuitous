using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;

namespace Fortuitous.Tests.PublicApi;

/// <summary>
/// Pins the public surface of every shipped assembly against a checked-in listing.
/// </summary>
/// <remarks>
/// ROADMAP M6 opens with "everything shipped is a permanent commitment". A review performed once
/// is a fact about the day it happened — the same argument
/// <see cref="Guards.SelectionPathAuditTests"/> makes about the determinism audit — so the
/// review is a file, and widening the surface means editing that file on purpose.
/// <para>
/// This is the shape ARCHITECTURE §7.2 already names for content stability: a checked-in
/// baseline, diffed in CI. Roslyn's public-API analyzers do the same job for the same reason.
/// </para>
/// </remarks>
public class PublicApiTests
{
    private const string RegenerateVariable = "FORTUITOUS_REGENERATE_PUBLIC_API";

    public static TheoryData<string> ShippedAssemblies => new()
    {
        "Fortuitous",
        "Fortuitous.Economy",
        "Fortuitous.Json",
        "Fortuitous.Minting",
        "Fortuitous.Scenarios",
        "Fortuitous.Storage",

        // Loaded by the compiler rather than referenced, so this is the small half of what the
        // package promises. The other half is what it writes into a consumer's project: the
        // attribute and the generated classes, pinned by ContentConstantsGeneratorTests.
        "FortuitousGenerators",
    };

    [Theory]
    [MemberData(nameof(ShippedAssemblies))]
    public void Public_surface_matches_the_approved_listing(string assemblyName)
    {
        var assembly = Assembly.Load(assemblyName);
        var actual = PublicApiSurface.Render(assembly);
        var path = Path.Combine(Directory(), assemblyName + ".approved.txt");

        if (Environment.GetEnvironmentVariable(RegenerateVariable) == "1")
        {
            File.WriteAllText(path, actual, new UTF8Encoding(false));

            // Fails on purpose, for the reason GoldenFile.Verify does: a regeneration that
            // reported success would let a CI job with the variable set approve any change.
            Assert.Fail(
                $"Approved API listing for '{assemblyName}' was regenerated. " +
                $"Review the diff, commit it, then re-run without {RegenerateVariable}.");
        }

        if (!File.Exists(path))
        {
            Assert.Fail($"No approved listing at {path}. Create it with {RegenerateVariable}=1.");
        }

        var expected = File.ReadAllText(path).Replace("\r\n", "\n");

        if (!string.Equals(actual.Replace("\r\n", "\n"), expected, StringComparison.Ordinal))
        {
            Assert.Fail(
                $"The public surface of '{assemblyName}' no longer matches its approved listing.\n\n" +
                "Anything removed or changed here breaks every consumer compiled against it, and\n" +
                "anything added is a commitment that cannot be withdrawn after 1.0.\n\n" +
                $"File: {path}\n" +
                $"Regenerate with {RegenerateVariable}=1 once the change is intended.\n\n" +
                Difference(expected, actual.Replace("\r\n", "\n")));
        }
    }

    /// <summary>
    /// The engine only ever asks for a bounded draw, so that is all the interface asks for.
    /// </summary>
    /// <remarks>
    /// M6's API review removed <c>Next()</c> from <see cref="IRandomSource"/>. An interface
    /// member that an implementation may legitimately refuse — <c>ScriptedRandomSource</c> threw
    /// on it — is a member waiting to be called by something that had no reason to suspect it
    /// would fail.
    /// </remarks>
    [Fact]
    public void Random_source_interface_asks_only_for_a_bounded_draw()
    {
        var members = typeof(IRandomSource).GetMembers()
            .Where(m => m is not MethodInfo { IsSpecialName: true })
            .Select(m => m.Name)
            .OrderBy(name => name, StringComparer.Ordinal);

        Assert.Equal(new[] { "AlgorithmId", "NextBounded" }, members);
    }

    /// <summary>
    /// Results describe an opening that happened; there is no public way to assert one did.
    /// </summary>
    [Theory]
    [InlineData(typeof(OpeningResult))]
    [InlineData(typeof(OpenedCard))]
    [InlineData(typeof(CardPool))]
    public void Engine_outputs_cannot_be_fabricated(Type type)
    {
        Assert.Empty(type.GetConstructors(BindingFlags.Public | BindingFlags.Instance));
    }

    private static string Difference(string expected, string actual)
    {
        var expectedLines = expected.Split('\n');
        var actualLines = actual.Split('\n');
        var removed = expectedLines.Except(actualLines, StringComparer.Ordinal).ToList();
        var added = actualLines.Except(expectedLines, StringComparer.Ordinal).ToList();
        var text = new StringBuilder();

        // Set difference rather than first-line difference: an API listing is sorted, so one
        // added member shifts everything after it and a positional diff would report the shift.
        foreach (var line in removed.Where(l => l.Length > 0).Take(20))
        {
            text.Append("  removed: ").Append(line.Trim()).Append('\n');
        }

        foreach (var line in added.Where(l => l.Length > 0).Take(20))
        {
            text.Append("  added:   ").Append(line.Trim()).Append('\n');
        }

        return text.Length == 0 ? "(the files differ only in ordering or whitespace)" : text.ToString();
    }

    private static string Directory() =>
        RepositoryPath.Of("tests", "Fortuitous.Tests", "PublicApi");
}
