using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Packs;
using Fortuitous.Randomness;

namespace Fortuitous.Opening
{
    /// <summary>
    /// Opens packs. Opening is a pure function of <c>(pack, context, rng)</c> (ARCHITECTURE.md
    /// §4.2).
    /// </summary>
    /// <remarks>
    /// <b>Draw order is part of the determinism contract.</b> For each slot in authoring order: one
    /// upgrade roll per tier of the slot's upgrade chain that is <i>reached</i>, from the bottom
    /// up, then the selection roll. Changing this order, or taking an extra draw, shifts every
    /// later value and changes the results for the same seed.
    /// <para>
    /// <b>A tier is reached when the tier below it fires</b>, so a slot with a chain takes between
    /// one upgrade roll and as many as the chain has tiers. The number is always the same for the
    /// same inputs. A slot with a single upgrade takes exactly one.
    /// </para>
    /// <para>
    /// <b>Pity, duplicate protection and pools without replacement take no draws.</b> A pity rule
    /// overrides an upgrade roll that has already happened. The other two reshape the pool before
    /// the single selection roll.
    /// </para>
    /// <para>
    /// <b>The order of reshaping within a slot is fixed:</b> remove what this pack has already
    /// drawn (when the pool draws without replacement), then apply duplicate protection, then take
    /// the selection roll. The order affects what is <i>reported</i>: protection's "exhausted"
    /// means "you own every card still available", so the unavailable ones must be gone first.
    /// </para>
    /// <para>
    /// <b>Duplicate protection reshapes each pool once per opening.</b> The result depends only on
    /// the pool, the policy and what the player owns, and none of those change during an opening,
    /// so slots that share a pool share the reshaped one. A pool without replacement changes after
    /// every draw, so it is reshaped for each slot.
    /// </para>
    /// </remarks>
    public static class PackOpener
    {
        /// <summary>Opens one pack.</summary>
        /// <param name="pack">What to open.</param>
        /// <param name="context"> The player's collection, pity counters and duplicate-protection
        /// policy. Use <see cref="OpeningContext.Empty"/> for none. <b>The context affects the
        /// result:</b> the same seed with a different collection is a different opening. </param>
        /// <param name="random"> The generator. Its <see cref="IRandomSource.AlgorithmId"/> is
        /// recorded on the result (ARCHITECTURE.md §5.4). </param>
        /// <returns> The cards in slot order with their provenance, the updated pity counters, and
        /// the replay record. </returns>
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

            // All four are only looked up and never enumerated, so none of them affects any order
            // (§5.3 rule 2).
            Dictionary<PityCounterKey, uint>? pityUpdates = null;
            Dictionary<CardPool, OwnedCards>? ownedByPool = null;

            // The pool that duplicate protection produced for each pool, so that slots sharing a
            // pool reshape it once (ARCHITECTURE.md §10). Pools without replacement are never in
            // here: see ProtectedForm.
            Dictionary<CardPool, ProtectedPool>? protectedByPool = null;

            // What this pack has already taken from each pool without replacement. It is local
            // because a CardPool is immutable and shared by every opening that draws from it.
            Dictionary<CardPool, List<CardId>>? takenByPool = null;

            // The replay record (§5.4). The lists are appended to as the opening reads things, so
            // they keep the order in which the engine asked. countersRead also says which counters have
            // been read, so it holds the ones at zero too. PityCounters.From leaves those out.
            var ownership = new List<PoolOwnership>();
            var countersRead = new List<(PityCounterKey CounterKey, uint Misses)>();

            for (var i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                var pool = slot.Pool;
                var upgradeSource = UpgradeSource.None;
                var upgradeTier = 0;

                // Walks the upgrade chain from the bottom. A tier is rolled only once the tier
                // below it has fired, so each tier's odds are relative to the one below: "1 in 25
                // mythics", as an odds sheet writes it. The slot takes one upgrade roll per tier
                // *reached*, and stops at the first tier that does not fire.
                var tier = slot.Upgrade;

                while (tier is not null)
                {
                    var source = RollUpgrade(tier, context, random, ref pityUpdates, countersRead);

                    if (source == UpgradeSource.None)
                    {
                        break;
                    }

                    pool = tier.Pool;
                    upgradeSource = source;
                    upgradeTier++;
                    tier = tier.Upgrade;
                }

                var drawPool = pool;
                var duplicateOutcome = DuplicateProtectionOutcome.NotApplied;

                if (pool.DrawsWithoutReplacement)
                {
                    drawPool = WithoutAlreadyTaken(pool, takenByPool);
                }

                if (protection.Mode != DuplicateProtectionMode.None)
                {
                    if (pool.DrawsWithoutReplacement)
                    {
                        // This cannot be cached. The last slot removed the card it drew, so this
                        // slot's pool is different, and a cached one could deal the same card
                        // twice.
                        var owned = OwnedIn(pool, context, ref ownedByPool, ownership);
                        drawPool = protection.Apply(drawPool, owned, out duplicateOutcome);
                    }
                    else
                    {
                        var reshaped = ProtectedForm(
                            pool, protection, context, ref protectedByPool, ref ownedByPool, ownership);

                        drawPool = reshaped.Pool;
                        duplicateOutcome = reshaped.Outcome;
                    }
                }

                var card = Select(drawPool, random);

                if (pool.DrawsWithoutReplacement)
                {
                    takenByPool ??= new Dictionary<CardPool, List<CardId>>();

                    if (!takenByPool.TryGetValue(pool, out var taken))
                    {
                        taken = new List<CardId>();
                        takenByPool.Add(pool, taken);
                    }

                    taken.Add(card.Id);
                }

                // Provenance names the authored pool. The reshaped one belongs to this opening
                // only, and the outcome already says that it was reshaped.
                drawn.Add(new OpenedCard(
                    card, i, slot.Name, pool.Name, upgradeSource, duplicateOutcome, upgradeTier));
            }

            return new OpeningResult(
                pack,
                drawn,
                PityCounters.FromMutable(pityUpdates, context.PityCounters),
                new OpeningReplayRecord(
                    random.AlgorithmId,
                    ownership,
                    PityCounters.From(countersRead.ToArray()),
                    context.ContentId));
        }

        /// <summary>
        /// Takes one tier's upgrade roll, applies its pity rule, and advances the counter.
        /// </summary>
        /// <remarks>
        /// The roll is taken even when a pity rule is about to override it. Skipping it would shift
        /// every later draw.
        /// <para>
        /// Called once per tier reached. The counter of a tier that is not reached does not move,
        /// so a second tier guaranteed at 30 is guaranteed the thirtieth time the slot reaches it,
        /// not on the thirtieth pack (§4.2).
        /// </para>
        /// </remarks>
        private static UpgradeSource RollUpgrade(
            SlotUpgrade upgrade,
            OpeningContext context,
            IRandomSource random,
            ref Dictionary<PityCounterKey, uint>? pityUpdates,
            List<(PityCounterKey CounterKey, uint Misses)> countersRead)
        {
            var roll = random.NextBounded(upgrade.Denominator);
            var fired = roll < upgrade.Numerator;
            var source = fired ? UpgradeSource.Roll : UpgradeSource.None;

            if (upgrade.Pity is null)
            {
                return source;
            }

            var pity = upgrade.Pity;
            pityUpdates ??= context.PityCounters.ToMutable();

            pityUpdates.TryGetValue(pity.CounterKey, out var misses);

            // Only the first read of a key is the value before this opening changed it (§5.4).
            // pityUpdates cannot say which read is the first: it starts with all the player's counters.
            if (!WasRead(pity.CounterKey, countersRead))
            {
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

        private static bool WasRead(PityCounterKey key, List<(PityCounterKey CounterKey, uint Misses)> countersRead)
        {
            for (var i = 0; i < countersRead.Count; i++)
            {
                if (countersRead[i].CounterKey == key)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The pool without the cards this pack has already drawn from it (ARCHITECTURE.md §4.1).
        /// </summary>
        /// <remarks>
        /// It keeps the original pool's entry order (§5.3).
        /// <para>
        /// <b>Cards are removed before the roll, and never redrawn after it.</b> Drawing again on a
        /// repeat would take a varying number of values, shift every later draw, and skew the
        /// authored weights (§4.1). With the drawn cards removed first, the remaining odds keep
        /// their authored proportions.
        /// </para>
        /// <para>
        /// This cannot empty the pool: <see cref="PackDefinition"/> refuses to build a pack with
        /// more slots reaching a pool than the pool has entries.
        /// </para>
        /// </remarks>
        private static CardPool WithoutAlreadyTaken(
            CardPool pool,
            Dictionary<CardPool, List<CardId>>? takenByPool)
        {
            if (takenByPool is null || !takenByPool.TryGetValue(pool, out var taken) || taken.Count == 0)
            {
                return pool;
            }

            var entries = pool.Entries;
            var kept = new List<PoolEntry>(entries.Count - taken.Count);

            for (var i = 0; i < entries.Count; i++)
            {
                var id = entries[i].Card.Id;
                var alreadyTaken = false;

                // A linear scan, because the list is never longer than the pack's slot count.
                for (var j = 0; j < taken.Count; j++)
                {
                    if (taken[j] == id)
                    {
                        alreadyTaken = true;
                        break;
                    }
                }

                if (!alreadyTaken)
                {
                    kept.Add(entries[i]);
                }
            }

            return new CardPool(pool.Name, kept, drawsWithoutReplacement: true);
        }

        /// <summary>
        /// The pool that duplicate protection makes from <paramref name="pool"/>. It is built once
        /// per opening and reused by every later slot that draws from the same pool
        /// (ARCHITECTURE.md §10).
        /// </summary>
        /// <remarks>
        /// <b>Caching cannot change a result.</b> The reshaped pool depends only on the pool, the
        /// policy and what the player owns of that pool, and none of those change during an
        /// opening: the pool is immutable, the policy is on the context, and ownership is read once
        /// per pool and never updated with what the pack has drawn. The golden files check this by
        /// pinning whole packs opened with protection on.
        /// <para>
        /// <b>Never pass a pool without replacement here.</b> It shrinks after every draw, so a
        /// cached copy would still hold the card an earlier slot took. The caller checks
        /// <see cref="CardPool.DrawsWithoutReplacement"/> first.
        /// </para>
        /// <para>
        /// The outcome is cached with the pool so that the two always agree.
        /// </para>
        /// </remarks>
        private static ProtectedPool ProtectedForm(
            CardPool pool,
            DuplicateProtection protection,
            OpeningContext context,
            ref Dictionary<CardPool, ProtectedPool>? protectedByPool,
            ref Dictionary<CardPool, OwnedCards>? ownedByPool,
            List<PoolOwnership> ownership)
        {
            protectedByPool ??= new Dictionary<CardPool, ProtectedPool>();

            if (protectedByPool.TryGetValue(pool, out var cached))
            {
                return cached;
            }

            var owned = OwnedIn(pool, context, ref ownedByPool, ownership);
            var reshaped = protection.Apply(pool, owned, out var outcome);

            cached = new ProtectedPool(reshaped, outcome);
            protectedByPool.Add(pool, cached);

            return cached;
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

            // Asks about the whole pool at once, once per opening and outside the selection loop
            // (§6).
            owned = context.Collection.GetOwned(pool.CardIds)
                ?? throw new InvalidOperationException(
                    $"{context.Collection.GetType().Name}.GetOwned returned null for pool '{pool.Name}'. " +
                    "Return OwnedCards.None for a player who owns none of them.");

            ownedByPool.Add(pool, owned);
            ownership.Add(SnapshotOf(pool, owned));
            return owned;
        }

        /// <summary>
        /// Records what the player held of one pool, in the pool's own entry order (§5.3).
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
        /// Picks an entry by cumulative integer weight, walking the entries in authoring order.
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

        /// <summary>
        /// What duplicate protection made of one pool: the pool to draw from, and the outcome.
        /// </summary>
        private readonly struct ProtectedPool
        {
            internal ProtectedPool(CardPool pool, DuplicateProtectionOutcome outcome)
            {
                Pool = pool;
                Outcome = outcome;
            }

            /// <summary>The pool the selection roll is taken against.</summary>
            internal CardPool Pool { get; }

            /// <summary>What protection did, as reported on every card drawn from it.</summary>
            internal DuplicateProtectionOutcome Outcome { get; }
        }
    }
}
