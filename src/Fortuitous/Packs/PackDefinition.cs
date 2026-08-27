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
        }

        public string Name { get; }

        /// <summary>Slots in authoring order, which is also the order results are returned in (§4.3).</summary>
        public IReadOnlyList<PackSlot> Slots => _slots;

        public override string ToString() => $"{Name} ({_slots.Length} slots)";
    }
}
