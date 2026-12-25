using System;
using System.Collections.Generic;
using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Packs;
using Fortuitous.Randomness;

namespace Fortuitous.Opening
{
    /// <summary>
    /// Opens packs. Opening is a pure function of <c>(pack, context, rng)</c> (ARCHITECTURE.md §4.2).
    /// </summary>
    /// <remarks>
    /// <b>Draw order is part of the determinism contract.</b> For each slot in authoring order:
    /// one upgrade roll per tier of the slot's upgrade chain that is <i>reached</i>, from the
    /// bottom up, then the selection roll. Reordering these, or consuming a draw where the
    /// contract says none is taken, shifts every subsequent value and changes results for the
    /// same seed.
    /// <para>
    /// <b>A tier is reached when the tier below it fires</b>, so a slot with a chain consumes a
    /// variable number of upgrade rolls — between one and the chain's depth. That is
    /// deterministic given the same inputs, which is what the contract asks; it is not the same
    /// as consuming a draw conditionally on an outcome the engine has <i>already</i> decided,
    /// which is what the pity rule below must not do. A slot with a single upgrade consumes
    /// exactly one roll, as it always has, so nothing authored before chains existed changes.
    /// </para>
    /// <para>
    /// <b>Pity, duplicate protection and without-replacement pools all consume no draws.</b> A
    /// pity rule overrides an upgrade roll that has already happened; duplicate protection and
    /// without-replacement both reshape the pool before the single selection roll. Each changes
    /// what a draw <i>means</i>, never how many are taken — which is why adding them left the
    /// draw order above untouched.
    /// </para>
    /// <para>
    /// <b>Reshaping order within a slot is fixed:</b> remove what this pack has already drawn
    /// (when the pool draws without replacement), then apply duplicate protection, then take the
    /// one selection roll. The two reshaping steps commute arithmetically — removal filters
    /// entries and protection scales them, both per entry — but the order still matters for what
    /// gets <i>reported</i>: protection's "exhausted" means "every card still available is one
    /// you own", which is only the right question once the unavailable ones are gone.
    /// </para>
    /// <para>
    /// <b>Reshaping is done once per pool, not once per slot.</b> Duplicate protection's output
    /// depends only on the pool, the policy and the ownership snapshot, none of which move
    /// during an opening, so slots sharing a pool share its reshaped form — the change ROADMAP
    /// M7 made on M6's measurement. Without-replacement pools are excluded by construction,
    /// because theirs is the one reshape that legitimately differs per draw.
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

            // All four are keyed by object identity and are read-only lookups; none of them
            // orders anything (§5.3 rule 2).
            Dictionary<PityCounterKey, uint>? pityUpdates = null;
            Dictionary<CardPool, OwnedCards>? ownedByPool = null;

            // The reshaped pool duplicate protection produced for each pool, so slots sharing a
            // pool reshape it once between them rather than once each (ARCHITECTURE.md §10,
            // ROADMAP M7). Without-replacement pools are deliberately absent — see ProtectedForm.
            Dictionary<CardPool, ProtectedPool>? protectedByPool = null;

            // What this pack has already taken from each without-replacement pool. Per-opening
            // and local: a CardPool is immutable and shared across every opening that draws from
            // it, so the pool itself must never learn that one pack has consumed part of it.
            Dictionary<CardPool, List<CardId>>? takenByPool = null;

            // The replay record (§5.4). Ordered lists, appended as the opening reads things, so
            // the record's order is the order the engine actually asked in.
            var ownership = new List<PoolOwnership>();
            var countersRead = new List<(PityCounterKey CounterKey, uint Misses)>();

            for (var i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                var pool = slot.Pool;
                var upgradeSource = UpgradeSource.None;
                var upgradeTier = 0;

                // The upgrade chain, walked from the bottom. A tier is rolled only once the
                // tier below it has fired, which is what makes each tier's odds relative to the
                // one below — "1 in 25 mythics", the way an odds sheet writes it. A slot
                // therefore consumes one upgrade roll per tier *reached*, and the loop stops at
                // the first tier that does not fire.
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
                        // Not cacheable, and the one place M5.1 and M7 genuinely meet: this
                        // slot's pool already differs from the last slot's, because the last
                        // slot removed the card it drew. Reshaping is per draw here, not per
                        // pool, and a cache that failed to notice would hand slot two a pool
                        // still containing slot one's card.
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

                // Provenance names the authored pool, not the reshaped one: the reshaped pool is
                // an artefact of this opening's context, and the outcome flag already records it.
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
        /// Consumes one tier's upgrade roll and applies its pity rule, advancing the counter.
        /// </summary>
        /// <remarks>
        /// The roll is consumed whether or not a pity rule is about to override it. Skipping it
        /// when the outcome is already decided would shift every later draw in the sequence.
        /// <para>
        /// Called once per tier reached. A tier that is never reached is never attempted, so its
        /// counter does not move — which is the "attempts, not packs" rule of §4.2 applied to a
        /// chain: a second tier guaranteed at 30 is guaranteed on the thirtieth time the slot
        /// reaches it, not the thirtieth pack.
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

        /// <summary>
        /// The pool minus whatever this pack has already drawn from it (ARCHITECTURE.md §4.1).
        /// </summary>
        /// <remarks>
        /// Walks the pool's own entries in authoring order, so the reduced pool is ordered
        /// exactly as the original was (§5.3) — the same discipline
        /// <see cref="DuplicateProtection"/> follows for the same reason.
        /// <para>
        /// <b>Removal, never rejection.</b> The alternative — draw, notice a repeat, draw again —
        /// would consume a variable number of values and shift every later draw in the sequence,
        /// and it is the rejection sampling §4.1 excludes on the grounds that it skews the
        /// weights the author wrote down. Removing first means the single roll is taken against
        /// a smaller total, and the remaining odds are exactly the authored ones renormalised
        /// over what is left.
        /// </para>
        /// <para>
        /// Cannot empty the pool: <see cref="PackDefinition"/> refuses at build time any pack
        /// with more slots reaching a pool than the pool has entries.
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

                // A linear scan of a list bounded by the pack's slot count, not a set lookup:
                // the list is tiny, and it keeps the whole path free of hashed iteration.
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
        /// The reshaped pool duplicate protection produces for <paramref name="pool"/>, built
        /// once per opening and handed to every later slot drawing from the same pool
        /// (ARCHITECTURE.md §10, ROADMAP M7).
        /// </summary>
        /// <remarks>
        /// <b>It returns the pool the uncached code would have built, not an approximation of
        /// it.</b> Reshaping is a pure function of the pool, the policy, and what the player
        /// owns of that pool — and none of those three can move during an opening. The pool is
        /// immutable, the policy arrives on the context, and ownership is the single bulk read
        /// of §6, taken before the first slot and never updated with what the pack itself drew.
        /// So the second slot's reshape had no new information to work from, which is what makes
        /// this a cache rather than a behaviour change. The golden files are the check: they pin
        /// whole pack outcomes under a protected, non-empty context, and a diff there means this
        /// is wrong.
        /// <para>
        /// <b>Without-replacement pools never reach here</b>, and that is the one genuine
        /// interaction between M5.1 and M7. Such a pool shrinks after every draw, so its
        /// reshaped form is per draw rather than per opening; caching it would serve the second
        /// slot a pool still holding the card the first slot took — a correctness bug wearing a
        /// performance change's clothes. The caller keeps them apart by asking
        /// <see cref="CardPool.DrawsWithoutReplacement"/>, which is a property of the pool
        /// itself and so cannot drift per slot.
        /// </para>
        /// <para>
        /// The outcome is cached alongside the pool because it is derived from the same three
        /// inputs. Recomputing it would be the one place a cached pool and a fresh verdict could
        /// disagree.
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

        /// <summary>What duplicate protection made of one pool: the pool to draw from, and the
        /// outcome describing it.</summary>
        /// <remarks>
        /// The two travel together because they are produced together and cached together. A
        /// struct rather than a tuple only so the fields have names at the point of use.
        /// </remarks>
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
