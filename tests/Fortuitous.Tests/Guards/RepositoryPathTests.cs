using System.Text.RegularExpressions;

namespace Fortuitous.Tests.Guards;

/// <summary>
/// Checks how the tests find files in the repository (<see cref="RepositoryPath"/>).
/// </summary>
/// <remarks>
/// The golden files, the approved API listings, the source audits and the README tests all read the
/// working tree. If finding it went wrong, all of them would stop working at once.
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

        // These paths are written out, so moving a directory fails here until the path is updated.
        Assert.True(System.IO.Directory.Exists(path), $"No directory at '{path}'.");
    }

    /// <summary>
    /// No test finds a file through <c>[CallerFilePath]</c>.
    /// </summary>
    /// <remarks>
    /// A deterministic build rewrites that path to start with <c>/_/</c>, so the file is not found.
    /// It fails only where <c>ContinuousIntegrationBuild</c> is set, which is never the case on a
    /// developer's machine.
    /// <para>
    /// <c>Directory.Build.props</c> sets that property for <c>src/</c> only, but the command line
    /// can still set it for every project.
    /// </para>
    /// </remarks>
    [Fact]
    public void No_test_locates_a_repository_file_from_its_own_source_path()
    {
        var attribute = new Regex(@"CallerFilePath", RegexOptions.Compiled);
        var offenders = new List<string>();

        foreach (var file in TestSourceFiles())
        {
            // Comments are removed first, because this file's own comments name the attribute.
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
        // Makes sure that the check above had files to read.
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
