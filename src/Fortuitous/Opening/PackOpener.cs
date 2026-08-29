using System;
using System.Collections.Generic;

namespace Fortuitous
{
    /// <summary>
    /// Opens packs. Opening is a pure function of <c>(pack, context, rng)</c> (ARCHITECTURE.md §4.2).
    /// </summary>
    /// <remarks>
    /// <b>Draw order is part of the determinism contract.</b> For each slot in authoring order:
    /// the upgrade roll is consumed first (when the slot has an upgrade), then the selection
    /// roll. Reordering these, or consuming a draw conditionally where the contract says
    /// unconditionally, shifts every subsequent value and changes results for the same seed.
    /// <para>
    /// <b>Pity and duplicate protection consume no draws.</b> A pity rule overrides an upgrade
    /// roll that has already happened, and duplicate protection reshapes the pool before the
    /// single selection roll. Both change what a draw <i>means</i>, never how many are taken —
    /// which is why adding them left the draw order above untouched.
    /// </para>
    /// </remarks>
    public static class PackOpener
    {
        /// <summary>Opens one pack.</summary>
        /// <param name="pack">What to open.</param>
        /// <param name="context">
        /// The player's state — collection, pity counters, duplicate-protection policy. Use
        /// <see cref="OpeningContext.Empty"/> for none. <b>The context is a term of the
        /// determinism contract:</b> duplicate protection reshapes a pool before the selection
        /// roll, so the same seed under a different collection is a different opening.
        /// </param>
        /// <param name="random">
        /// The generator. Its <see cref="IRandomSource.AlgorithmId"/> is stamped onto the result,
        /// so an opening records what produced it (ARCHITECTURE.md §5.4).
        /// </param>
        /// <returns>
        /// The cards in slot order with their provenance, the updated pity counters, and the
        /// replay record.
        /// </returns>
        /// <exception cref="ArgumentNullException">Any argument is null.</exception>
        public static OpeningResult Open(PackDefinition pack, OpeningContext context, IRandomSource random)
        {
            if (pack is null)
            {
                throw new ArgumentNullException(nameof(pack));
            }

            if (context is null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (random is null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            var slots = pack.Slots;
            var drawn = new List<OpenedCard>(slots.Count);
            var protection = context.DuplicateProtection;

            // Both caches are keyed by object identity and are read-only lookups; neither
            // orders anything (§5.3 rule 2).
            Dictionary<string, uint>? pityUpdates = null;
            Dictionary<CardPool, OwnedCards>? ownedByPool = null;

            // The replay record (§5.4). Ordered lists, appended as the opening reads things, so
            // the record's order is the order the engine actually asked in.
            var ownership = new List<PoolOwnership>();
            var countersRead = new List<(string CounterKey, uint Misses)>();

            for (var i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                var pool = slot.Pool;
                var upgradeSource = UpgradeSource.None;

                if (slot.Upgrade is not null)
                {
                    upgradeSource = RollUpgrade(slot.Upgrade, context, random, ref pityUpdates, countersRead);

                    if (upgradeSource != UpgradeSource.None)
                    {
                        pool = slot.Upgrade.Pool;
                    }
                }

                var drawPool = pool;
                var duplicateOutcome = DuplicateProtectionOutcome.NotApplied;

                if (protection.Mode != DuplicateProtectionMode.None)
                {
                    var owned = OwnedIn(pool, context, ref ownedByPool, ownership);
                    drawPool = protection.Apply(pool, owned, out duplicateOutcome);
                }

                var card = Select(drawPool, random);

                // Provenance names the authored pool, not the reshaped one: the reshaped pool is
                // an artefact of this opening's context, and the outcome flag already records it.
                drawn.Add(new OpenedCard(card, i, slot.Name, pool.Name, upgradeSource, duplicateOutcome));
            }

            return new OpeningResult(
                pack,
                drawn,
                PityCounters.FromMutable(pityUpdates, context.PityCounters),
                new OpeningReplayRecord(random.AlgorithmId, ownership, PityCounters.From(countersRead.ToArray())));
        }

        /// <summary>
        /// Consumes the slot's upgrade roll and applies its pity rule, advancing the counter.
        /// </summary>
        /// <remarks>
        /// The roll is consumed whether or not a pity rule is about to override it. Skipping it
        /// when the outcome is already decided would shift every later draw in the sequence.
        /// </remarks>
        private static UpgradeSource RollUpgrade(
            SlotUpgrade upgrade,
            OpeningContext context,
            IRandomSource random,
            ref Dictionary<string, uint>? pityUpdates,
            List<(string CounterKey, uint Misses)> countersRead)
        {
            var roll = random.NextBounded(upgrade.Denominator);
            var fired = roll < upgrade.Numerator;
            var source = fired ? UpgradeSource.Roll : UpgradeSource.None;

            if (upgrade.Pity is null)
            {
                return source;
            }

            var pity = upgrade.Pity;
            var firstReadOfThisKey = pityUpdates is null || !pityUpdates.ContainsKey(pity.CounterKey);
            pityUpdates ??= context.PityCounters.ToMutable();

            pityUpdates.TryGetValue(pity.CounterKey, out var misses);

            if (firstReadOfThisKey && misses > 0)
            {
                // The value as it arrived, before this opening moved it. Zeroes are omitted:
                // absent and zero mean the same thing to MissesFor, so recording them would
                // only make the record bigger (§5.4).
                countersRead.Add((pity.CounterKey, misses));
            }

            if (!fired && misses + 1 >= pity.Threshold)
            {
                fired = true;
                source = UpgradeSource.Pity;
            }

            pityUpdates[pity.CounterKey] = fired ? 0 : misses + 1;

            return source;
        }

        private static OwnedCards OwnedIn(
            CardPool pool,
            OpeningContext context,
            ref Dictionary<CardPool, OwnedCards>? ownedByPool,
            List<PoolOwnership> ownership)
        {
            ownedByPool ??= new Dictionary<CardPool, OwnedCards>();

            if (ownedByPool.TryGetValue(pool, out var owned))
            {
                return owned;
            }

            // The bulk call of §6: one question per pool per opening, asked outside the
            // selection loop, never once per candidate.
            owned = context.Collection.GetOwned(pool.CardIds)
                ?? throw new InvalidOperationException(
                    $"{context.Collection.GetType().Name}.GetOwned returned null for pool '{pool.Name}'. " +
                    "Return OwnedCards.None for a player who owns none of them.");

            ownedByPool.Add(pool, owned);
            ownership.Add(SnapshotOf(pool, owned));
            return owned;
        }

        /// <summary>
        /// Records what the player held of one pool, walking the pool's own entry order so the
        /// snapshot is ordered by content rather than by the collection's internals (§5.3).
        /// </summary>
        private static PoolOwnership SnapshotOf(CardPool pool, OwnedCards owned)
        {
            var ids = pool.CardIds;
            var entries = new List<OwnedEntry>();

            for (var i = 0; i < ids.Count; i++)
            {
                var count = owned.CountOf(ids[i]);

                if (count > 0)
                {
                    entries.Add(new OwnedEntry(ids[i], count));
                }
            }

            return new PoolOwnership(pool.Name, entries);
        }

        /// <summary>
        /// Weighted selection by cumulative integer weight over entries in authoring order.
        /// </summary>
        private static CardDefinition Select(CardPool pool, IRandomSource random)
        {
            var roll = random.NextBounded(pool.TotalWeight);
            var entries = pool.Entries;
            ulong cumulative = 0;

            for (var i = 0; i < entries.Count; i++)
            {
                cumulative += entries[i].Weight;

                if (roll < cumulative)
                {
                    return entries[i].Card;
                }
            }

            throw new InvalidOperationException(
                $"Pool '{pool.Name}' failed to select for roll {roll} against total weight {pool.TotalWeight}. " +
                "This indicates the pool's total weight disagrees with its entries.");
        }
    }
}
