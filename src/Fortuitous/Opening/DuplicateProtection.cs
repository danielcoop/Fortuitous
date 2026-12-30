using System;
using System.Collections.Generic;
using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Packs;

namespace Fortuitous.Opening
{
    /// <summary>
    /// How an opening should treat cards the player already owns (ARCHITECTURE.md §4.2).
    /// </summary>
    /// <remarks>
    /// A <b>context-reading policy</b>, not a pack property: whether a product softens duplicates
    /// is a decision about the player, and the same pack can be opened with and without it.
    /// It applies to every slot, and to the upgrade pool when an upgrade fires.
    /// <para>
    /// <b>It reshapes the pool, it does not retry the draw.</b> The candidate weights are
    /// adjusted once, before the selection roll, and exactly one selection roll is still
    /// consumed. Rejection sampling — drawing again until the card is new — would skew the
    /// authored weights in ways the author never wrote down, which is the same objection §4.1
    /// raises against cross-slot constraints.
    /// </para>
    /// <para>
    /// It can never fail. When every candidate is already owned there is nothing to prefer, so
    /// the original pool is drawn from and the result is marked
    /// <see cref="DuplicateProtectionOutcome.Exhausted"/> — a duplicate that the provenance can
    /// explain, rather than an exception.
    /// </para>
    /// <para>
    /// <b>A limited printing is never a duplicate</b> (§2.4): owning #47 does not make #48 a
    /// repeat, so an owned one is treated as new for as long as the pool holds something new. Once
    /// everything in the pool is owned it is exhausted like any other. Without that, a player who
    /// had finished the ordinary cards would be handed the limited one in every pack.
    /// </para>
    /// <para>
    /// Reweighting changes a pool's total weight, and therefore the bound handed to the random
    /// source. That is expected: the context is an input to the pure function, so the same seed
    /// under a different collection is a different opening.
    /// </para>
    /// </remarks>
    public sealed class DuplicateProtection
    {
        private DuplicateProtection(DuplicateProtectionMode mode, uint factor)
        {
            Mode = mode;
            Factor = factor;
        }

        /// <summary>Duplicates are not treated specially. The default.</summary>
        public static DuplicateProtection None { get; } =
            new DuplicateProtection(DuplicateProtectionMode.None, 0);

        /// <summary>
        /// Owned printings are removed from the pool entirely, so a slot yields something new
        /// whenever anything new remains. The strongest form, and the most visible to players.
        /// </summary>
        public static DuplicateProtection ExcludeOwned { get; } =
            new DuplicateProtection(DuplicateProtectionMode.ExcludeOwned, 0);

        /// <summary>
        /// Unowned printings are made <paramref name="factor"/> times as likely as owned ones —
        /// a nudge rather than a guarantee, which keeps duplicates possible and the chase intact.
        /// </summary>
        public static DuplicateProtection PreferNew(uint factor)
        {
            if (factor < 2)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(factor),
                    "Factor must be at least 2. A factor of 1 changes nothing — use DuplicateProtection.None.");
            }

            return new DuplicateProtection(DuplicateProtectionMode.PreferNew, factor);
        }

        /// <summary>Which policy is in force.</summary>
        public DuplicateProtectionMode Mode { get; }

        /// <summary>The multiplier applied to unowned printings; zero unless <see cref="Mode"/> is PreferNew.</summary>
        public uint Factor { get; }

        /// <summary>Describes the policy for diagnostics.</summary>
        /// <returns><c>none</c>, <c>exclude owned</c>, or <c>prefer new xN</c>.</returns>
        public override string ToString()
        {
            return Mode switch
            {
                DuplicateProtectionMode.ExcludeOwned => "exclude owned",
                DuplicateProtectionMode.PreferNew => $"prefer new x{Factor}",
                _ => "none",
            };
        }

        /// <summary>
        /// Produces the pool this draw should actually use. Walks the source pool's entries in
        /// authoring order, so the reshaped pool is ordered exactly as the original was (§5.3).
        /// </summary>
        internal CardPool Apply(CardPool pool, OwnedCards owned, out DuplicateProtectionOutcome outcome)
        {
            if (Mode == DuplicateProtectionMode.None)
            {
                outcome = DuplicateProtectionOutcome.NotApplied;
                return pool;
            }

            var entries = pool.Entries;
            var ownedCount = 0;
            var duplicateCount = 0;

            for (var i = 0; i < entries.Count; i++)
            {
                if (owned.Owns(entries[i].Card.Id))
                {
                    ownedCount++;
                }

                if (IsDuplicate(entries[i].Card, owned))
                {
                    duplicateCount++;
                }
            }

            if (ownedCount == entries.Count)
            {
                // Nothing here is new. Excluding would leave no card, or only limited ones, which
                // would then come out of every pack; so both modes draw from the pool as authored.
                outcome = DuplicateProtectionOutcome.Exhausted;
                return pool;
            }

            if (duplicateCount == 0)
            {
                // Nothing to protect against; the authored pool already is the answer.
                outcome = DuplicateProtectionOutcome.NotApplied;
                return pool;
            }

            outcome = DuplicateProtectionOutcome.Applied;

            return Mode == DuplicateProtectionMode.ExcludeOwned
                ? Excluding(pool, owned, entries.Count - duplicateCount)
                : Reweighting(pool, owned);
        }

        /// <summary>
        /// Whether another copy would only repeat what the player has. Keyed on limited rather than
        /// on tracked: where there is no number, a second copy really is just another copy.
        /// </summary>
        private static bool IsDuplicate(CardDefinition card, OwnedCards owned) =>
            owned.Owns(card.Id) && !(card.PrintRun is { IsLimited: true });

        private static CardPool Excluding(CardPool pool, OwnedCards owned, int remaining)
        {
            var entries = pool.Entries;
            var kept = new List<PoolEntry>(remaining);

            for (var i = 0; i < entries.Count; i++)
            {
                if (!IsDuplicate(entries[i].Card, owned))
                {
                    kept.Add(entries[i]);
                }
            }

            return new CardPool(pool.Name, kept);
        }

        private CardPool Reweighting(CardPool pool, OwnedCards owned)
        {
            var entries = pool.Entries;
            var adjusted = new List<PoolEntry>(entries.Count);

            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];

                if (IsDuplicate(entry.Card, owned))
                {
                    adjusted.Add(entry);
                    continue;
                }

                var scaled = (ulong)entry.Weight * Factor;

                if (scaled > uint.MaxValue)
                {
                    throw new InvalidOperationException(
                        $"Preferring new cards {Factor}x overflows the weight of '{entry.Card.Id}' " +
                        $"({entry.Weight}) in pool '{pool.Name}'. Lower the factor or the authored weights.");
                }

                adjusted.Add(new PoolEntry(entry.Card, (uint)scaled));
            }

            return new CardPool(pool.Name, adjusted);
        }
    }
}
