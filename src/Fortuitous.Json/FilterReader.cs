using Fortuitous.Cards;
using Fortuitous.Packs;

namespace Fortuitous.Json
{
    /// <summary>
    /// Reads a <see cref="CardFilterDocument"/> into a <see cref="CardFilter"/>.
    /// </summary>
    /// <remarks>
    /// The order of the keys in the JSON object does not matter. Fields are always applied in the
    /// same order, and a pool follows the catalogue's order.
    /// </remarks>
    internal static class FilterReader
    {
        internal static CardFilter Read(CardFilterDocument document, string path)
        {
            var filter = CardFilter.Any;
            var constrained = false;

            if (document.Sets is { } sets)
            {
                for (var i = 0; i < sets.Count; i++)
                {
                    filter = filter.FromSet(
                        ContentReader.Read(sets[i], text => new SetId(text), $"{path}.sets[{i}]"));
                    constrained = true;
                }
            }

            if (document.Rarities is { } rarities)
            {
                for (var i = 0; i < rarities.Count; i++)
                {
                    filter = filter.Rarity(ContentReader.ReadRarity(rarities[i], $"{path}.rarities[{i}]"));
                    constrained = true;
                }
            }

            if (document.RarityAtLeast is not null)
            {
                filter = filter.RarityAtLeast(ContentReader.ReadRarity(document.RarityAtLeast, $"{path}.rarityAtLeast"));
                constrained = true;
            }

            if (document.RarityBetween is { } range)
            {
                filter = filter.RarityBetween(
                    ContentReader.ReadRarity(range.Minimum, $"{path}.rarityBetween.minimum"),
                    ContentReader.ReadRarity(range.Maximum, $"{path}.rarityBetween.maximum"));

                constrained = true;
            }

            if (document.Variants is { } variants)
            {
                for (var i = 0; i < variants.Count; i++)
                {
                    filter = filter.Variant(ContentReader.ReadVariant(variants[i], $"{path}.variants[{i}]"));
                    constrained = true;
                }
            }

            if (document.WithoutVariant is { } withoutVariant)
            {
                if (!withoutVariant)
                {
                    // "withoutVariant": false reads as "exclude base printings", but it would do
                    // nothing. Refuse it, because leaving the field out already means that.
                    throw new JsonContentException(
                        $"{path}.withoutVariant must be true or absent. It adds base printings to the " +
                        "variant axis; there is no way to exclude them, because a filter that names no " +
                        "variants already matches every printing.");
                }

                filter = filter.WithoutVariant();
                constrained = true;
            }

            if (document.Tags is { } tags)
            {
                for (var i = 0; i < tags.Count; i++)
                {
                    filter = filter.Tagged(ContentReader.ReadTag(tags[i], $"{path}.tags[{i}]"));
                    constrained = true;
                }
            }

            if (!constrained)
            {
                // An empty filter object is more likely to be unfinished than to mean "every
                // printing in every set", so ask the author to name a set.
                throw new JsonContentException(
                    $"{path} declares no constraints, so it matches every printing in every set. If that is " +
                    "intended, scope it to a set explicitly; a pack belongs to a product.");
            }

            return filter;
        }
    }
}
