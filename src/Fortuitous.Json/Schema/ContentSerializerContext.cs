using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Fortuitous.Json
{
    /// <summary>
    /// The source-generated serializer context for <see cref="ContentDocument"/>.
    /// </summary>
    /// <remarks>
    /// <b>Source generation is a v1 design constraint, not an optimisation</b> (ARCHITECTURE.md
    /// §9). Unity's IL2CPP and other AOT toolchains strip the metadata that reflection-based
    /// serialization depends on, so a reflection path would work in the editor and fail on
    /// device — the worst possible place to discover it.
    /// <para>
    /// This is why <c>LangVersion</c> must stay at 9 or above. A <c>netstandard2.1</c> project
    /// defaults to C# 8, under which this generator fails with <c>SYSLIB1221</c> and the whole
    /// package silently falls back to nothing usable.
    /// </para>
    /// <para>
    /// <b>Every serializer setting lives on the attribute, and callers use
    /// <see cref="ContentDocument"/>'s generated <c>JsonTypeInfo</c> directly.</b> The obvious
    /// alternative — hand-built <c>JsonSerializerOptions</c> carrying
    /// <c>TypeInfoResolver = Default</c> — is what this file used to do, and it did not work: a
    /// static initializer in this class reading this class's own generated <c>Default</c> reads
    /// it before the generator's lazy initialization has run, so the resolver was assigned
    /// <c>null</c>. <c>System.Text.Json</c> then substitutes the reflection-based
    /// <c>DefaultJsonTypeInfoResolver</c> on first use, and everything works — in the editor, on
    /// a desktop test run, everywhere except the AOT build this whole design exists to serve.
    /// Naming a <c>JsonTypeInfo</c> at the call site cannot fail that way, because there is no
    /// resolver left to lose. <c>PlatformConsumptionTests</c> guards it.
    /// </para>
    /// </remarks>
    [JsonSourceGenerationOptions(
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,

        // Content documents are hand-authored and reviewed, so a comment explaining why a card
        // is weighted oddly is worth more than strictness about JSON's dislike of them. Both
        // settings only affect reading; writing never emits either.
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true)]
    [JsonSerializable(typeof(ContentDocument))]
    [JsonSerializable(typeof(PricesDocument))]
    internal sealed partial class ContentSerializerContext : JsonSerializerContext
    {
        /// <summary>
        /// The generated contract for a whole document — the only entry point reading and
        /// writing use.
        /// </summary>
        /// <remarks>
        /// Indirected through a property rather than spelled out at each call site so that the
        /// AOT-safe path is the short one, and a future caller reaching for
        /// <c>JsonSerializer.Deserialize(json, typeof(ContentDocument), someOptions)</c> looks
        /// like the deviation it would be.
        /// </remarks>
        internal static JsonTypeInfo<ContentDocument> Document => Default.ContentDocument;

        /// <summary>The generated contract for a price document, used as <see cref="Document"/> is.</summary>
        internal static JsonTypeInfo<PricesDocument> Prices => Default.PricesDocument;
    }
}
