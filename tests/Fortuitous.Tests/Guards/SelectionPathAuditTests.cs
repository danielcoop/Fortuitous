using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Fortuitous.Opening;

namespace Fortuitous.Tests.Guards;

/// <summary>
/// Checks the core source against the determinism rules in ARCHITECTURE §5.3.
/// </summary>
/// <remarks>
/// A behavioural test cannot catch these mistakes. A `double` in the selection path gives the right
/// answer on the machine that wrote it, and a culture-sensitive comparison gives the right answer
/// in most locales. So these tests read the source on every build.
/// <para>
/// Comments and string literals are removed first, because the comments in core mention the things
/// that are forbidden.
/// </para>
/// </remarks>
public class SelectionPathAuditTests
{
    /// <summary>
    /// Files that may use <c>foreach</c>, each with the reason it cannot affect selection.
    /// </summary>
    /// <remarks>
    /// Sometimes a file needs to enumerate something whose order does not matter. Add an entry only
    /// with a reason.
    /// </remarks>
    private static readonly Dictionary<string, string> ForeachAllowlist = new(StringComparer.Ordinal)
    {
        ["Opening/PityCounters.cs"] =
            "Enumerates a counter dictionary to drop zeroed entries. Counters never feed pool " +
            "order or selection, and the exposed key order is sorted ordinally afterwards.",
    };

    [Fact]
    public void No_floating_point_arithmetic_reaches_the_core()
    {
        // Rule 1. Floating-point results differ across platforms, so a comparison near a boundary
        // can go one way on x64 and the other on ARM.
        var forbidden = new Regex(@"\b(float|double|decimal)\b|\bMath\.", RegexOptions.Compiled);
        var offences = Scan(forbidden);

        Assert.True(
            offences.Count == 0,
            "Floating-point arithmetic must not appear in core (ARCHITECTURE §5.3 rule 1). " +
            "Weights are integers and cumulative comparisons are integer comparisons.\n" +
            string.Join("\n", offences));
    }

    [Fact]
    public void No_culture_sensitive_string_comparison_reaches_the_core()
    {
        // Rule 3. With culture-sensitive comparison, pool order would depend on the machine's
        // locale.
        var forbidden = new Regex(
            @"\.ToLower\(\)|\.ToUpper\(\)|StringComparison\.(Current|Invariant)Culture",
            RegexOptions.Compiled);

        var offences = Scan(forbidden);

        Assert.True(
            offences.Count == 0,
            "Core must use ordinal string comparison only (ARCHITECTURE §5.3 rule 3). " +
            "Use StringComparison.Ordinal, string.CompareOrdinal, StringComparer.Ordinal, or " +
            "ToLowerInvariant.\n" +
            string.Join("\n", offences));
    }

    [Fact]
    public void Every_unordered_iteration_in_core_is_justified()
    {
        // Rule 2. The order in which a Dictionary or HashSet is enumerated is not guaranteed, so it
        // must never reach pool order, card order, or anything else that selection walks.
        var foreachStatement = new Regex(@"\bforeach\s*\(", RegexOptions.Compiled);
        var unjustified = new List<string>();

        foreach (var file in CoreSourceFiles())
        {
            var relative = RelativePath(file);

            if (ForeachAllowlist.ContainsKey(relative))
            {
                continue;
            }

            if (foreachStatement.IsMatch(StripCommentsAndLiterals(File.ReadAllText(file))))
            {
                unjustified.Add($"  {relative}");
            }
        }

        Assert.True(
            unjustified.Count == 0,
            "A foreach in core must be justified in this test's allowlist (ARCHITECTURE §5.3 " +
            "rule 2). Selection walks ordered arrays; if the enumeration is genuinely " +
            "order-independent, add it to ForeachAllowlist with the reason why.\n" +
            string.Join("\n", unjustified));
    }

    [Fact]
    public void The_allowlist_does_not_outlive_the_code_it_describes()
    {
        // Remove an entry once its file no longer uses foreach, or it would allow a new one without
        // review.
        var foreachStatement = new Regex(@"\bforeach\s*\(", RegexOptions.Compiled);
        var stale = new List<string>();

        foreach (var entry in ForeachAllowlist)
        {
            var path = Path.Combine(CoreDirectory(), entry.Key.Replace('/', Path.DirectorySeparatorChar));

            if (!File.Exists(path))
            {
                stale.Add($"  {entry.Key} (file no longer exists)");
            }
            else if (!foreachStatement.IsMatch(StripCommentsAndLiterals(File.ReadAllText(path))))
            {
                stale.Add($"  {entry.Key} (no longer uses foreach)");
            }
        }

        Assert.True(stale.Count == 0, "Stale foreach allowlist entries; remove them.\n" + string.Join("\n", stale));
    }

    [Fact]
    public void The_audit_actually_reads_something()
    {
        // Makes sure that the checks above had files to read.
        Assert.True(CoreSourceFiles().Count > 20, "Expected to scan the whole of src/Fortuitous.");
    }

    [Fact]
    public void The_scanner_still_sees_real_code()
    {
        // The checks above search source that has had comments and strings removed. If that removed
        // too much, they would find nothing and pass.
        var stripped = StripCommentsAndLiterals(
            "public double Weight;\n" +
            "float ratio = 1.0f;\n" +
            "var r = Math.Round(x);\n" +
            "foreach (var e in map) { }\n" +
            "var s = name.ToLower();\n");

        Assert.Contains("double", stripped, StringComparison.Ordinal);
        Assert.Contains("float", stripped, StringComparison.Ordinal);
        Assert.Contains("Math.Round", stripped, StringComparison.Ordinal);
        Assert.Contains("foreach", stripped, StringComparison.Ordinal);
        Assert.Contains(".ToLower()", stripped, StringComparison.Ordinal);

        // The checks also find a problem in this sample.
        Assert.Matches(@"\b(float|double|decimal)\b|\bMath\.", stripped);
        Assert.Matches(@"\.ToLower\(\)|\.ToUpper\(\)|StringComparison\.(Current|Invariant)Culture", stripped);
    }

    [Fact]
    public void The_scanner_ignores_prose_and_literals()
    {
        // The comments in core discuss floating point and unordered iteration, and must not be
        // reported.
        var stripped = StripCommentsAndLiterals(
            "// A double here would break determinism.\n" +
            "/* Math.Round and foreach are both forbidden. */\n" +
            "/// <remarks>No float arithmetic (see ToLower()).</remarks>\n" +
            "var message = \"use double precision\";\n" +
            "var verbatim = @\"foreach Math. double\";\n" +
            "var quote = '\\'';\n" +
            "var ok = 1;\n");

        Assert.DoesNotContain("double", stripped, StringComparison.Ordinal);
        Assert.DoesNotContain("float", stripped, StringComparison.Ordinal);
        Assert.DoesNotContain("Math.", stripped, StringComparison.Ordinal);
        Assert.DoesNotContain("foreach", stripped, StringComparison.Ordinal);
        Assert.DoesNotContain("ToLower", stripped, StringComparison.Ordinal);
        Assert.Contains("var ok = 1;", stripped, StringComparison.Ordinal);
    }

    [Fact]
    public void Stripping_preserves_line_numbers()
    {
        // Problems are reported by line number, so removing comments must not change the line
        // count.
        var source = "var a = 1;\n/* two\nline comment */\nvar b = 2;\n";

        Assert.Equal(source.Split('\n').Length, StripCommentsAndLiterals(source).Split('\n').Length);
    }

    private static List<string> Scan(Regex forbidden)
    {
        var offences = new List<string>();

        foreach (var file in CoreSourceFiles())
        {
            var lines = StripCommentsAndLiterals(File.ReadAllText(file)).Split('\n');

            for (var i = 0; i < lines.Length; i++)
            {
                var match = forbidden.Match(lines[i]);

                if (match.Success)
                {
                    offences.Add($"  {RelativePath(file)}:{i + 1}  '{match.Value}'");
                }
            }
        }

        return offences;
    }

    private static List<string> CoreSourceFiles()
    {
        var files = new List<string>();

        foreach (var file in System.IO.Directory.EnumerateFiles(CoreDirectory(), "*.cs", SearchOption.AllDirectories))
        {
            // obj/ and bin/ hold generated assembly attributes, not authored source.
            if (!file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                files.Add(file);
            }
        }

        files.Sort(StringComparer.Ordinal);
        return files;
    }

    private static string RelativePath(string file) =>
        Path.GetRelativePath(CoreDirectory(), file).Replace(Path.DirectorySeparatorChar, '/');

    private static string CoreDirectory() => RepositoryPath.Of("src", "Fortuitous");

    /// <summary>
    /// Replaces comments and string and char literals with blanks, keeping line numbers.
    /// </summary>
    /// <remarks>
    /// The comments in core discuss floating point and unordered iteration, and would otherwise be
    /// reported as violations. It is internal so that <see cref="RepositoryPathTests"/> can use it
    /// too.
    /// </remarks>
    internal static string StripCommentsAndLiterals(string source)
    {
        var output = new StringBuilder(source.Length);
        var i = 0;

        while (i < source.Length)
        {
            var c = source[i];

            if (c == '/' && i + 1 < source.Length && source[i + 1] == '/')
            {
                while (i < source.Length && source[i] != '\n')
                {
                    i++;
                }
            }
            else if (c == '/' && i + 1 < source.Length && source[i + 1] == '*')
            {
                i += 2;
                while (i + 1 < source.Length && !(source[i] == '*' && source[i + 1] == '/'))
                {
                    if (source[i] == '\n')
                    {
                        output.Append('\n');
                    }

                    i++;
                }

                i = Math.Min(i + 2, source.Length);
            }
            else if (c == '@' && i + 1 < source.Length && source[i + 1] == '"')
            {
                i += 2;
                while (i < source.Length)
                {
                    if (source[i] == '"' && (i + 1 >= source.Length || source[i + 1] != '"'))
                    {
                        i++;
                        break;
                    }

                    if (source[i] == '"')
                    {
                        i++;
                    }

                    if (source[i] == '\n')
                    {
                        output.Append('\n');
                    }

                    i++;
                }
            }
            else if (c == '"' || c == '\'')
            {
                var quote = c;
                i++;

                while (i < source.Length && source[i] != quote)
                {
                    i += source[i] == '\\' ? 2 : 1;
                }

                i++;
            }
            else
            {
                output.Append(c);
                i++;
            }
        }

        return output.ToString();
    }
}
