using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Fortuitous.Opening;

namespace Fortuitous.Tests.Guards;

/// <summary>
/// Enforces the determinism discipline of ARCHITECTURE §5.3 against the core source itself.
/// </summary>
/// <remarks>
/// The three rules in CONTRIBUTING are the ones that "pass every test on your machine and only
/// fail for somebody else, on another CPU or in another locale, long after the change shipped".
/// A behavioural test cannot catch them: a `double` in the selection path produces the right
/// answer on the machine that wrote it, and a culture-sensitive comparison produces the right
/// answer in every locale but the one nobody runs.
/// <para>
/// So these read the source. An audit performed once is a fact about one afternoon; an audit
/// that runs on every build is a property of the codebase — which is the difference between
/// M3's audit item being done and being kept.
/// </para>
/// <para>
/// Comments and string literals are stripped before scanning, because this file's own subject
/// matter — "no floating point", "unordered iteration" — appears throughout the prose it checks.
/// </para>
/// </remarks>
public class SelectionPathAuditTests
{
    /// <summary>
    /// Files permitted to use <c>foreach</c>, each with the reason it cannot feed selection.
    /// </summary>
    /// <remarks>
    /// An allowlist rather than a ban: dictionaries are legitimate for lookup, and occasionally
    /// something genuinely order-independent needs enumerating. Adding an entry here should be a
    /// deliberate act with a justification attached, which is the whole mechanism.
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
        // Rule 1. JIT-level FMA contraction, vectorisation choices, and intrinsic
        // implementations differ across platforms, so a weight comparison landing near a
        // boundary can resolve one way on x64 and the other on ARM.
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
        // Rule 3. Ordering pool members under a Turkish locale would differ from an invariant
        // one, which is a determinism break that no amount of local testing reveals.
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
        // Rule 2. Dictionary and HashSet enumeration order is not contractual, so it must never
        // reach pool order, card order, or anything else selection walks.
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
        // An allowlist entry for a file that no longer uses foreach is a stale exemption, and
        // stale exemptions are how an allowlist quietly becomes permission for everything.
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
        // Guards the guards: a path change that silently found zero files would turn every
        // check above into a test that always passes.
        Assert.True(CoreSourceFiles().Count > 20, "Expected to scan the whole of src/Fortuitous.");
    }

    [Fact]
    public void The_scanner_still_sees_real_code()
    {
        // Watching the watchmen. Every check above is a regex over stripped source, so a
        // stripper that removed slightly too much would turn the whole audit into a suite of
        // tests that pass because they can no longer see anything.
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

        // And the checks themselves fire on it, not just the stripper.
        Assert.Matches(@"\b(float|double|decimal)\b|\bMath\.", stripped);
        Assert.Matches(@"\.ToLower\(\)|\.ToUpper\(\)|StringComparison\.(Current|Invariant)Culture", stripped);
    }

    [Fact]
    public void The_scanner_ignores_prose_and_literals()
    {
        // The other half: core discusses floating point and unordered iteration at length, in
        // exactly the files that must not contain either. Reporting those would get the checks
        // switched off inside a week.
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
        // Offences are reported by line number, so the stripper must not collapse lines or the
        // report would point at the wrong code.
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
    /// Replaces comments and string/char literals with blanks, preserving line numbers.
    /// </summary>
    /// <remarks>
    /// Necessary rather than fastidious: the core source discusses floating point and unordered
    /// iteration at length in exactly the files that must not contain them, so a naive scan
    /// would report every explanation as a violation and the checks would be turned off within a
    /// week.
    /// </remarks>
    /// <remarks>
    /// Internal rather than private so <see cref="RepositoryPathTests"/> can scan with the same
    /// stripper. A second copy would be a second thing to get subtly wrong, and the pair of
    /// tests above is what proves this one works.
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
