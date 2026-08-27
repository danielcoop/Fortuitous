using System;
using System.Collections.Generic;

namespace Fortuitous
{
    /// <summary>
    /// A publisher-side grouping of card printings, fixed at authoring time.
    /// </summary>
    /// <remarks>
    /// Distinct from a player's collection, which is mutable, per-player, and owned entirely
    /// by the consumer (ARCHITECTURE.md §6).
    /// </remarks>
    public sealed class SetDefinition
    {
        public SetDefinition(SetId id, string name, IReadOnlyList<CardDefinition> cards)
        {
            if (!id.HasValue)
            {
                throw new ArgumentException("Set id must be initialised.", nameof(id));
            }

            Id = id;
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Cards = cards ?? throw new ArgumentNullException(nameof(cards));
        }

        public SetId Id { get; }

        public string Name { get; }

        /// <summary>Cards in authoring order. Ordering is stable and load-bearing (ARCHITECTURE.md §5.3).</summary>
        public IReadOnlyList<CardDefinition> Cards { get; }

        public override string ToString() => $"{Name} ({Id})";
    }
}
