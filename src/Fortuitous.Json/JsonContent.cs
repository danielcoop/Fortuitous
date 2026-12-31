using System;
using System.Collections.Generic;
using System.Text.Json;
using Fortuitous.Cards;
using Fortuitous.Packs;

namespace Fortuitous.Json
{
    /// <summary>
    /// Reads and writes Fortuitous content documents.
    /// </summary>
    /// <remarks>
    /// This package owns the JSON schema and its versions, so core needs no serialization
    /// dependency (ARCHITECTURE.md §8). The rules about content stay in core.
    /// <para>
    /// Serialization is <b>source-generated</b>. Unity's IL2CPP and other AOT compilers strip the
    /// metadata that reflection needs, so a loader that used reflection would work in the editor
    /// and fail on a device (§9).
    /// </para>
    /// </remarks>
    public static class JsonContent
    {
        /// <summary>The schema version this build writes, and the newest one it reads.</summary>
        /// <remarks>
        /// Older versions are still read. Version 2 added nested upgrade tiers and version 3 added
        /// a card's print run. Both are optional, so an older document means what it always did.
        /// <see cref="Write(LoadedContent)"/> always writes this version.
        /// </remarks>
        public static int SchemaVersion => ContentReader.CurrentSchemaVersion;

        /// <summary>
        /// Reads a document into a validated catalogue and its packs.
        /// </summary>
        /// <exception cref="JsonContentException"> The document is not a valid Fortuitous document:
        /// unparseable, an unknown schema version, a missing required field, or a reference to
        /// something it does not define. </exception>
        /// <exception cref="CatalogueValidationException"> The document was read, but its content
        /// breaks a rule, such as a duplicate id. Content written in C# is held to the same rules.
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
        /// Every pool is written as explicit entries, because a built pool does not remember the
        /// filter or odds it came from. The document opens the same packs for every seed, but may
        /// not look like the one you loaded.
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
