using System;
using System.Collections.Generic;

namespace Fortuitous.Cards
{
    /// <summary>
    /// A group of card printings released together, fixed when the content is authored.
    /// </summary>
    /// <remarks>
    /// This is not a player's collection, which changes, belongs to one player, and is stored by
    /// you (ARCHITECTURE.md §6).
    /// </remarks>
    public sealed class SetDefinition
    {
        /// <summary>Creates a set from its identity and its cards in authoring order.</summary>
        /// <param name="id">The set's id. Must be initialised.</param>
        /// <param name="name">The display name.</param>
        /// <param name="cards">The printings, in authoring order, which selection follows.</param>
        /// <exception cref="ArgumentException"><paramref name="id"/> is
        /// default-constructed.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="name"/> or
        /// <paramref name="cards"/> is null.</exception>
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

        /// <summary>The set's id.</summary>
        public SetId Id { get; }

        /// <summary>The display name. Never used for identity or comparison.</summary>
        public string Name { get; }

        /// <summary>
        /// Cards in authoring order. The determinism contract depends on this order
        /// (ARCHITECTURE.md §5.3).
        /// </summary>
        public IReadOnlyList<CardDefinition> Cards { get; }

        /// <summary>Renders the set as <c>Name (id)</c>.</summary>
        /// <returns>Text such as <c>Emberfall (emberfall)</c>.</returns>
        public override string ToString() => $"{Name} ({Id})";
    }
}
