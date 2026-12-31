using System.Runtime.CompilerServices;
using System.Text;

namespace Fortuitous.Tests.Golden;

/// <summary>
/// Reads and compares checked-in golden files.
/// </summary>
/// <remarks>
/// The files are read from the working tree and not from the build output, so that a regenerated
/// file can be reviewed and committed.
/// </remarks>
public static class GoldenFile
{
    /// <summary>Set this and run the suite to rewrite the files from current behaviour.</summary>
    private const string RegenerateVariable = "FORTUITOUS_REGENERATE_GOLDEN";

    public static void Verify(string scenario, string actual)
    {
        var path = Path.Combine(Directory(), scenario + ".golden.txt");

        if (Environment.GetEnvironmentVariable(RegenerateVariable) == "1")
        {
            File.WriteAllText(path, actual, new UTF8Encoding(false));

            // This fails on purpose. If it passed, a CI job with the variable set would rewrite
            // every expectation to match the current code and report success.
            Assert.Fail(
                $"Golden file '{scenario}' was regenerated from current behaviour. " +
                "Review the diff, commit it, then re-run without " + RegenerateVariable + ".");
        }

        if (!File.Exists(path))
        {
            Assert.Fail(
                $"No golden file for scenario '{scenario}' at {path}. " +
                $"Create it by running with {RegenerateVariable}=1.");
        }

        // Git may check these out with CRLF, and line endings are not what is being pinned.
        var expected = Normalise(File.ReadAllText(path));

        if (!string.Equals(Normalise(actual), expected, StringComparison.Ordinal))
        {
            Assert.Fail(
                $"Scenario '{scenario}' no longer matches its golden file.\n\n" +
                "An opening that already existed now produces something different. Unless the\n" +
                "algorithm id in the file header changed too, that is a determinism break: every\n" +
                "seed a consumer has persisted would replay to different cards.\n\n" +
                $"File: {path}\n" +
                $"Regenerate with {RegenerateVariable}=1 once you are sure the change is intended.\n\n" +
                FirstDifference(expected, Normalise(actual)));
        }
    }

    private static string Normalise(string text) => text.Replace("\r\n", "\n");

    /// <summary>
    /// The first differing line, with context, because a dump of twenty openings would hide it.
    /// </summary>
    private static string FirstDifference(string expected, string actual)
    {
        var expectedLines = expected.Split('\n');
        var actualLines = actual.Split('\n');
        var shared = Math.Min(expectedLines.Length, actualLines.Length);

        for (var i = 0; i < shared; i++)
        {
            if (!string.Equals(expectedLines[i], actualLines[i], StringComparison.Ordinal))
            {
                return $"First difference at line {i + 1}:\n" +
                       $"  expected: {expectedLines[i]}\n" +
                       $"  actual:   {actualLines[i]}";
            }
        }

        return $"Files agree for {shared} line(s), then differ in length: " +
               $"expected {expectedLines.Length} line(s), got {actualLines.Length}.";
    }

    private static string Directory() =>
        RepositoryPath.Of("tests", "Fortuitous.Tests", "Golden");
}
