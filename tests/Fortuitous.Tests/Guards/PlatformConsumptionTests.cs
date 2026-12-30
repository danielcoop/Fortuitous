using Fortuitous.Tests.Json;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Fortuitous.Tests.Guards;

/// <summary>
/// Guards the platform commitment that shaped the whole library: Unity and Godot must be able
/// to consume it (ARCHITECTURE.md §9).
/// </summary>
/// <remarks>
/// Core targets <c>netstandard2.1</c> instead of <c>net10.0</c>, and pays for it — no
/// <c>Guid.CreateVersion7()</c>, no <c>Random.Shared</c>, no generic math, no modern BCL
/// performance work. That price only buys something if the assemblies actually stay consumable,
/// and nothing in a <c>net10.0</c> test suite notices when they stop.
/// <para>
/// The compile-time half of this lives in <c>tests/Fortuitous.Consumer.NetStandard21</c>, a
/// <c>netstandard2.1</c> library at <c>LangVersion 8.0</c> that calls the whole public API. The
/// test project references it, so it is built on every test run rather than only when somebody
/// remembers. This file is the runtime half.
/// </para>
/// <para>
/// Neither half runs the actual game engines — those need licensed editors and device builds.
/// What can be checked here is every precondition they impose; <c>docs/PLATFORMS.md</c> records
/// the manual verification that cannot be.
/// </para>
/// </remarks>
public class PlatformConsumptionTests
{
    public static TheoryData<string> ShippedAssemblies => new()
    {
        "Fortuitous",
        "Fortuitous.Economy",
        "Fortuitous.Json",
        "Fortuitous.Minting",
        "Fortuitous.Scenarios",
    };

    /// <summary>
    /// The floor, asserted rather than assumed. Unity 6's CoreCLR work is still landing, and a
    /// retarget to <c>net8.0</c> would look harmless in CI while excluding the primary audience.
    /// </summary>
    [Theory]
    [MemberData(nameof(ShippedAssemblies))]
    public void Every_shipped_assembly_targets_netstandard21(string assemblyName)
    {
        var framework = Assembly.Load(assemblyName)
            .GetCustomAttribute<TargetFrameworkAttribute>()!
            .FrameworkName;

        Assert.Equal(".NETStandard,Version=v2.1", framework);
    }

    /// <summary>
    /// A shipped assembly may reference the .NET Standard facade, its own siblings, and
    /// <c>System.Text.Json</c> — nothing else.
    /// </summary>
    /// <remarks>
    /// A dependency picked up by accident is how a package stops being consumable without
    /// anybody changing its target framework: the assembly still says <c>netstandard2.1</c>, and
    /// it fails to load on the device.
    /// </remarks>
    [Theory]
    [MemberData(nameof(ShippedAssemblies))]
    public void No_shipped_assembly_grows_a_dependency_outside_the_profile(string assemblyName)
    {
        var permitted = new[]
        {
            "netstandard",
            "System.Text.Json",

            // A transitive dependency of System.Text.Json on this profile, not one of ours.
            "System.Text.Encodings.Web",
            "Fortuitous",
            "Fortuitous.Economy",
            "Fortuitous.Json",
            "Fortuitous.Minting",
            "Fortuitous.Scenarios",
        };

        var references = Assembly.Load(assemblyName)
            .GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => !permitted.Contains(name, StringComparer.Ordinal))
            .ToList();

        Assert.Empty(references);
    }

    /// <summary>
    /// The compile-time smoke test is wired into the build, not merely present in the tree.
    /// </summary>
    /// <remarks>
    /// Nearly circular by design: that this type resolves at all means the
    /// <c>netstandard2.1</c> consumer compiled, which is the assertion that project makes. What
    /// this adds is that removing the project reference — the one change that would silently
    /// retire the check — fails the suite instead of passing quietly.
    /// </remarks>
    [Fact]
    public void The_netstandard21_consumer_is_built_alongside_the_tests()
    {
        var consumer = typeof(Consumer.GameIntegration).Assembly;
        var framework = consumer.GetCustomAttribute<TargetFrameworkAttribute>()!.FrameworkName;

        Assert.Equal(".NETStandard,Version=v2.1", framework);
    }

    /// <summary>
    /// The consumer uses every public type, so "compiles against the whole public API" stays true.
    /// </summary>
    /// <remarks>
    /// It reached 22 of 50 types when somebody first counted, while CONTRIBUTING claimed all of
    /// them. A new public type fails here until <c>GameIntegration</c> uses it.
    /// </remarks>
    [Fact]
    public void The_netstandard21_consumer_uses_every_public_type()
    {
        using var file = File.OpenRead(typeof(Consumer.GameIntegration).Assembly.Location);
        using var image = new PEReader(file);
        var metadata = image.GetMetadataReader();

        var used = metadata.TypeReferences
            .Select(handle => metadata.GetTypeReference(handle))
            .Select(type => $"{metadata.GetString(type.Namespace)}.{metadata.GetString(type.Name)}")
            .ToHashSet(StringComparer.Ordinal);

        var unused = new[] { "Fortuitous", "Fortuitous.Economy", "Fortuitous.Json", "Fortuitous.Minting", "Fortuitous.Scenarios" }
            .SelectMany(name => Assembly.Load(name).GetExportedTypes())
            .Select(type => type.FullName!)
            .Where(name => !used.Contains(name))
            .Order(StringComparer.Ordinal);

        Assert.Empty(unused);
    }

    /// <summary>
    /// Serialization resolves entirely through the source-generated context.
    /// </summary>
    /// <remarks>
    /// This is the one §9 requirement whose failure is invisible until a device build: IL2CPP
    /// and Godot's AOT export strip the metadata reflection-based serialization needs, so a
    /// reflection fallback works in the editor and throws on the phone. M4 verified this by
    /// inspection; inspection is a fact about the day it happened, and by M6 it had stopped
    /// being true — <c>TypeInfoResolver = Default</c> in a static initializer read the
    /// generator's own lazy <c>Default</c> before it existed, so the resolver was null and
    /// <c>System.Text.Json</c> quietly substituted the reflection one. Every test passed.
    /// <para>
    /// So the check is made <b>after real work</b>, through the public entry point, against the
    /// resolver the serializer actually settled on. Inspecting a configured options object
    /// proves nothing: the substitution happens on first use, not at configuration.
    /// </para>
    /// </remarks>
    [Fact]
    public void Json_serialization_never_falls_back_to_reflection()
    {
        var loaded = Fortuitous.Json.JsonContent.Read(JsonContentSamples.GoldenEquivalent);
        Fortuitous.Json.JsonContent.Write(loaded);

        var contextType = typeof(Fortuitous.Json.JsonContent).Assembly
            .GetType("Fortuitous.Json.ContentSerializerContext")!;

        var context = (JsonSerializerContext)contextType
            .GetProperty("Default", BindingFlags.Public | BindingFlags.Static)!
            .GetValue(null)!;

        foreach (var resolver in Resolvers(context.Options))
        {
            // DefaultJsonTypeInfoResolver is the reflection-based one. Its presence anywhere in
            // the chain — alone or combined — is the failure this test exists for.
            Assert.IsNotType<DefaultJsonTypeInfoResolver>(resolver);
            Assert.IsAssignableFrom<JsonSerializerContext>(resolver);
        }

        // A generated context resolves itself. An empty chain would mean the serializer had
        // nowhere to look, which cannot be true given the read above succeeded — so this
        // guards against the assertion loop above being vacuous.
        Assert.NotEmpty(Resolvers(context.Options));

        // The settings the loader depends on must survive the move onto the attribute: content
        // documents are hand-authored, and both of these are why a commented one loads.
        Assert.Equal(JsonCommentHandling.Skip, context.Options.ReadCommentHandling);
        Assert.True(context.Options.AllowTrailingCommas);
        Assert.True(context.Options.WriteIndented);
    }

    /// <summary>
    /// <c>Fortuitous.Json</c> builds no <c>JsonSerializerOptions</c> of its own.
    /// </summary>
    /// <remarks>
    /// A source audit rather than a reflection check, because the reflective view cannot tell a
    /// hand-written options object from the template the generator emits for its own use — and
    /// it was the hand-written one that broke. Every serializer setting belongs on
    /// <c>[JsonSourceGenerationOptions]</c>, where the generator wires the resolver itself and
    /// no initialization order exists to get wrong.
    /// <para>
    /// The same posture as <see cref="SelectionPathAuditTests"/>: a rule that would otherwise be
    /// remembered is read off the source on every build. Comments are stripped first, since this
    /// file's own explanation names the thing it forbids.
    /// </para>
    /// </remarks>
    [Fact]
    public void The_json_package_declares_its_serializer_settings_on_the_attribute()
    {
        var offenders = new List<string>();
        var scanned = 0;

        foreach (var file in System.IO.Directory.EnumerateFiles(JsonDirectory(), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }

            scanned++;

            if (WithoutComments(File.ReadAllText(file)).Contains("new JsonSerializerOptions", StringComparison.Ordinal))
            {
                offenders.Add(Path.GetFileName(file));
            }
        }

        Assert.True(scanned > 5, $"Expected to scan src/Fortuitous.Json; found {scanned} files.");

        Assert.True(
            offenders.Count == 0,
            "These files build their own JsonSerializerOptions: " + string.Join(", ", offenders) +
            ". An options object assigned TypeInfoResolver from a static initializer silently " +
            "gets null, and System.Text.Json substitutes the reflection resolver on first use — " +
            "which works everywhere except the AOT build the package exists to support. Put the " +
            "settings on [JsonSourceGenerationOptions] instead.");
    }

    /// <summary>
    /// Every schema type has generated type info, so none falls through to reflection.
    /// </summary>
    [Fact]
    public void Every_schema_type_has_a_generated_type_info()
    {
        var assembly = typeof(Fortuitous.Json.JsonContent).Assembly;
        var context = (JsonSerializerContext)assembly
            .GetType("Fortuitous.Json.ContentSerializerContext")!
            .GetProperty("Default", BindingFlags.Public | BindingFlags.Static)!
            .GetValue(null)!;

        var schemaTypes = assembly.GetTypes()
            .Where(type => type.Namespace == "Fortuitous.Json"
                && type.Name.EndsWith("Document", StringComparison.Ordinal))
            .ToList();

        // If this ever finds nothing, the naming convention moved and the test stopped testing.
        Assert.NotEmpty(schemaTypes);

        foreach (var type in schemaTypes)
        {
            Assert.True(
                context.GetTypeInfo(type) is not null,
                $"{type.Name} has no source-generated type info and would resolve by reflection, " +
                "which fails under IL2CPP.");
        }
    }

    /// <summary>Strips line and block comments, so prose about a rule is not mistaken for it.</summary>
    private static string WithoutComments(string source)
    {
        var stripped = Regex.Replace(source, @"/\*.*?\*/", " ", RegexOptions.Singleline);

        return Regex.Replace(stripped, @"//[^
]*", " ");
    }

    private static string JsonDirectory() => RepositoryPath.Of("src", "Fortuitous.Json");

    private static IReadOnlyList<IJsonTypeInfoResolver> Resolvers(JsonSerializerOptions options) =>
        options.TypeInfoResolverChain.Count > 0
            ? options.TypeInfoResolverChain.ToArray()
            : options.TypeInfoResolver is { } single
                ? new[] { single }
                : Array.Empty<IJsonTypeInfoResolver>();
}
