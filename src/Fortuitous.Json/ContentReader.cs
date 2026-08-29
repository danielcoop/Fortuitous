using System;
using System.Collections.Generic;

namespace Fortuitous.Json
{
    /// <summary>
    /// Turns a parsed <see cref="ContentDocument"/> into a catalogue and its packs.
    /// </summary>
    /// <remarks>
    /// Applies the §7.1 policy at the <i>document</i> level — missing fields, unknown
    /// references, contradictory pool authoring — and then hands the content to the ordinary
    /// builders, so every domain invariant is enforced by the same code that enforces it for
    /// content authored in C#. There is no second implementation of the rules to drift.
    /// <para>
    /// Document order is preserved everywhere. Sets, cards, pool entries and slots all feed
    /// selection through authoring order (§5.3), so a reader that sorted anything for tidiness
    /// would silently change every opening.
    /// </para>
    /// </remarks>
    internal static class ContentReader
    {
        /// <summary>The only schema version this build understands.</summary>
        internal const int SupportedSchemaVersion = 1;

        internal static LoadedContent Read(ContentDocument document)
        {
            CheckVersion(document);

            var catalogue = BuildCatalogue(document);
            var packs = BuildPacks(document, catalogue);

            return new LoadedContent(catalogue, packs);
        }

        private static void CheckVersion(ContentDocument document)
        {
            if (document.SchemaVersion == 0)
            {
                throw new JsonContentException(
                    "Document has no 'schemaVersion'. Every content document must declare one, so that a " +
                    $"document outlives the code that wrote it. This build reads version {SupportedSchemaVersion}.");
            }

            if (document.SchemaVersion != SupportedSchemaVersion)
            {
                throw new JsonContentException(
                    $"Document declares schema version {document.SchemaVersion}, but this build reads version " +
                    $"{SupportedSchemaVersion}. " +
                    (document.SchemaVersion > SupportedSchemaVersion
                        ? "It was written by a newer version of Fortuitous. Upgrade rather than guessing at fields " +
                          "this build does not know about."
                        : "Older versions are refused rather than migrated silently; no migration path exists yet " +
                          "because no earlier version was ever published."));
            }
        }

        private static Catalogue BuildCatalogue(ContentDocument document)
        {
            var builder = new CatalogueBuilder();

            if (document.RarityLadder is { } ladder)
            {
                for (var i = 0; i < ladder.Count; i++)
                {
                    Require(ladder[i], $"rarityLadder[{i}]");
                }

                builder.WithRarityLadder(ladder.ToArray());
            }

            var sets = document.Sets ?? new List<SetDocument>();

            for (var i = 0; i < sets.Count; i++)
            {
                var set = sets[i];
                var path = $"sets[{i}]";

                var id = Require(set.Id, $"{path}.id");
                var name = Require(set.Name, $"{path}.name");
                var cards = set.Cards ?? new List<CardDocument>();

                if (cards.Count == 0)
                {
                    throw new JsonContentException($"{path} ('{id}') declares no cards.");
                }

                builder.AddSet(id, name, s => AddCards(s, cards, path));
            }

            // Domain invariants — duplicate ids, alias collisions, broken links — are the
            // catalogue's own job (§7.1). Letting CatalogueValidationException through keeps
            // JSON-authored content held to exactly the same standard as code-first content.
            return builder.Build();
        }

        private static void AddCards(SetBuilder set, List<CardDocument> cards, string setPath)
        {
            for (var i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                var path = $"{setPath}.cards[{i}]";

                var id = Require(card.Id, $"{path}.id");
                var name = Require(card.Name, $"{path}.name");
                var rarity = Require(card.Rarity, $"{path}.rarity");

                set.AddCard(
                    id,
                    name,
                    rarity,
                    card.Variant,
                    card.AbstractCard,
                    card.Tags,
                    card.PreviousIds);

                AddVariants(set, card, id, name, rarity, path);
            }
        }

        /// <summary>
        /// Expands a card's declared variants into separate printings (ARCHITECTURE.md §2.2).
        /// </summary>
        /// <remarks>
        /// Generated printings follow their base card immediately, so document order still
        /// determines pool order and a card's variants sit next to it in every pool they share.
        /// <para>
        /// Variants inherit name, rarity, tags and abstract card, and never inherit
        /// <c>previousIds</c>: an alias identifies one printing, so copying them would have two
        /// printings claim the same retired id — the alias collision §3.4 treats as the failure
        /// that silently corrupts persisted collections.
        /// </para>
        /// </remarks>
        private static void AddVariants(
            SetBuilder set,
            CardDocument card,
            string baseId,
            string baseName,
            string baseRarity,
            string path)
        {
            if (card.Variants is not { } variants)
            {
                return;
            }

            for (var i = 0; i < variants.Count; i++)
            {
                var variant = variants[i];
                var variantPath = $"{path}.variants[{i}]";
                var descriptor = Require(variant.Variant, $"{variantPath}.variant");

                if (card.Variant is not null)
                {
                    throw new JsonContentException(
                        $"{path} ('{baseId}') is itself variant '{card.Variant}' and also declares variants of its " +
                        "own. Variants are generated from a base printing, and a chain of them would produce ids " +
                        "nobody wrote down.");
                }

                // Defaulted rather than required: the derived id is deterministic and visible in
                // the document, and making every variant restate it invites transcription errors.
                var suffix = variant.IdSuffix ?? "-" + descriptor;

                set.AddCard(
                    baseId + suffix,
                    variant.Name ?? baseName,
                    variant.Rarity ?? baseRarity,
                    descriptor,
                    card.AbstractCard,
                    variant.Tags ?? card.Tags,
                    variant.PreviousIds);
            }
        }

        private static List<PackDefinition> BuildPacks(ContentDocument document, Catalogue catalogue)
        {
            var packs = new List<PackDefinition>();
            var documents = document.Packs ?? new List<PackDocument>();

            for (var i = 0; i < documents.Count; i++)
            {
                packs.Add(BuildPack(documents[i], catalogue, $"packs[{i}]"));
            }

            return packs;
        }

        private static PackDefinition BuildPack(PackDocument document, Catalogue catalogue, string path)
        {
            var name = Require(document.Name, $"{path}.name");
            var builder = new PackDefinitionBuilder(catalogue, name);

            // Pools are addressed by name from slots, so they are resolved first. The lookup is
            // a dictionary, but pool *contents* come from the document's ordered arrays.
            var pools = new Dictionary<string, CardPool>(StringComparer.Ordinal);
            var poolDocuments = document.Pools ?? new List<PoolDocument>();

            for (var i = 0; i < poolDocuments.Count; i++)
            {
                var poolPath = $"{path}.pools[{i}]";
                var pool = PoolReader.Read(poolDocuments[i], catalogue, poolPath);

                if (pools.ContainsKey(pool.Name))
                {
                    throw new JsonContentException(
                        $"{poolPath}: two pools in pack '{name}' are both called '{pool.Name}'. Slots address " +
                        "pools by name, so the name must identify exactly one.");
                }

                pools.Add(pool.Name, pool);
            }

            var slots = document.Slots ?? new List<SlotDocument>();

            if (slots.Count == 0)
            {
                throw new JsonContentException($"{path} ('{name}') declares no slots.");
            }

            for (var i = 0; i < slots.Count; i++)
            {
                AddSlot(builder, slots[i], pools, name, $"{path}.slots[{i}]");
            }

            return builder.Build();
        }

        private static void AddSlot(
            PackDefinitionBuilder builder,
            SlotDocument slot,
            Dictionary<string, CardPool> pools,
            string packName,
            string path)
        {
            var name = Require(slot.Name, $"{path}.name");
            var pool = ResolvePool(Require(slot.Pool, $"{path}.pool"), pools, packName, $"{path}.pool");
            var count = slot.Count ?? 1;

            if (count <= 0)
            {
                throw new JsonContentException(
                    $"{path}.count is {count}. A slot count must be greater than zero; omit the slot instead.");
            }

            SlotUpgrade? upgrade = null;

            if (slot.Upgrade is { } document)
            {
                var upgradePath = $"{path}.upgrade";
                var upgradePool = ResolvePool(
                    Require(document.Pool, $"{upgradePath}.pool"),
                    pools,
                    packName,
                    $"{upgradePath}.pool");

                PityRule? pity = null;

                if (document.Pity is { } pityDocument)
                {
                    pity = Build(
                        () => new PityRule(
                            Require(pityDocument.CounterKey, $"{upgradePath}.pity.counterKey"),
                            pityDocument.Threshold),
                        $"{upgradePath}.pity");
                }

                upgrade = Build(
                    () => new SlotUpgrade(document.Numerator, document.Denominator, upgradePool, pity),
                    upgradePath);
            }

            builder.AddSlots(count, name, pool, upgrade);
        }

        private static CardPool ResolvePool(
            string poolName,
            Dictionary<string, CardPool> pools,
            string packName,
            string path)
        {
            if (pools.TryGetValue(poolName, out var pool))
            {
                return pool;
            }

            throw new JsonContentException(
                $"{path} refers to pool '{poolName}', which pack '{packName}' does not define. " +
                $"Defined pools: {(pools.Count == 0 ? "(none)" : string.Join(", ", Sorted(pools.Keys)))}.");
        }

        /// <summary>
        /// Runs a domain constructor, restating its complaint with the document path attached.
        /// </summary>
        /// <remarks>
        /// The domain types already reject nonsense — a zero denominator, a pity threshold of
        /// one — with good messages. Re-checking those conditions here would be a second copy of
        /// the rules; what the document layer adds is <i>where in the file</i> the mistake is.
        /// </remarks>
        private static T Build<T>(Func<T> construct, string path)
        {
            try
            {
                return construct();
            }
            catch (ArgumentException error)
            {
                throw new JsonContentException($"{path}: {error.Message}", error);
            }
        }

        internal static string Require(string? value, string path)
        {
            if (string.IsNullOrEmpty(value))
            {
                throw new JsonContentException($"{path} is required and was missing or empty.");
            }

            return value!;
        }

        private static List<string> Sorted(IEnumerable<string> values)
        {
            var sorted = new List<string>(values);
            sorted.Sort(StringComparer.Ordinal);
            return sorted;
        }
    }
}
