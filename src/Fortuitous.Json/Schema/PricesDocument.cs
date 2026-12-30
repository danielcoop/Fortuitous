using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Fortuitous.Json
{
    /// <summary>
    /// The root of a price document. Internal and deliberately plain, for the reasons in
    /// <see cref="ContentDocument"/>.
    /// </summary>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class PricesDocument
    {
        public int SchemaVersion { get; set; }

        public List<FreePacksDocument>? FreePacks { get; set; }

        public List<PackPricesDocument>? Packs { get; set; }
    }

    /// <summary>One supply: <c>everyMinutes</c> with <c>holdUpTo</c>, or <c>daily</c>.</summary>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class FreePacksDocument
    {
        public string? Id { get; set; }

        /// <summary>A number, because .NET reads the text "36:00:00" as 36 days.</summary>
        public int? EveryMinutes { get; set; }

        public uint? HoldUpTo { get; set; }

        public uint? Daily { get; set; }

        /// <summary>A time of day such as <c>04:00</c>.</summary>
        public string? ResetsAtUtc { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class PackPricesDocument
    {
        public string? Pack { get; set; }

        public string? Free { get; set; }

        public List<PriceDocument>? Prices { get; set; }

        public List<BundleDocument>? Bundles { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class PriceDocument
    {
        public string? Currency { get; set; }

        public long? Amount { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class BundleDocument
    {
        public uint? Packs { get; set; }

        public string? Currency { get; set; }

        public long? Amount { get; set; }
    }
}
