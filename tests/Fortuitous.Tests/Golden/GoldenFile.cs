using System.Runtime.CompilerServices;
using System.Text;

namespace Fortuitous.Tests.Golden;

/// <summary>
/// Reads and compares checked-in golden files.
/// </summary>
/// <remarks>
/// Files are located from this source file's own path rather than copied to the build output,
/// so regenerating writes back to the working tree where it can be reviewed and committed —
/// a regenerated file that only exists in <c>bin/</c> would help nobody.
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

            // Deliberately a failure, not a pass. If regeneration passed, a CI job with the
            // variable set would rewrite every expectation and report success — the suite would
            // agree with whatever the code currently does, which is the opposite of the point.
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

        // Normalised because git may check these out with CRLF; the line endings are not what
        // is being pinned.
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
    /// The first differing line, with context. A whole-file dump of twenty openings would bury
    /// the one line that moved.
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

    private static string Directory([CallerFilePath] string sourcePath = "") =>
        Path.GetDirectoryName(sourcePath)!;
}
