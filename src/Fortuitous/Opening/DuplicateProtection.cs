using System;
using System.Collections.Generic;
using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Packs;

namespace Fortuitous.Opening
{
    /// <summary>
    /// How an opening treats cards the player already owns (ARCHITECTURE.md §4.2).
    /// </summary>
    /// <remarks>
    /// This is a policy on the <b>opening</b>, not on the pack, so the same pack can be opened with
    /// and without it. It applies to every slot, and to the upgrade pool when an upgrade fires.
    /// <para>
    /// <b>It reshapes the pool and never redraws.</b> The weights are adjusted once, before the
    /// selection roll, and one selection roll is still taken. Drawing again until the card is new
    /// would skew the authored weights in ways the author never wrote down.
    /// </para>
    /// <para>
    /// It cannot fail. When the player already owns every candidate, the original pool is used and
    /// the result is marked <see cref="DuplicateProtectionOutcome.Exhausted"/>.
    /// </para>
    /// <para>
    /// <b>A limited printing is never a duplicate</b> (§2.4): owning #47 does not make #48 a
    /// repeat, so an owned one counts as new for as long as the pool holds something new. Once
    /// everything in the pool is owned it is exhausted like any other. Without that rule, a player
    /// who had finished the ordinary cards would get the limited one in every pack.
    /// </para>
    /// <para>
    /// Changing the weights changes the pool's total, and so the bound given to the random source.
    /// The same seed with a different collection is therefore a different opening.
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
        /// Owned printings are removed from the pool, so a slot gives something new for as long as
        /// anything new remains.
        /// </summary>
        public static DuplicateProtection ExcludeOwned { get; } =
            new DuplicateProtection(DuplicateProtectionMode.ExcludeOwned, 0);

        /// <summary>
        /// Unowned printings are made <paramref name="factor"/> times as likely as owned ones.
        /// Duplicates are still possible.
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
        /// Returns the pool this draw should use. It keeps the original pool's entry order (§5.3).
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
                // Nothing here is a duplicate, so the authored pool is already right.
                outcome = DuplicateProtectionOutcome.NotApplied;
                return pool;
            }

            outcome = DuplicateProtectionOutcome.Applied;

            return Mode == DuplicateProtectionMode.ExcludeOwned
                ? Excluding(pool, owned, entries.Count - duplicateCount)
                : Reweighting(pool, owned);
        }

        /// <summary>
        /// Whether another copy would only repeat what the player has. Only a limited printing is
        /// exempt: a second copy of an unlimited one is just another copy.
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
