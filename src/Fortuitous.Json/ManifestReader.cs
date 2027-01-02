using System.Text.Json;
using Fortuitous.Cards;

namespace Fortuitous.Json
{
    /// <summary>Turns a manifest document into entries, and says where a mistake in it is.</summary>
    internal static class ManifestReader
    {
        internal static (List<ManifestEntry> Cards, List<ManifestEntry> Retired) Read(string json)
        {
            ManifestDocument? document;

            try
            {
                document = JsonSerializer.Deserialize(json, ContentSerializerContext.Manifest);
            }
            catch (JsonException error)
            {
                throw new JsonContentException($"Manifest document could not be parsed: {error.Message}", error);
            }

            if (document is null)
            {
                throw new JsonContentException("Manifest document was empty or literal null.");
            }

            if (document.SchemaVersion != ContentManifest.SchemaVersion)
            {
                throw new JsonContentException(document.SchemaVersion == 0
                    ? $"Manifest document has no 'schemaVersion'. This build reads version {ContentManifest.SchemaVersion}."
                    : $"Manifest document declares schema version {document.SchemaVersion}, but this build reads version {ContentManifest.SchemaVersion}.");
            }

            // Every id in the document, with where it is, because a merge can leave one in twice.
            var seen = new Dictionary<CardId, string>();
            var cards = ReadEntries(Required(document.Cards, "cards"), "cards", seen);
            var retired = ReadEntries(document.Retired ?? new List<ManifestCardDocument>(), "retired", seen);

            for (var i = 0; i < retired.Count; i++)
            {
                if (retired[i].PreviousIds.Count > 0)
                {
                    throw new JsonContentException($"retired[{i}] has 'previousIds'. Give each retired id an entry of its own.");
                }
            }

            return (cards, retired);
        }

        private static List<ManifestEntry> ReadEntries(
            List<ManifestCardDocument> documents,
            string list,
            Dictionary<CardId, string> seen)
        {
            var entries = new List<ManifestEntry>(documents.Count);

            for (var i = 0; i < documents.Count; i++)
            {
                var path = $"{list}[{i}]";
                var card = Required(documents[i], path);
                var id = ReadId(card.Id, $"{path}.id", seen);
                var previous = card.PreviousIds ?? new List<string>();
                var previousIds = new CardId[previous.Count];

                for (var j = 0; j < previous.Count; j++)
                {
                    previousIds[j] = ReadId(previous[j], $"{path}.previousIds[{j}]", seen);
                }

                var look = new CardLook(
                    At($"{path}.set", () => new SetId(Required(card.Set, $"{path}.set"))),
                    Required(card.Name, $"{path}.name"),
                    card.Variant is null ? (VariantDescriptor?)null : At($"{path}.variant", () => new VariantDescriptor(card.Variant)));

                entries.Add(new ManifestEntry(id, look, previousIds));
            }

            return entries;
        }

        private static CardId ReadId(string? text, string path, Dictionary<CardId, string> seen)
        {
            var id = At(path, () => new CardId(Required(text, path)));

            if (seen.TryGetValue(id, out var first))
            {
                throw new JsonContentException($"{path} is '{id}', which is already at {first}.");
            }

            seen.Add(id, path);
            return id;
        }

        private static T At<T>(string path, Func<T> read)
        {
            try
            {
                return read();
            }
            catch (ArgumentException error)
            {
                throw new JsonContentException($"{path}: {error.Message}", error);
            }
        }

        private static T Required<T>(T? value, string path)
            where T : class => value ?? throw new JsonContentException($"{path} is missing.");
    }
}
