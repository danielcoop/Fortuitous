namespace Fortuitous.Tests;

/// <summary>
/// Finds checked-in files in the working tree.
/// </summary>
/// <remarks>
/// The golden files, the approved API listings, the source audits and the README tests all read
/// files from the repository, and not from the build output.
/// <para>
/// <b>Never use <c>[CallerFilePath]</c> for this.</b> <c>ContinuousIntegrationBuild</c> rewrites
/// every embedded source path to start with <c>/_/</c>, and nothing exists there. The tests would
/// fail on CI and pass on every developer's machine.
/// </para>
/// <para>
/// The root is found from the location of the test binary. Paths below it are written out, so
/// moving a file means changing its path in the test that reads it.
/// </para>
/// </remarks>
internal static class RepositoryPath
{
    /// <summary>
    /// The file that marks the repository root. It is not <c>.git</c>, so the tests also run in a
    /// copy exported without history.
    /// </summary>
    private const string Marker = "Fortuitous.slnx";

    private static readonly string Discovered = FindRoot();

    /// <summary>The repository root, which holds the solution.</summary>
    internal static string Root => Discovered;

    /// <summary>A path below the repository root, given in repository-relative segments.</summary>
    internal static string Of(params string[] segments) =>
        Path.Combine(Discovered, Path.Combine(segments));

    private static string FindRoot()
    {
        // The test assembly is a few levels down, in tests/Fortuitous.Tests/bin/<config>/<tfm>/.
        // This walks up until it finds the root, because the depth can change.
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, Marker)))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException(
            $"Could not find '{Marker}' in or above '{AppContext.BaseDirectory}'. The tests that " +
            "read checked-in files — the golden files, the approved API listings, the " +
            "selection-path audit — need the working tree, so they have to run from a build " +
            "inside the repository.");
    }
}
