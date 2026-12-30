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
    /// <b>Writing normalises.</b> A <see cref="CardPool"/> holds resolved entries and no longer
    /// knows whether a filter, a set of odds, or an explicit list produced it — the information
    /// was consumed at authoring time and deliberately not retained, because carrying it would
    /// mean the runtime model had two representations of every pool to keep in step.
    /// <para>
    /// So the writer emits the explicit <c>entries</c> form, and a document that was authored
    /// with filters and odds will not come back looking the way it went in. What is preserved is
    /// <i>behaviour</i>: the weights are exactly those the authored form produced, so the
    /// normalised document opens identically for every seed. Round-tripping is faithful to what
    /// the engine does, not to how somebody wrote it down.
    /// </para>
    /// <para>
    /// Normalisation is idempotent: writing an already-normalised document reproduces it byte
    /// for byte, which is what makes the output usable as a baseline to diff against.
    /// </para>
    /// </remarks>
    internal static class ContentWriter
    {
        internal static ContentDocument Write(Catalogue catalogue, IReadOnlyList<PackDefinition> packs)
        {
            return new ContentDocument
            {
                // Always the current version, never the version the content arrived as. Writing
                // normalises, and the declared version is a statement about the document being
                // written rather than about the one it came from.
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

                // Authoring order, preserved exactly. Generated variants were expanded into real
                // printings at load, so they are written out as the separate definitions they
                // are — the document does not try to re-derive which of them came from a
                // 'variants' block, because nothing records that and guessing would invent
                // structure the author never wrote.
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
            // Slots reference pools by name, so distinct pool objects must have distinct names
            // or the document would collapse two pools into one. Identity comparison, because
            // two pools with identical contents are still two pools to the engine.
            var poolNames = new Dictionary<CardPool, string>();
            var byName = new Dictionary<string, CardPool>(StringComparer.Ordinal);
            var pools = new List<PoolDocument>();

            var slots = new List<SlotDocument>(pack.Slots.Count);

            for (var i = 0; i < pack.Slots.Count; i++)
            {
                var slot = pack.Slots[i];
                var poolName = Register(slot.Pool, pack.Name, poolNames, byName, pools);

                var upgrade = WriteUpgrade(slot.Upgrade, pack.Name, poolNames, byName, pools);

                // One entry per slot rather than collapsing runs into a count. Detecting runs
                // would make the output depend on how slots happened to be adjacent, and 'count'
                // is authoring convenience the reader offers, not something to reconstruct.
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
        /// Recursive over the chain rather than over the first tier only. A writer that stopped
        /// at the first tier would produce a document that loads without error and opens
        /// differently — the failure mode round-tripping exists to catch, and the one a golden
        /// file would report as a determinism break.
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

                // Written only when set, so a normalised document stays as small as the content
                // it describes — and `false` would be refused on the way back in anyway.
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
