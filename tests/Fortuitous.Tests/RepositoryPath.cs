namespace Fortuitous.Tests;

/// <summary>
/// Locates checked-in files in the working tree.
/// </summary>
/// <remarks>
/// Several of this suite's strongest guards are not assertions about objects — they read files
/// out of the repository itself: the golden files, the approved API listings, the core source
/// <see cref="Guards.SelectionPathAuditTests"/> scans, the <c>Fortuitous.Json</c> source
/// <see cref="Guards.PlatformConsumptionTests"/> audits, and the README the example tests
/// compile. Every one of them needs the working tree rather than the build output.
/// <para>
/// <b>Why these do not use <c>[CallerFilePath]</c>, which is the obvious way.</b> They did, and
/// it was wrong in exactly the place it mattered. <c>ContinuousIntegrationBuild</c> — set for CI
/// in <c>Directory.Build.props</c>, and again by the release checklist — turns on
/// <c>DeterministicSourcePaths</c>, which rewrites every embedded source path to a normalised
/// root: <c>/_/tests/Fortuitous.Tests/PublicApi/PublicApiTests.cs</c>. Nothing exists at that
/// path at runtime, so all twenty-one of these tests failed on CI with "No approved listing at
/// /_/..." while passing on every developer machine.
/// </para>
/// <para>
/// That is the worst possible failure shape for this particular set of tests. They exist to
/// catch what no behavioural test can — a determinism break, a widened public surface, a
/// floating-point comparison in the selection path — and they were the ones not running where
/// nobody was looking.
/// </para>
/// <para>
/// So the repository root is discovered from the test binary's own location instead, which
/// depends on nothing the compiler is entitled to rewrite. Paths below it are written out
/// explicitly: moving the golden files should be a deliberate edit here, in the same way that
/// changing an approved listing is a deliberate edit to a reviewed file.
/// </para>
/// </remarks>
internal static class RepositoryPath
{
    /// <summary>
    /// The file that identifies the repository root. The solution rather than <c>.git</c>: a
    /// checkout exported without history is still a working tree these tests can run in.
    /// </summary>
    private const string Marker = "Fortuitous.slnx";

    private static readonly string Discovered = FindRoot();

    /// <summary>The repository root — the directory holding the solution.</summary>
    internal static string Root => Discovered;

    /// <summary>A path below the repository root, given in repository-relative segments.</summary>
    internal static string Of(params string[] segments) =>
        Path.Combine(Discovered, Path.Combine(segments));

    private static string FindRoot()
    {
        // The test assembly lives at tests/Fortuitous.Tests/bin/<config>/<tfm>/, so the root is
        // a few levels up. Walking rather than counting, because the depth changes with the
        // configuration and would be a silent off-by-one the day it did.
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
