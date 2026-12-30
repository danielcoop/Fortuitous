using System.Collections.Generic;

namespace Fortuitous.Generators
{
    /// <summary>
    /// Collects every name a content document declares, by kind.
    /// </summary>
    /// <remarks>
    /// Reads names and validates nothing. Whether the document is good content is the loader's
    /// question, and answering it here too would be a second copy of the rules; a missing field is
    /// simply a name that is not there.
    /// <para>
    /// One loader rule is unavoidably repeated: a generated variant's id is its base id plus
    /// <c>idSuffix</c>, or <c>-variant</c> when none is given. The test suite holds the two
    /// together by checking generated constants against the loaded catalogue.
    /// </para>
    /// </remarks>
    internal sealed class ContentNames
    {
        private readonly ConstantGroup _sets = Typed("Sets", "Cards.SetId");
        private readonly ConstantGroup _cards = Typed("Cards", "Cards.CardId");
        private readonly ConstantGroup _rarities = Typed("Rarities", "Cards.Rarity");
        private readonly ConstantGroup _variants = Typed("Variants", "Cards.VariantDescriptor");
        private readonly ConstantGroup _tags = Typed("Tags", "Cards.Tag");
        private readonly ConstantGroup _pityCounters = Typed("PityCounters", "Packs.PityCounterKey");
        private readonly ConstantGroup _packs = new ConstantGroup("Packs", "string");

        private ContentNames()
        {
        }

        internal IReadOnlyList<ConstantGroup> Groups =>
            new[] { _sets, _cards, _rarities, _variants, _tags, _pityCounters, _packs };

        internal static ContentNames From(object? document)
        {
            var names = new ContentNames();

            // The ladder first, so rarities read in ladder order with side tiers after them.
            foreach (var tier in Strings(document, "rarityLadder"))
            {
                names._rarities.Add(tier, tier);
            }

            foreach (var set in Items(document, "sets"))
            {
                var id = Text(set, "id");
                names._sets.Add(id, Text(set, "name") ?? id ?? string.Empty);

                foreach (var card in Items(set, "cards"))
                {
                    names.AddCard(card);
                }
            }

            foreach (var pack in Items(document, "packs"))
            {
                var name = Text(pack, "name");
                names._packs.Add(name, name ?? string.Empty);

                foreach (var slot in Items(pack, "slots"))
                {
                    for (var tier = Property(slot, "upgrade"); tier is not null; tier = Property(tier, "upgrade"))
                    {
                        var key = Text(Property(tier, "pity"), "counterKey");
                        names._pityCounters.Add(key, key ?? string.Empty);
                    }
                }
            }

            return names;
        }

        private static ConstantGroup Typed(string className, string type) =>
            new ConstantGroup(className, "global::Fortuitous." + type);

        private void AddCard(object? card)
        {
            var id = Text(card, "id");
            var name = Text(card, "name") ?? id ?? string.Empty;

            AddPrinting(card, id, name, Text(card, "variant"));

            if (string.IsNullOrEmpty(id))
            {
                return;
            }

            foreach (var variant in Items(card, "variants"))
            {
                var descriptor = Text(variant, "variant");

                if (!string.IsNullOrEmpty(descriptor))
                {
                    AddPrinting(
                        variant,
                        id + (Text(variant, "idSuffix") ?? "-" + descriptor),
                        Text(variant, "name") ?? name,
                        descriptor);
                }
            }
        }

        private void AddPrinting(object? source, string? id, string name, string? variant)
        {
            _cards.Add(id, variant is null ? name : $"{name}, {variant}");
            _variants.Add(variant, variant ?? string.Empty);

            var rarity = Text(source, "rarity");
            _rarities.Add(rarity, rarity ?? string.Empty);

            foreach (var tag in Strings(source, "tags"))
            {
                _tags.Add(tag, tag);
            }
        }

        private static object? Property(object? node, string name) =>
            node is Dictionary<string, object?> properties && properties.TryGetValue(name, out var value) ? value : null;

        private static string? Text(object? node, string name) => Property(node, name) as string;

        private static IReadOnlyList<object?> Items(object? node, string name) =>
            Property(node, name) as List<object?> ?? new List<object?>();

        private static IEnumerable<string> Strings(object? node, string name)
        {
            foreach (var item in Items(node, name))
            {
                if (item is string text)
                {
                    yield return text;
                }
            }
        }
    }
}
