using System;
using System.Collections.Generic;

namespace Fortuitous
{
    /// <summary>
    /// An ordered list of slots describing what a pack contains (ARCHITECTURE.md §4.1).
    /// </summary>
    public sealed class PackDefinition
    {
        private readonly PackSlot[] _slots;
        private readonly string[] _pityCounterKeys;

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
        }

        /// <summary>The pack's name, as it appears on results and in provenance.</summary>
        public string Name { get; }

        /// <summary>Slots in authoring order, which is also the order results are returned in (§4.3).</summary>
        public IReadOnlyList<PackSlot> Slots => _slots;

        /// <summary>
        /// The distinct pity counter keys this pack advances, in slot order (ARCHITECTURE.md §4.2).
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
        public IReadOnlyList<string> PityCounterKeys => _pityCounterKeys;

        /// <summary>Renders the pack as <c>Name (n slots)</c>.</summary>
        /// <returns>Text such as <c>Booster (11 slots)</c>.</returns>
        public override string ToString() => $"{Name} ({_slots.Length} slots)";

        /// <summary>
        /// Distinct counter keys in slot order. Slot order, not sorted order, because it is the
        /// order an author reading the pack would expect — and because nothing selects on it.
        /// </summary>
        private static string[] CollectPityCounterKeys(PackSlot[] slots)
        {
            var keys = new List<string>();

            for (var i = 0; i < slots.Length; i++)
            {
                var pity = slots[i].Upgrade?.Pity;

                if (pity is null || keys.Contains(pity.CounterKey, StringComparer.Ordinal))
                {
                    continue;
                }

                keys.Add(pity.CounterKey);
            }

            return keys.Count == 0 ? Array.Empty<string>() : keys.ToArray();
        }
    }
}
