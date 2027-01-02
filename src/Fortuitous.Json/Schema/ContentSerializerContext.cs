using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Fortuitous.Json
{
    /// <summary>
    /// The source-generated serializer context for <see cref="ContentDocument"/>.
    /// </summary>
    /// <remarks>
    /// <b>Never replace this with reflection</b> (ARCHITECTURE.md §9). Unity's IL2CPP and other AOT
    /// compilers strip the metadata that reflection needs, so it would work in the editor and fail
    /// on a device.
    /// <para>
    /// <c>LangVersion</c> must stay at 9 or above. A <c>netstandard2.1</c> project defaults to C#
    /// 8, with which this generator fails (<c>SYSLIB1221</c>).
    /// </para>
    /// <para>
    /// <b>Put every serializer setting on the attribute, and call the generated <c>JsonTypeInfo</c>
    /// directly.</b> Never build a <c>JsonSerializerOptions</c> with <c>TypeInfoResolver =
    /// Default</c>. A static initializer in this class reads <c>Default</c> before the generator
    /// has set it, so the resolver is <c>null</c>, and <c>System.Text.Json</c> then uses
    /// reflection. Every desktop test still passes, and the AOT build fails.
    /// <c>PlatformConsumptionTests</c> guards against this.
    /// </para>
    /// </remarks>
    [JsonSourceGenerationOptions(
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,

        // People write these documents by hand, so comments and trailing commas are allowed. These
        // two settings only affect reading.
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true)]
    [JsonSerializable(typeof(ContentDocument))]
    [JsonSerializable(typeof(PricesDocument))]
    [JsonSerializable(typeof(ManifestDocument))]
    internal sealed partial class ContentSerializerContext : JsonSerializerContext
    {
        /// <summary>
        /// The generated contract for a whole document. All reading and writing goes through it.
        /// </summary>
        /// <remarks>
        /// A property, so that the AOT-safe way is also the shortest one to write.
        /// </remarks>
        internal static JsonTypeInfo<ContentDocument> Document => Default.ContentDocument;

        /// <summary>The generated contract for a price document, used as <see cref="Document"/> is.</summary>
        internal static JsonTypeInfo<PricesDocument> Prices => Default.PricesDocument;

        /// <summary>The generated contract for a manifest document, used as <see cref="Document"/> is.</summary>
        internal static JsonTypeInfo<ManifestDocument> Manifest => Default.ManifestDocument;
    }
}
