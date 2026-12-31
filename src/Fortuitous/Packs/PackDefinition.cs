using System;
using System.Collections.Generic;

namespace Fortuitous.Packs
{
    /// <summary>
    /// An ordered list of slots describing what a pack contains (ARCHITECTURE.md §4.1).
    /// </summary>
    public sealed class PackDefinition
    {
        private readonly PackSlot[] _slots;
        private readonly PityCounterKey[] _pityCounterKeys;

        /// <summary>Creates a pack from its slots, in the order they are opened and returned.</summary>
        /// <param name="name">The pack's name, used in provenance and diagnostics.</param>
        /// <param name="slots">At least one slot, in authoring order.</param>
        /// <exception cref="ArgumentNullException"><paramref name="name"/> or <paramref name="slots"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="slots"/> is empty.</exception>
        public PackDefinition(string name, IReadOnlyList<PackSlot> slots)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));

            if (slots is null)
            {
                throw new ArgumentNullException(nameof(slots));
            }

            if (slots.Count == 0)
            {
                throw new ArgumentException($"Pack '{name}' must contain at least one slot.", nameof(slots));
            }

            _slots = new PackSlot[slots.Count];
            for (var i = 0; i < slots.Count; i++)
            {
                _slots[i] = slots[i];
            }

            _pityCounterKeys = CollectPityCounterKeys(_slots);

            ValidateWithoutReplacementPools(name, _slots);
        }

        /// <summary>The pack's name, as it appears on results and in provenance.</summary>
        public string Name { get; }

        /// <summary>Slots in authoring order, which is also the order results are returned in (§4.3).</summary>
        public IReadOnlyList<PackSlot> Slots => _slots;

        /// <summary>
        /// The distinct pity counter keys this pack advances, in slot order, and within a slot from
        /// the lowest upgrade tier up (ARCHITECTURE.md §4.2).
        /// </summary>
        /// <remarks>
        /// Use it to check at load time that your storage holds the keys the pack expects. A key
        /// that does not match always reads as zero misses, so the guarantee never arrives.
        /// <para>
        /// Core cannot check this for you, because a new player has no counters either.
        /// </para>
        /// </remarks>
        public IReadOnlyList<PityCounterKey> PityCounterKeys => _pityCounterKeys;

        /// <summary>Renders the pack as <c>Name (n slots)</c>.</summary>
        /// <returns>Text such as <c>Booster (11 slots)</c>.</returns>
        public override string ToString() => $"{Name} ({_slots.Length} slots)";

        /// <summary>
        /// Refuses a pack that could run out of cards in a pool without replacement.
        /// </summary>
        /// <remarks>
        /// Such a pool loses an entry per draw, so with more slots than entries it would have
        /// nothing left to draw. ARCHITECTURE §4.1 promises that this cannot happen during an
        /// opening.
        /// <para>
        /// <b>It is an error at build time</b>, because it depends only on the content, which is
        /// fully known here (§7.1). A player who owns everything a slot could offer is different:
        /// that depends on the collection, so it is handled during the opening and reported as
        /// <see cref="Fortuitous.Opening.DuplicateProtectionOutcome.Exhausted"/>.
        /// </para>
        /// <para>
        /// The count is an <b>upper bound</b>. It includes every slot and upgrade tier that
        /// <i>could</i> reach the pool, although only one tier of a chain supplies a given draw. It
        /// may therefore refuse a pack that would rarely run out.
        /// </para>
        /// </remarks>
        private static void ValidateWithoutReplacementPools(string name, PackSlot[] slots)
        {
            // Only looked up, never enumerated. The message below follows `slots` in order (§5.3
            // rule 2).
            var draws = new Dictionary<CardPool, int>();

            for (var i = 0; i < slots.Length; i++)
            {
                Count(draws, slots[i].Pool);

                // Every tier of the chain counts, because the slot can draw from any of them.
                for (var tier = slots[i].Upgrade; tier is not null; tier = tier.Upgrade)
                {
                    Count(draws, tier.Pool);
                }
            }

            for (var i = 0; i < slots.Length; i++)
            {
                Check(name, draws, slots[i].Pool);

                for (var tier = slots[i].Upgrade; tier is not null; tier = tier.Upgrade)
                {
                    Check(name, draws, tier.Pool);
                }
            }
        }

        private static void Count(Dictionary<CardPool, int> draws, CardPool pool)
        {
            if (!pool.DrawsWithoutReplacement)
            {
                return;
            }

            draws.TryGetValue(pool, out var count);
            draws[pool] = count + 1;
        }

        private static void Check(string name, Dictionary<CardPool, int> draws, CardPool pool)
        {
            if (!pool.DrawsWithoutReplacement || !draws.TryGetValue(pool, out var count))
            {
                return;
            }

            if (count > pool.Entries.Count)
            {
                throw new ArgumentException(
                    $"Pack '{name}' has {count} slot(s) that can draw from pool '{pool.Name}', which draws " +
                    $"without replacement and holds only {pool.Entries.Count} entr(y/ies). The pool would run " +
                    "out. Add entries, use fewer slots, or let the pool draw with replacement.");
            }
        }

        /// <summary>
        /// Distinct counter keys in slot order, which is the order an author reading the pack would
        /// expect.
        /// </summary>
        private static PityCounterKey[] CollectPityCounterKeys(PackSlot[] slots)
        {
            var keys = new List<PityCounterKey>();

            for (var i = 0; i < slots.Length; i++)
            {
                // Every tier of the chain can have its own counter, so this walks the whole chain.
                for (var tier = slots[i].Upgrade; tier is not null; tier = tier.Upgrade)
                {
                    var pity = tier.Pity;

                    if (pity is null || keys.Contains(pity.CounterKey))
                    {
                        continue;
                    }

                    keys.Add(pity.CounterKey);
                }
            }

            return keys.Count == 0 ? Array.Empty<PityCounterKey>() : keys.ToArray();
        }
    }
}
