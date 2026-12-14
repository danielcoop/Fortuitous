using System.Text.RegularExpressions;

namespace Fortuitous.Tests.Guards;

/// <summary>
/// Enforces core's component structure (ARCHITECTURE §8.1) against the core source itself: each
/// folder is one namespace, and components depend on each other in one direction only.
/// </summary>
/// <remarks>
/// The guarantee an assembly split is usually reached for, at none of its cost, and with a reason
/// attached to the failure rather than a missing-reference error (STRUCTURE-REVIEW D6). The layout
/// is what makes core legible to someone implementing against it; nothing but this test stops it
/// drifting back into a tangle one <c>using</c> at a time.
/// <para>
/// A dependency is a <c>using Fortuitous.X;</c> directive, a fully qualified
/// <c>Fortuitous.X.</c> name in code, or a bare reference in code to a type another component
/// declares. Comments and string literals are stripped first, so a doc link may point anywhere —
/// written fully qualified, it costs the file no <c>using</c>, and the <c>using</c> block keeps
/// telling the truth about what the code depends on.
/// </para>
/// </remarks>
public class StructureAuditTests
{
    /// <summary>
    /// Which components each component may depend on. Everything not listed is forbidden.
    /// </summary>
    /// <remarks>
    /// <c>Cards</c> and <c>Randomness</c> sit at the bottom and depend on nothing. <c>Packs</c>
    /// and <c>Collections</c> are described in terms of cards. <c>Opening</c> is the engine: it
    /// is the one component that brings the others together, and nothing depends on it.
    /// </remarks>
    private static readonly Dictionary<string, string[]> AllowedDependencies = new(StringComparer.Ordinal)
    {
        ["Cards"] = Array.Empty<string>(),
        ["Randomness"] = Array.Empty<string>(),
        ["Packs"] = new[] { "Cards" },
        ["Collections"] = new[] { "Cards" },
        ["Opening"] = new[] { "Cards", "Packs", "Collections", "Randomness" },
    };

    /// <summary>
    /// Folders under <c>src/Fortuitous</c> that are not components, each with the reason.
    /// </summary>
    private static readonly Dictionary<string, string> NonComponentFolders = new(StringComparer.Ordinal)
    {
        ["Properties"] =
            "Compiler polyfills for netstandard2.1 (IsExternalInit). Declared in the BCL's own " +
            "namespace, which is the point of a polyfill, so it belongs to no component.",
    };

    /// <summary>
    /// Individual dependencies that break the direction above, each with the reason. Empty.
    /// </summary>
    /// <remarks>
    /// Key: <c>"Folder/File.cs -> Component"</c>. An entry is a recorded decision; the alternative
    /// — moving the type, or inverting the dependency through an interface in the lower component
    /// — is almost always better, and should be tried first.
    /// </remarks>
    private static readonly Dictionary<string, string> Exceptions = new(StringComparer.Ordinal);

    [Fact]
    public void Every_folder_is_a_known_component()
    {
        var unknown = System.IO.Directory.EnumerateDirectories(CoreDirectory())
            .Select(Path.GetFileName)
            .Where(name => name is not ("bin" or "obj" or "generated"))
            .Where(name => !AllowedDependencies.ContainsKey(name!) && !NonComponentFolders.ContainsKey(name!))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        Assert.True(
            unknown.Count == 0,
            "A new folder in core is a new component (ARCHITECTURE §8.1). Add it to " +
            "AllowedDependencies with the components it may use, and give its types the matching " +
            "namespace; or, if it is not a component, add it to NonComponentFolders with the reason.\n" +
            string.Join("\n", unknown.Select(name => $"  {name}/")));
    }

    [Fact]
    public void Every_file_declares_the_namespace_of_its_folder()
    {
        var namespaceDeclaration = new Regex(@"^\s*namespace\s+([\w.]+)", RegexOptions.Multiline);
        var wrong = new List<string>();

        foreach (var (component, file) in ComponentFiles())
        {
            var expected = $"Fortuitous.{component}";
            var declared = namespaceDeclaration.Matches(File.ReadAllText(file)).Select(m => m.Groups[1].Value).ToList();

            if (declared.Count == 0 || declared.Any(ns => !string.Equals(ns, expected, StringComparison.Ordinal)))
            {
                wrong.Add($"  {RelativePath(file)} declares {(declared.Count == 0 ? "no namespace" : string.Join(", ", declared))}, expected {expected}");
            }
        }

        Assert.True(
            wrong.Count == 0,
            "In core, the namespace is the folder (ARCHITECTURE §8.1), so a reader can find a type " +
            "from its namespace and its component from its folder.\n" + string.Join("\n", wrong));
    }

    [Fact]
    public void Components_depend_on_each_other_in_one_direction_only()
    {
        var owners = TypeOwners();
        var offences = new List<string>();

        foreach (var (component, file) in ComponentFiles())
        {
            foreach (var target in DependenciesOf(file, owners))
            {
                if (target == component || AllowedDependencies[component].Contains(target, StringComparer.Ordinal))
                {
                    continue;
                }

                var key = $"{RelativePath(file)} -> {target}";
                if (!Exceptions.ContainsKey(key))
                {
                    offences.Add($"  {key}");
                }
            }
        }

        Assert.True(
            offences.Count == 0,
            "Core's components depend on each other in one direction (ARCHITECTURE §8.1): " +
            "Cards <- Packs <- Opening -> Collections, and Opening -> Randomness. Move the type to " +
            "the component it belongs to, or invert the dependency through an interface in the " +
            "lower component. A doc link may point anywhere — write it fully qualified so it needs " +
            "no using. If the dependency is genuinely right, add it to Exceptions with the reason.\n" +
            string.Join("\n", offences));
    }

    [Fact]
    public void The_exceptions_do_not_outlive_the_code_they_describe()
    {
        var owners = TypeOwners();
        var live = ComponentFiles()
            .SelectMany(entry => DependenciesOf(entry.File, owners).Select(target => $"{RelativePath(entry.File)} -> {target}"))
            .ToHashSet(StringComparer.Ordinal);

        var stale = Exceptions.Keys.Where(key => !live.Contains(key)).OrderBy(key => key, StringComparer.Ordinal).ToList();

        Assert.True(
            stale.Count == 0,
            "An exception for a dependency that no longer exists is permission nobody is using, " +
            "and stale permissions are how an allowlist quietly becomes permission for everything.\n" +
            string.Join("\n", stale.Select(key => $"  {key}")));
    }

    [Fact]
    public void The_audit_sees_a_dependency_in_code_but_not_in_a_comment()
    {
        // The scan is only worth what its detection is worth: prove both halves on known input.
        var owners = new Dictionary<string, string>(StringComparer.Ordinal) { ["PackOpener"] = "Opening" };

        var inCode = DependenciesIn("namespace Fortuitous.Cards { class C { object o = PackOpener.Open; } }", owners);
        var viaUsing = DependenciesIn("using Fortuitous.Opening;\nnamespace Fortuitous.Cards { }", owners);
        var qualified = DependenciesIn("namespace Fortuitous.Cards { class C { object o = Fortuitous.Opening.X.Y; } }", owners);
        var inDocLink = DependenciesIn("/// <see cref=\"Fortuitous.Opening.PackOpener\"/>\nnamespace Fortuitous.Cards { }", owners);
        var inString = DependenciesIn("namespace Fortuitous.Cards { class C { string s = \"PackOpener\"; } }", owners);

        Assert.Equal(new[] { "Opening" }, inCode);
        Assert.Equal(new[] { "Opening" }, viaUsing);
        Assert.Equal(new[] { "Opening" }, qualified);
        Assert.Empty(inDocLink);
        Assert.Empty(inString);
    }

    // ----- scanning ----------------------------------------------------------------------------

    private static readonly Regex UsingDirective = new(@"^\s*using\s+Fortuitous\.(\w+)\s*;", RegexOptions.Multiline | RegexOptions.Compiled);
    private static readonly Regex QualifiedName = new(@"\bFortuitous\.(\w+)\.", RegexOptions.Compiled);
    private static readonly Regex Identifier = new(@"\b[A-Z]\w*\b", RegexOptions.Compiled);
    private static readonly Regex TypeDeclaration = new(
        @"^\s{4}(?:(?:public|internal|static|sealed|abstract|readonly|partial)\s+)*(?:class|struct|interface|enum|record)\s+(\w+)",
        RegexOptions.Multiline | RegexOptions.Compiled);

    private static IEnumerable<string> DependenciesOf(string file, IReadOnlyDictionary<string, string> owners) =>
        DependenciesIn(File.ReadAllText(file), owners);

    private static List<string> DependenciesIn(string source, IReadOnlyDictionary<string, string> owners)
    {
        var code = SelectionPathAuditTests.StripCommentsAndLiterals(source);
        var found = new SortedSet<string>(StringComparer.Ordinal);

        foreach (Match m in UsingDirective.Matches(code))
        {
            found.Add(m.Groups[1].Value);
        }

        foreach (Match m in QualifiedName.Matches(code))
        {
            if (!string.Equals(m.Groups[1].Value, "Tests", StringComparison.Ordinal))
            {
                found.Add(m.Groups[1].Value);
            }
        }

        foreach (Match m in Identifier.Matches(code))
        {
            if (owners.TryGetValue(m.Value, out var owner))
            {
                found.Add(owner);
            }
        }

        // A file's own namespace declaration names its own component, which is not a dependency.
        var own = Regex.Match(code, @"^\s*namespace\s+Fortuitous\.(\w+)", RegexOptions.Multiline);
        if (own.Success)
        {
            found.Remove(own.Groups[1].Value);
        }

        return found.ToList();
    }

    /// <summary>Every top-level type core declares, mapped to the component that declares it.</summary>
    private static Dictionary<string, string> TypeOwners()
    {
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (component, file) in ComponentFiles())
        {
            foreach (Match m in TypeDeclaration.Matches(SelectionPathAuditTests.StripCommentsAndLiterals(File.ReadAllText(file))))
            {
                owners[m.Groups[1].Value] = component;
            }
        }

        return owners;
    }

    private static List<(string Component, string File)> ComponentFiles()
    {
        var files = new List<(string, string)>();

        foreach (var component in AllowedDependencies.Keys.OrderBy(c => c, StringComparer.Ordinal))
        {
            var folder = Path.Combine(CoreDirectory(), component);
            if (!System.IO.Directory.Exists(folder))
            {
                continue;
            }

            foreach (var file in System.IO.Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                files.Add((component, file));
            }
        }

        return files;
    }

    private static string RelativePath(string file) =>
        Path.GetRelativePath(CoreDirectory(), file).Replace(Path.DirectorySeparatorChar, '/');

    private static string CoreDirectory() => RepositoryPath.Of("src", "Fortuitous");
}
