using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;

namespace Fortuitous.Tests.PublicApi;

/// <summary>
/// Compares the public API of every shipped assembly with a checked-in listing.
/// </summary>
/// <remarks>
/// Everything public is a permanent commitment, so widening the API means editing that file on
/// purpose (ARCHITECTURE §7.2).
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

        // This covers only a small part of what the package promises, because the compiler loads
        // it. ContentConstantsGeneratorTests pins what it writes into a consumer's project.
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

            // Fails on purpose, as GoldenFile.Verify does. If it passed, a CI job with the variable
            // set would approve any change.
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
    /// <see cref="IRandomSource"/> asks only for a bounded draw, which is all that the engine uses.
    /// </summary>
    /// <remarks>
    /// It has no <c>Next()</c>, because a source such as <c>ScriptedRandomSource</c> has no raw
    /// bits to return.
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
    /// Results can only come from a real opening: they have no public constructor.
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

        // Lists what was added and removed. The listing is sorted, so comparing it line by line
        // would report every line after an added one.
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
