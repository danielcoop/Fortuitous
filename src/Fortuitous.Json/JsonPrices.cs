using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Fortuitous.Economy;
using Fortuitous.Packs;

namespace Fortuitous.Json
{
    /// <summary>Reads a price list from a JSON document of its own.</summary>
    /// <remarks>
    /// Separate from the content document, with its own version, because prices change more often than
    /// cards do: a sale should not mean shipping the card file again.
    /// </remarks>
    public static class JsonPrices
    {
        /// <summary>The schema version of the price documents this build reads.</summary>
        public static int SchemaVersion => 1;

        /// <summary>Reads a price document.</summary>
        /// <param name="json">The document.</param>
        /// <param name="packs">
        /// The packs it may name, such as <see cref="LoadedContent.Packs"/>. One it does not mention has
        /// no price.
        /// </param>
        /// <returns>The price list.</returns>
        /// <exception cref="ArgumentNullException">Either argument is null.</exception>
        /// <exception cref="JsonContentException">
        /// The document cannot be read, names a pack that is not in <paramref name="packs"/>, or breaks
        /// one of <see cref="PriceListBuilder"/>'s rules. The message says where.
        /// </exception>
        public static PriceList Read(string json, IReadOnlyList<PackDefinition> packs)
        {
            if (json is null)
            {
                throw new ArgumentNullException(nameof(json));
            }

            if (packs is null)
            {
                throw new ArgumentNullException(nameof(packs));
            }

            PricesDocument? document;

            try
            {
                document = JsonSerializer.Deserialize(json, ContentSerializerContext.Prices);
            }
            catch (JsonException error)
            {
                throw new JsonContentException($"Price document could not be parsed: {error.Message}", error);
            }

            if (document is null)
            {
                throw new JsonContentException("Price document was empty or literal null.");
            }

            if (document.SchemaVersion != SchemaVersion)
            {
                throw new JsonContentException(document.SchemaVersion == 0
                    ? $"Price document has no 'schemaVersion'. This build reads version {SchemaVersion}."
                    : $"Price document declares schema version {document.SchemaVersion}, but this build reads version {SchemaVersion}.");
            }

            return Build(document, packs);
        }

        private static PriceList Build(PricesDocument document, IReadOnlyList<PackDefinition> packs)
        {
            var builder = new PriceListBuilder();
            var supplies = document.FreePacks ?? new List<FreePacksDocument>();
            var priced = document.Packs ?? new List<PackPricesDocument>();

            for (var i = 0; i < supplies.Count; i++)
            {
                var path = $"freePacks[{i}]";
                var supply = Required(supplies[i], path);
                At(path, () => builder.FreePacks(new FreePackId(Required(supply.Id, $"{path}.id")), ReadRule(supply, path)));
            }

            for (var i = 0; i < priced.Count; i++)
            {
                var path = $"packs[{i}]";
                var entry = Required(priced[i], path);
                var name = Required(entry.Pack, $"{path}.pack");
                var pack = packs.FirstOrDefault(each => string.Equals(each.Name, name, StringComparison.Ordinal))
                    ?? throw new JsonContentException($"{path}.pack names '{name}', which is not one of the packs given.");

                At(path, () => builder.Pack(pack, terms => ReadTerms(entry, terms, path)));
            }

            PriceList? list = null;
            At("packs", () => list = builder.Build());
            return list!;
        }

        private static void ReadTerms(PackPricesDocument entry, PackPriceBuilder terms, string path)
        {
            if (entry.Free is { } free)
            {
                At($"{path}.free", () => terms.Free(new FreePackId(free)));
            }

            var prices = entry.Prices ?? new List<PriceDocument>();
            var bundles = entry.Bundles ?? new List<BundleDocument>();

            for (var i = 0; i < prices.Count; i++)
            {
                var at = $"{path}.prices[{i}]";
                var price = Required(prices[i], at);
                At(at, () => terms.Price(
                    new CurrencyId(Required(price.Currency, $"{at}.currency")),
                    Required(price.Amount, $"{at}.amount")));
            }

            for (var i = 0; i < bundles.Count; i++)
            {
                var at = $"{path}.bundles[{i}]";
                var bundle = Required(bundles[i], at);
                At(at, () => terms.Bundle(
                    Required(bundle.Packs, $"{at}.packs"),
                    new CurrencyId(Required(bundle.Currency, $"{at}.currency")),
                    Required(bundle.Amount, $"{at}.amount")));
            }
        }

        private static FreePackRule ReadRule(FreePacksDocument supply, string path)
        {
            if (supply.EveryMinutes is { } minutes && supply.HoldUpTo is { } limit && supply.Daily is null && supply.ResetsAtUtc is null)
            {
                return FreePackRule.Every(new TimeSpan(minutes * TimeSpan.TicksPerMinute), limit);
            }

            if (supply.Daily is { } count && supply.EveryMinutes is null && supply.HoldUpTo is null)
            {
                return FreePackRule.Daily(count, ReadTime(supply.ResetsAtUtc, $"{path}.resetsAtUtc"));
            }

            throw new JsonContentException(
                $"{path} must have either 'everyMinutes' and 'holdUpTo', or 'daily' with an optional 'resetsAtUtc'.");
        }

        private static TimeSpan ReadTime(string? text, string path)
        {
            if (text is null)
            {
                return TimeSpan.Zero;
            }

            return TimeSpan.TryParseExact(text, @"hh\:mm", CultureInfo.InvariantCulture, out var time)
                ? time
                : throw new JsonContentException($"{path} is '{text}'. Write a time of day as hours and minutes, such as '04:00'.");
        }

        /// <summary>Says where in the document a rule was broken. The rules themselves are Economy's.</summary>
        private static void At(string path, Action read)
        {
            try
            {
                read();
            }
            catch (Exception error) when (error is ArgumentException || error is InvalidOperationException)
            {
                throw new JsonContentException($"{path}: {error.Message}", error);
            }
        }

        private static T Required<T>(T? value, string path)
            where T : class => value ?? throw new JsonContentException($"{path} is missing.");

        private static T Required<T>(T? value, string path)
            where T : struct => value ?? throw new JsonContentException($"{path} is missing.");
    }
}
