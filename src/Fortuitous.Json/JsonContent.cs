using System;
using System.Collections.Generic;
using System.Text.Json;
using Fortuitous.Cards;
using Fortuitous.Packs;

namespace Fortuitous.Json
{
    /// <summary>
    /// Reads and writes Fortuitous content documents (ROADMAP M4).
    /// </summary>
    /// <remarks>
    /// Core takes no serialization dependency: the domain types are attribute-free and this
    /// package owns the schema and its versioning (ARCHITECTURE.md §8). That separation is what
    /// lets the document format change without touching the model, and it is why every rule
    /// about *content* still lives in the model rather than being reimplemented here.
    /// <para>
    /// Serialization is <b>source-generated</b>, with no reflection path, because Unity's IL2CPP
    /// and other AOT toolchains strip the metadata reflection needs — a reflection-based loader
    /// would work in the editor and fail on device (§9).
    /// </para>
    /// </remarks>
    public static class JsonContent
    {
        /// <summary>The schema version this build writes, and the newest one it reads.</summary>
        /// <remarks>
        /// Older versions are still read: version 2 added a nested upgrade tier and version 3 a
        /// card's print run, both optional, and neither changed the meaning of anything, so an older
        /// document says exactly what it always said. Writing always emits this version, because writing normalises and the
        /// declared version describes the document produced rather than the one it came from.
        /// </remarks>
        public static int SchemaVersion => ContentReader.CurrentSchemaVersion;

        /// <summary>
        /// Reads a document into a validated catalogue and its packs.
        /// </summary>
        /// <exception cref="JsonContentException">
        /// The document is not a valid Fortuitous document: unparseable, an unknown schema
        /// version, a missing required field, or a reference to something it does not define.
        /// </exception>
        /// <exception cref="CatalogueValidationException">
        /// The document parsed, and the content violates a domain invariant — a duplicate id, an
        /// alias collision. Raised by the same code that raises it for code-first content.
        /// </exception>
        public static LoadedContent Read(string json)
        {
            if (json is null)
            {
                throw new ArgumentNullException(nameof(json));
            }

            ContentDocument? document;

            try
            {
                // Named JsonTypeInfo, never an options object: see ContentSerializerContext.
                document = JsonSerializer.Deserialize(json, ContentSerializerContext.Document);
            }
            catch (JsonException error)
            {
                throw new JsonContentException(
                    $"Content document could not be parsed: {error.Message}",
                    error);
            }

            if (document is null)
            {
                throw new JsonContentException("Content document was empty or literal null.");
            }

            return ContentReader.Read(document);
        }

        /// <summary>Writes a catalogue and its packs as a document.</summary>
        /// <remarks>
        /// The output is <b>normalised</b>: pools are written as explicit entries, because a
        /// built pool no longer knows whether a filter or a set of odds produced it. The weights
        /// are exactly those the authored form produced, so the normalised document opens
        /// identically for every seed — round-tripping preserves behaviour, not authoring shape.
        /// </remarks>
        public static string Write(Catalogue catalogue, IReadOnlyList<PackDefinition>? packs = null)
        {
            if (catalogue is null)
            {
                throw new ArgumentNullException(nameof(catalogue));
            }

            var document = ContentWriter.Write(catalogue, packs ?? Array.Empty<PackDefinition>());

            return JsonSerializer.Serialize(document, ContentSerializerContext.Document);
        }

        /// <summary>Writes previously loaded content back out.</summary>
        public static string Write(LoadedContent content)
        {
            if (content is null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            return Write(content.Catalogue, content.Packs);
        }
    }
}
