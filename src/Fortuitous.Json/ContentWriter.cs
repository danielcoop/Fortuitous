using System;
using System.Collections.Generic;
using Fortuitous.Cards;
using Fortuitous.Packs;

namespace Fortuitous.Json
{
    /// <summary>
    /// Turns a catalogue and its packs back into a document.
    /// </summary>
    /// <remarks>
    /// <b>Every pool is written as explicit <c>entries</c>.</b> A <see cref="CardPool"/> does not
    /// remember whether it came from a filter, odds or a list, so the document may not look like
    /// the one that was loaded. The weights are the same, so it opens the same packs for every
    /// seed.
    /// <para>
    /// Writing the result again gives the same bytes, so you can compare two versions of it.
    /// </para>
    /// </remarks>
    internal static class ContentWriter
    {
        internal static ContentDocument Write(Catalogue catalogue, IReadOnlyList<PackDefinition> packs)
        {
            return new ContentDocument
            {
                // Always the current version, whatever version the content was loaded from.
                SchemaVersion = ContentReader.CurrentSchemaVersion,
                RarityLadder = WriteLadder(catalogue),
                Sets = WriteSets(catalogue),
                Packs = packs.Count == 0 ? null : WritePacks(packs),
            };
        }

        private static List<string>? WriteLadder(Catalogue catalogue)
        {
            var ranked = catalogue.RarityLadder.Ranked;

            if (ranked.Count == 0)
            {
                return null;
            }

            var ladder = new List<string>(ranked.Count);

            for (var i = 0; i < ranked.Count; i++)
            {
                ladder.Add(ranked[i].Value);
            }

            return ladder;
        }

        private static List<SetDocument> WriteSets(Catalogue catalogue)
        {
            var sets = new List<SetDocument>(catalogue.Sets.Count);

            for (var i = 0; i < catalogue.Sets.Count; i++)
            {
                var set = catalogue.Sets[i];
                var cards = new List<CardDocument>(set.Cards.Count);

                // Authoring order is kept. Variants became separate printings when the content was
                // loaded, so they are written as separate cards: nothing records which ones came
                // from a 'variants' block.
                for (var j = 0; j < set.Cards.Count; j++)
                {
                    cards.Add(WriteCard(set.Cards[j]));
                }

                sets.Add(new SetDocument
                {
                    Id = set.Id.Value,
                    Name = set.Name,
                    Cards = cards,
                });
            }

            return sets;
        }

        private static CardDocument WriteCard(CardDefinition card)
        {
            return new CardDocument
            {
                Id = card.Id.Value,
                Name = card.Name,
                Rarity = card.Rarity.Value,
                Variant = card.Variant?.Value,
                AbstractCard = card.AbstractCard?.Value,
                Tags = Tags(card.Tags),
                PreviousIds = Ids(card.PreviousIds),
                PrintRun = card.PrintRun is { } run
                    ? new PrintRunDocument { Size = run.Size, Unlimited = run.IsLimited ? (bool?)null : true }
                    : null,
            };
        }

        private static List<PackDocument> WritePacks(IReadOnlyList<PackDefinition> packs)
        {
            var documents = new List<PackDocument>(packs.Count);

            for (var i = 0; i < packs.Count; i++)
            {
                documents.Add(WritePack(packs[i]));
            }

            return documents;
        }

        private static PackDocument WritePack(PackDefinition pack)
        {
            // Slots refer to pools by name, so different pools need different names. Compared by
            // identity, because two pools with the same contents are still two pools to the engine.
            var poolNames = new Dictionary<CardPool, string>();
            var byName = new Dictionary<string, CardPool>(StringComparer.Ordinal);
            var pools = new List<PoolDocument>();

            var slots = new List<SlotDocument>(pack.Slots.Count);

            for (var i = 0; i < pack.Slots.Count; i++)
            {
                var slot = pack.Slots[i];
                var poolName = Register(slot.Pool, pack.Name, poolNames, byName, pools);

                var upgrade = WriteUpgrade(slot.Upgrade, pack.Name, poolNames, byName, pools);

                // One entry per slot. 'count' is a convenience for authors, and is not
                // reconstructed.
                slots.Add(new SlotDocument
                {
                    Name = slot.Name,
                    Pool = poolName,
                    Upgrade = upgrade,
                });
            }

            return new PackDocument
            {
                Name = pack.Name,
                Pools = pools,
                Slots = slots,
            };
        }

        /// <summary>
        /// Writes an upgrade and every tier above it, registering each tier's pool.
        /// </summary>
        /// <remarks>
        /// It must write the whole chain. A document with only the first tier would load without
        /// error and open different packs.
        /// </remarks>
        private static UpgradeDocument? WriteUpgrade(
            SlotUpgrade? rule,
            string packName,
            Dictionary<CardPool, string> poolNames,
            Dictionary<string, CardPool> byName,
            List<PoolDocument> pools)
        {
            if (rule is null)
            {
                return null;
            }

            return new UpgradeDocument
            {
                Numerator = rule.Numerator,
                Denominator = rule.Denominator,
                Pool = Register(rule.Pool, packName, poolNames, byName, pools),
                Pity = rule.Pity is null
                    ? null
                    : new PityDocument
                    {
                        CounterKey = rule.Pity.CounterKey.Value,
                        Threshold = rule.Pity.Threshold,
                    },
                Upgrade = WriteUpgrade(rule.Upgrade, packName, poolNames, byName, pools),
            };
        }

        private static string Register(
            CardPool pool,
            string packName,
            Dictionary<CardPool, string> poolNames,
            Dictionary<string, CardPool> byName,
            List<PoolDocument> pools)
        {
            if (poolNames.TryGetValue(pool, out var existing))
            {
                return existing;
            }

            if (byName.TryGetValue(pool.Name, out var clash) && !ReferenceEquals(clash, pool))
            {
                throw new JsonContentException(
                    $"Pack '{packName}' uses two different pools both named '{pool.Name}'. A document addresses " +
                    "pools by name, so writing this pack would silently merge them. Give them distinct names.");
            }

            poolNames.Add(pool, pool.Name);
            byName[pool.Name] = pool;

            var entries = new List<PoolEntryDocument>(pool.Entries.Count);

            for (var i = 0; i < pool.Entries.Count; i++)
            {
                var entry = pool.Entries[i];

                entries.Add(new PoolEntryDocument
                {
                    Card = entry.Card.Id.Value,
                    Weight = entry.Weight == 1 ? null : entry.Weight,
                });
            }

            pools.Add(new PoolDocument
            {
                Name = pool.Name,
                Entries = entries,

                // Written only when true, because the reader refuses `false`.
                WithoutReplacement = pool.DrawsWithoutReplacement ? true : (bool?)null,
            });
            return pool.Name;
        }

        private static List<string>? Tags(IReadOnlyList<Tag> values)
        {
            if (values.Count == 0)
            {
                return null;
            }

            var list = new List<string>(values.Count);

            for (var i = 0; i < values.Count; i++)
            {
                list.Add(values[i].Value);
            }

            return list;
        }

        private static List<string>? Ids(IReadOnlyList<CardId> values)
        {
            if (values.Count == 0)
            {
                return null;
            }

            var list = new List<string>(values.Count);

            for (var i = 0; i < values.Count; i++)
            {
                list.Add(values[i].Value);
            }

            return list;
        }
    }
}
