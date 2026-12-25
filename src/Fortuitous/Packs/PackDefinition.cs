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
        /// The distinct pity counter keys this pack advances, in slot order — and within a slot,
        /// up its upgrade chain (ARCHITECTURE.md §4.2).
        /// </summary>
        /// <remarks>
        /// Exposed so a consumer can check, at load time, that the keys a pack expects are the
        /// keys their storage holds. A key that does not match reads as zero misses forever, and
        /// a guarantee that never arrives is indistinguishable from bad luck.
        /// <para>
        /// Core cannot validate this itself: an absent counter is legitimate — it is what a new
        /// player looks like — so the engine can never treat a missing key as an error. What it
        /// can do is make the mismatch <i>checkable</i>, which is the posture §3.2 already takes
        /// toward id stability.
        /// </para>
        /// </remarks>
        public IReadOnlyList<PityCounterKey> PityCounterKeys => _pityCounterKeys;

        /// <summary>Renders the pack as <c>Name (n slots)</c>.</summary>
        /// <returns>Text such as <c>Booster (11 slots)</c>.</returns>
        public override string ToString() => $"{Name} ({_slots.Length} slots)";

        /// <summary>
        /// Refuses a pack that could exhaust a without-replacement pool.
        /// </summary>
        /// <remarks>
        /// A pool that draws without replacement loses an entry per draw, so a pack with more
        /// slots than the pool has entries would eventually have nothing to draw. ARCHITECTURE
        /// §4.1 promises the mechanic "cannot fail", and this is what makes that literally true
        /// at runtime rather than approximately true.
        /// <para>
        /// <b>Why this is a build-time error and not a runtime degradation.</b> Duplicate
        /// protection has an analogous situation — a player who owns everything a slot could
        /// offer — and handles it at runtime by reporting
        /// <see cref="Fortuitous.Opening.DuplicateProtectionOutcome.Exhausted"/> and drawing anyway. That precedent
        /// deliberately does not transfer. Protection depends on the <i>player's collection</i>,
        /// which core cannot see until an opening happens; exhausting a without-replacement pool
        /// depends only on <i>content</i>, which is fully known here. A fact knowable at build
        /// time is reported at build time (§7.1), and doing so costs no public API — a runtime
        /// fallback would need a new provenance value, which is permanent once shipped.
        /// </para>
        /// <para>
        /// The count is an <b>upper bound</b>: an upgrade pool is only drawn from when the
        /// upgrade fires, so counting every slot that <i>could</i> reach the pool is
        /// conservative. Conservative is the right direction — it refuses a pack that might
        /// exhaust rather than one that certainly will. Upgrade chains make it looser still,
        /// since only one tier of a chain can supply a given draw, and that is the same
        /// direction of error.
        /// </para>
        /// </remarks>
        private static void ValidateWithoutReplacementPools(string name, PackSlot[] slots)
        {
            // Lookup only, never enumerated: the message below walks `slots` in order instead,
            // so nothing here can leak dictionary order into anything (§5.3 rule 2).
            var draws = new Dictionary<CardPool, int>();

            for (var i = 0; i < slots.Length; i++)
            {
                Count(draws, slots[i].Pool);

                // Every tier of the chain, not just the first: a tier deeper in is still a pool
                // this slot can draw from, so the upper bound has to include it.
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
        /// Distinct counter keys in slot order. Slot order, not sorted order, because it is the
        /// order an author reading the pack would expect — and because nothing selects on it.
        /// </summary>
        private static PityCounterKey[] CollectPityCounterKeys(PackSlot[] slots)
        {
            var keys = new List<PityCounterKey>();

            for (var i = 0; i < slots.Length; i++)
            {
                // Every tier of the chain carries its own rule and its own counter, so this
                // walks the chain rather than reading the first tier. Multi-tier upgrades are
                // the reason the plural in this method's name became load-bearing: a slot can
                // now advance two counters, and a consumer validating their storage against
                // this list would otherwise be handed only half of what the pack expects.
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
