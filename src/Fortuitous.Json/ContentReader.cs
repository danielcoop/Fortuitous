using System;
using System.Collections.Generic;
using Fortuitous.Cards;
using Fortuitous.Packs;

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
        /// <summary>The schema version this build writes, and the newest it reads.</summary>
        internal const int CurrentSchemaVersion = 3;

        /// <summary>
        /// The oldest schema version this build reads.
        /// </summary>
        /// <remarks>
        /// Older versions are read unchanged rather than migrated, because versions 2 and 3 each
        /// added one optional field and changed the meaning of none: an older document says exactly
        /// what it always said. What the version gate still does is refuse the reverse — a
        /// document claiming version 1 while using a version-2 field, which would otherwise load
        /// on this build and be silently misread by the version-1 build it claims to target.
        /// </remarks>
        internal const int MinimumSchemaVersion = 1;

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
                    $"document outlives the code that wrote it. This build reads versions " +
                    $"{MinimumSchemaVersion} to {CurrentSchemaVersion}.");
            }

            if (document.SchemaVersion > CurrentSchemaVersion)
            {
                throw new JsonContentException(
                    $"Document declares schema version {document.SchemaVersion}, but this build reads up to " +
                    $"version {CurrentSchemaVersion}. It was written by a newer version of Fortuitous. Upgrade " +
                    "rather than guessing at fields this build does not know about.");
            }

            if (document.SchemaVersion < MinimumSchemaVersion)
            {
                throw new JsonContentException(
                    $"Document declares schema version {document.SchemaVersion}, which this build no longer " +
                    $"reads; the oldest it reads is {MinimumSchemaVersion}.");
            }
        }

        /// <summary>
        /// Refuses a document that uses a field newer than the version it declares.
        /// </summary>
        /// <remarks>
        /// The version number is a claim about what a reader must understand, so a document may
        /// not quietly outrun its own claim. Without this a document written by hand at version
        /// 1 with a nested upgrade would load correctly here and be misread — a whole tier of a
        /// pack missing — by the version-1 build it says it targets.
        /// </remarks>
        private static void RequireVersion(int declared, int required, string feature, string path)
        {
            if (declared < required)
            {
                throw new JsonContentException(
                    $"{path} uses {feature}, which is schema version {required}, but the document declares " +
                    $"version {declared}. Raise 'schemaVersion' to {required}.");
            }
        }

        private static Catalogue BuildCatalogue(ContentDocument document)
        {
            var builder = new CatalogueBuilder();

            if (document.RarityLadder is { } ladder)
            {
                var tiers = new Rarity[ladder.Count];

                for (var i = 0; i < ladder.Count; i++)
                {
                    tiers[i] = ReadRarity(ladder[i], $"rarityLadder[{i}]");
                }

                builder.WithRarityLadder(tiers);
            }

            var sets = document.Sets ?? new List<SetDocument>();

            for (var i = 0; i < sets.Count; i++)
            {
                var set = sets[i];
                var path = $"sets[{i}]";

                var id = Read(set.Id, text => new SetId(text), $"{path}.id");
                var name = Require(set.Name, $"{path}.name");
                var cards = set.Cards ?? new List<CardDocument>();

                if (cards.Count == 0)
                {
                    throw new JsonContentException($"{path} ('{id}') declares no cards.");
                }

                builder.AddSet(id, name, s => AddCards(s, cards, path, document.SchemaVersion));
            }

            // Domain invariants — duplicate ids, alias collisions, broken links — are the
            // catalogue's own job (§7.1). Letting CatalogueValidationException through keeps
            // JSON-authored content held to exactly the same standard as code-first content.
            return builder.Build();
        }

        private static void AddCards(SetBuilder set, List<CardDocument> cards, string setPath, int schemaVersion)
        {
            for (var i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                var path = $"{setPath}.cards[{i}]";

                var id = ReadCardId(card.Id, $"{path}.id");
                var name = Require(card.Name, $"{path}.name");
                var rarity = ReadRarity(card.Rarity, $"{path}.rarity");
                var abstractCard = card.AbstractCard is null
                    ? (AbstractCardId?)null
                    : Read(card.AbstractCard, text => new AbstractCardId(text), $"{path}.abstractCard");
                var tags = ReadTags(card.Tags, $"{path}.tags");

                AddCard(
                    set,
                    id,
                    name,
                    rarity,
                    ReadPrintRun(card.PrintRun, $"{path}.printRun", schemaVersion),
                    card.Variant is null ? (VariantDescriptor?)null : ReadVariant(card.Variant, $"{path}.variant"),
                    abstractCard,
                    tags,
                    ReadPreviousIds(card.PreviousIds, $"{path}.previousIds"));

                AddVariants(set, card, id, name, rarity, abstractCard, tags, path, schemaVersion);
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
        /// that silently corrupts persisted collections. Nor do they inherit <c>printRun</c>,
        /// because a foil limited to 50 beside a base card limited to 500 is the ordinary case.
        /// </para>
        /// </remarks>
        private static void AddVariants(
            SetBuilder set,
            CardDocument card,
            CardId baseId,
            string baseName,
            Rarity baseRarity,
            AbstractCardId? abstractCard,
            IReadOnlyList<Tag>? baseTags,
            string path,
            int schemaVersion)
        {
            if (card.Variants is not { } variants)
            {
                return;
            }

            for (var i = 0; i < variants.Count; i++)
            {
                var variant = variants[i];
                var variantPath = $"{path}.variants[{i}]";
                var descriptor = ReadVariant(variant.Variant, $"{variantPath}.variant");

                if (card.Variant is not null)
                {
                    throw new JsonContentException(
                        $"{path} ('{baseId}') is itself variant '{card.Variant}' and also declares variants of its " +
                        "own. Variants are generated from a base printing, and a chain of them would produce ids " +
                        "nobody wrote down.");
                }

                // Defaulted rather than required: the derived id is deterministic and visible in
                // the document, and making every variant restate it invites transcription errors.
                var suffix = variant.IdSuffix ?? "-" + descriptor.Value;

                AddCard(
                    set,
                    ReadCardId(baseId.Value + suffix, $"{variantPath}.idSuffix"),
                    variant.Name ?? baseName,
                    variant.Rarity is null ? baseRarity : ReadRarity(variant.Rarity, $"{variantPath}.rarity"),
                    ReadPrintRun(variant.PrintRun, $"{variantPath}.printRun", schemaVersion),
                    descriptor,
                    abstractCard,
                    variant.Tags is null ? baseTags : ReadTags(variant.Tags, $"{variantPath}.tags"),
                    ReadPreviousIds(variant.PreviousIds, $"{variantPath}.previousIds"));
            }
        }

        private static void AddCard(
            SetBuilder set,
            CardId id,
            string name,
            Rarity rarity,
            PrintRun? printRun,
            VariantDescriptor? variant,
            AbstractCardId? abstractCard,
            IReadOnlyList<Tag>? tags,
            IReadOnlyList<CardId>? previousIds)
        {
            if (printRun is { } run)
            {
                set.AddCard(id, name, rarity, run, variant, abstractCard, tags, previousIds);
            }
            else
            {
                set.AddCard(id, name, rarity, variant, abstractCard, tags, previousIds);
            }
        }

        private static PrintRun? ReadPrintRun(PrintRunDocument? document, string path, int schemaVersion)
        {
            if (document is null)
            {
                return null;
            }

            RequireVersion(schemaVersion, 3, "a print run", path);

            if (document.Unlimited == false)
            {
                throw new JsonContentException(
                    $"{path}.unlimited is false, which does not say how many copies exist. Give a 'size', or omit " +
                    "'printRun' for an ordinary card.");
            }

            if (document.Size.HasValue == document.Unlimited.HasValue)
            {
                throw new JsonContentException(
                    $"{path} must say exactly one of 'size' and 'unlimited'. For an ordinary card, omit 'printRun'.");
            }

            return document.Size is { } size
                ? Build(() => PrintRun.Limited(size), $"{path}.size")
                : PrintRun.Unlimited;
        }

        private static List<PackDefinition> BuildPacks(ContentDocument document, Catalogue catalogue)
        {
            var packs = new List<PackDefinition>();
            var documents = document.Packs ?? new List<PackDocument>();

            for (var i = 0; i < documents.Count; i++)
            {
                packs.Add(BuildPack(documents[i], catalogue, $"packs[{i}]", document.SchemaVersion));
            }

            return packs;
        }

        private static PackDefinition BuildPack(
            PackDocument document,
            Catalogue catalogue,
            string path,
            int schemaVersion)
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
                AddSlot(builder, slots[i], pools, name, $"{path}.slots[{i}]", schemaVersion);
            }

            return builder.Build();
        }

        private static void AddSlot(
            PackDefinitionBuilder builder,
            SlotDocument slot,
            Dictionary<string, CardPool> pools,
            string packName,
            string path,
            int schemaVersion)
        {
            var name = Require(slot.Name, $"{path}.name");
            var pool = ResolvePool(Require(slot.Pool, $"{path}.pool"), pools, packName, $"{path}.pool");
            var count = slot.Count ?? 1;

            if (count <= 0)
            {
                throw new JsonContentException(
                    $"{path}.count is {count}. A slot count must be greater than zero; omit the slot instead.");
            }

            var upgrade = BuildUpgrade(slot.Upgrade, pools, packName, $"{path}.upgrade", schemaVersion);

            builder.AddSlots(count, name, pool, upgrade);
        }

        /// <summary>
        /// Reads one tier of an upgrade chain, and the tiers above it (ARCHITECTURE.md §4.1).
        /// </summary>
        /// <remarks>
        /// Recursive, and deliberately built from the top down: a <c>SlotUpgrade</c> is
        /// immutable and takes the tier above it at construction, so the innermost tier is the
        /// one finished first. Depth is bounded by the document, and a chain cannot be cyclic
        /// because JSON nesting cannot be.
        /// </remarks>
        private static SlotUpgrade? BuildUpgrade(
            UpgradeDocument? document,
            Dictionary<string, CardPool> pools,
            string packName,
            string path,
            int schemaVersion)
        {
            if (document is null)
            {
                return null;
            }

            var upgradePool = ResolvePool(
                Require(document.Pool, $"{path}.pool"),
                pools,
                packName,
                $"{path}.pool");

            PityRule? pity = null;

            if (document.Pity is { } pityDocument)
            {
                var key = Read(
                    pityDocument.CounterKey,
                    text => new PityCounterKey(text),
                    $"{path}.pity.counterKey");

                pity = Build(() => new PityRule(key, pityDocument.Threshold), $"{path}.pity");
            }

            SlotUpgrade? next = null;

            if (document.Upgrade is not null)
            {
                RequireVersion(schemaVersion, 2, "a nested upgrade tier", $"{path}.upgrade");
                next = BuildUpgrade(document.Upgrade, pools, packName, $"{path}.upgrade", schemaVersion);
            }

            return Build(
                () => new SlotUpgrade(document.Numerator, document.Denominator, upgradePool, pity, next),
                path);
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

        internal static CardId ReadCardId(string? value, string path) =>
            Read(value, text => new CardId(text), path);

        internal static Rarity ReadRarity(string? value, string path) =>
            Read(value, text => new Rarity(text), path);

        internal static VariantDescriptor ReadVariant(string? value, string path) =>
            Read(value, text => new VariantDescriptor(text), path);

        internal static Tag ReadTag(string? value, string path) => Read(value, text => new Tag(text), path);

        /// <summary>
        /// Turns document text into a typed value, so malformed text is reported with its path.
        /// </summary>
        /// <remarks>
        /// This is the one place strings become the model's types. The value types own what
        /// counts as malformed; the document layer adds where in the file it was.
        /// </remarks>
        internal static T Read<T>(string? value, Func<string, T> construct, string path)
        {
            var text = Require(value, path);
            return Build(() => construct(text), path);
        }

        private static IReadOnlyList<Tag>? ReadTags(List<string>? values, string path)
        {
            if (values is null)
            {
                return null;
            }

            var tags = new Tag[values.Count];

            for (var i = 0; i < tags.Length; i++)
            {
                tags[i] = ReadTag(values[i], $"{path}[{i}]");
            }

            return tags;
        }

        private static IReadOnlyList<CardId>? ReadPreviousIds(List<string>? values, string path)
        {
            if (values is null)
            {
                return null;
            }

            var ids = new CardId[values.Count];

            for (var i = 0; i < ids.Length; i++)
            {
                ids[i] = ReadCardId(values[i], $"{path}[{i}]");
            }

            return ids;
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
