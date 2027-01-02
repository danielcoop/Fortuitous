using System.Text.Json.Serialization;

namespace Fortuitous.Json
{
    /// <summary>
    /// The root of a manifest document. Internal and unvalidated, for the reasons in
    /// <see cref="ContentDocument"/>.
    /// </summary>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class ManifestDocument
    {
        public int SchemaVersion { get; set; }

        public List<ManifestCardDocument>? Cards { get; set; }

        /// <summary>Ids that find no card any more, with the card each one meant.</summary>
        public List<ManifestCardDocument>? Retired { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class ManifestCardDocument
    {
        public string? Id { get; set; }

        public string? Set { get; set; }

        public string? Name { get; set; }

        public string? Variant { get; set; }

        /// <summary>Not allowed on a retired id.</summary>
        public List<string>? PreviousIds { get; set; }
    }
}
