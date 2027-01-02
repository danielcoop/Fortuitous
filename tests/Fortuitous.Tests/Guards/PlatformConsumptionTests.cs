using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;
using Fortuitous.Tests.Json;

namespace Fortuitous.Tests.Guards;

/// <summary>
/// Checks that Unity and Godot can load the packages (ARCHITECTURE.md §9).
/// </summary>
/// <remarks>
/// The packages a game loads target <c>netstandard2.1</c>, and nothing else in this <c>net10.0</c>
/// suite would notice if they stopped working there.
/// <para>
/// <c>tests/Fortuitous.Consumer.NetStandard21</c> does the compile-time half. It is a
/// <c>netstandard2.1</c> library at <c>LangVersion 8.0</c> that calls the whole public API, and
/// this project references it, so every test run builds it. This file is the runtime half.
/// </para>
/// <para>
/// Neither half runs a game engine, which needs an editor and a device build.
/// <c>docs/PLATFORMS.md</c> records those checks, which are manual.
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
        "Fortuitous.Trading",
    };

    /// <summary>
    /// The packages still target the framework that Unity needs. A move to <c>net8.0</c> would pass
    /// every other test and shut Unity out.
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
    /// <c>System.Text.Json</c>, but nothing else.
    /// </summary>
    /// <remarks>
    /// With one more dependency, an assembly could still say <c>netstandard2.1</c> and fail to load
    /// on a device.
    /// </remarks>
    [Theory]
    [MemberData(nameof(ShippedAssemblies))]
    public void No_shipped_assembly_grows_a_dependency_outside_the_profile(string assemblyName)
    {
        var permitted = new[]
        {
            "netstandard",
            "System.Text.Json",

            // A transitive dependency of System.Text.Json on this profile.
            "System.Text.Encodings.Web",
            "Fortuitous",
            "Fortuitous.Economy",
            "Fortuitous.Json",
            "Fortuitous.Minting",
            "Fortuitous.Scenarios",
            "Fortuitous.Trading",
        };

        var references = Assembly.Load(assemblyName)
            .GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => !permitted.Contains(name, StringComparer.Ordinal))
            .ToList();

        Assert.Empty(references);
    }

    /// <summary>
    /// The <c>netstandard2.1</c> consumer is part of the build.
    /// </summary>
    /// <remarks>
    /// If this type exists, the consumer compiled. The test is here so that removing the project
    /// reference, which would silently drop that check, fails the suite.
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
    /// A new public type fails here until <c>GameIntegration</c> uses it.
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

        var unused = new[] { "Fortuitous", "Fortuitous.Economy", "Fortuitous.Json", "Fortuitous.Minting", "Fortuitous.Scenarios", "Fortuitous.Trading" }
            .SelectMany(name => Assembly.Load(name).GetExportedTypes())
            .Select(type => type.FullName!)
            .Where(name => !used.Contains(name))
            .Order(StringComparer.Ordinal);

        Assert.Empty(unused);
    }

    /// <summary>
    /// Serialization goes entirely through the source-generated context.
    /// </summary>
    /// <remarks>
    /// A failure here would otherwise show only in a device build: IL2CPP and Godot's AOT export
    /// strip the metadata that reflection needs, so reflection works in the editor and throws on a
    /// phone (§9).
    /// <para>
    /// The check runs <b>after a real read</b>, through the public entry point. If a context's
    /// resolver is null, <c>System.Text.Json</c> switches to reflection on first use, so looking at
    /// the options before then proves nothing.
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
            // DefaultJsonTypeInfoResolver is the one that uses reflection. It must not appear
            // anywhere in the chain.
            Assert.IsNotType<DefaultJsonTypeInfoResolver>(resolver);
            Assert.IsAssignableFrom<JsonSerializerContext>(resolver);
        }

        // Makes sure that there was at least one resolver for the loop above to check.
        Assert.NotEmpty(Resolvers(context.Options));

        // People write content documents by hand, and a commented one loads only with both of these
        // settings.
        Assert.Equal(JsonCommentHandling.Skip, context.Options.ReadCommentHandling);
        Assert.True(context.Options.AllowTrailingCommas);
        Assert.True(context.Options.WriteIndented);
    }

    /// <summary>
    /// <c>Fortuitous.Json</c> builds no <c>JsonSerializerOptions</c> of its own.
    /// </summary>
    /// <remarks>
    /// This reads the source, because at runtime a hand-written options object looks the same as
    /// the one the generator writes. Every serializer setting belongs on
    /// <c>[JsonSourceGenerationOptions]</c>, where the generator sets up the resolver itself.
    /// <para>
    /// Comments are removed first, because some of them name the type that is forbidden.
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

        // If this finds nothing, the naming convention changed and the test is checking nothing.
        Assert.NotEmpty(schemaTypes);

        foreach (var type in schemaTypes)
        {
            Assert.True(
                context.GetTypeInfo(type) is not null,
                $"{type.Name} has no source-generated type info and would resolve by reflection, " +
                "which fails under IL2CPP.");
        }
    }

    /// <summary>
    /// Strips line and block comments, so that text about a rule does not trip it.
    /// </summary>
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
