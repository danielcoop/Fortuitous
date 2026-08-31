using System.Text.RegularExpressions;

namespace Fortuitous.Tests.Guards;

/// <summary>
/// Guards the mechanism the file-reading tests depend on (<see cref="RepositoryPath"/>).
/// </summary>
/// <remarks>
/// The golden files, the approved API listings, the selection-path audit and the README example
/// tests are the four guards this repository leans on hardest, and all four work by reading the
/// working tree. If locating the working tree is wrong, all four stop guarding at once — which
/// is exactly what happened on CI, and only on CI.
/// </remarks>
public class RepositoryPathTests
{
    [Fact]
    public void The_repository_root_is_found_from_the_test_binary()
    {
        Assert.True(
            File.Exists(Path.Combine(RepositoryPath.Root, "Fortuitous.slnx")),
            $"Expected a solution file at '{RepositoryPath.Root}'.");
    }

    [Theory]
    [InlineData("src", "Fortuitous")]
    [InlineData("src", "Fortuitous.Json")]
    [InlineData("tests", "Fortuitous.Tests", "Golden")]
    [InlineData("tests", "Fortuitous.Tests", "PublicApi")]
    public void Every_directory_the_suite_reads_from_exists(params string[] segments)
    {
        var path = RepositoryPath.Of(segments);

        // These paths are written out rather than derived, so a directory that moves has to be
        // updated here. That is the trade deliberately taken: an explicit path fails loudly on
        // the day of the move, where a derived one would keep pointing somewhere plausible.
        Assert.True(System.IO.Directory.Exists(path), $"No directory at '{path}'.");
    }

    /// <summary>
    /// The regression guard for the CI failure this class exists because of.
    /// </summary>
    /// <remarks>
    /// <c>[CallerFilePath]</c> is the obvious way to find a checked-in file next to a test, and
    /// it is wrong here: a deterministic build rewrites the path to a synthetic root
    /// (<c>/_/tests/...</c>), so the file is looked for somewhere that does not exist. It fails
    /// only where <c>ContinuousIntegrationBuild</c> is set — which is CI and the release
    /// checklist, and never a developer machine.
    /// <para>
    /// <c>Directory.Build.props</c> now scopes that property to <c>src/</c>, so the trap is
    /// disarmed as well as avoided. This check is the belt to that pair of braces: a command
    /// line passing the property explicitly still overrides the project, and the next person to
    /// reach for the obvious API deserves to be told in a test rather than in a CI log a week
    /// later.
    /// </para>
    /// </remarks>
    [Fact]
    public void No_test_locates_a_repository_file_from_its_own_source_path()
    {
        var attribute = new Regex(@"CallerFilePath", RegexOptions.Compiled);
        var offenders = new List<string>();

        foreach (var file in TestSourceFiles())
        {
            // Stripped first, because this file discusses the attribute at length and the whole
            // point of the audit next door is that prose must not trip a check.
            if (attribute.IsMatch(SelectionPathAuditTests.StripCommentsAndLiterals(File.ReadAllText(file))))
            {
                offenders.Add($"  {Path.GetRelativePath(RepositoryPath.Root, file)}");
            }
        }

        Assert.True(
            offenders.Count == 0,
            "A test located a file from [CallerFilePath]. A deterministic build rewrites that " +
            "path to a synthetic root, so the file is not found and the test fails on CI while " +
            "passing everywhere else. Use RepositoryPath instead.\n" +
            string.Join("\n", offenders));
    }

    [Fact]
    public void The_scan_actually_reads_the_suite()
    {
        // Guards the guard: a path change that silently found zero files would turn the check
        // above into a test that always passes.
        Assert.True(TestSourceFiles().Count > 20, "Expected to scan the whole test project.");
    }

    private static List<string> TestSourceFiles()
    {
        var root = RepositoryPath.Of("tests");
        var files = new List<string>();

        foreach (var file in System.IO.Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            if (!file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                files.Add(file);
            }
        }

        files.Sort(StringComparer.Ordinal);
        return files;
    }
}
