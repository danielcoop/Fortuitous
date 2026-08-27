using System;
using System.Collections.Generic;

namespace Fortuitous
{
    /// <summary>
    /// Code-first authoring for packs and their pools (ARCHITECTURE.md §4.1).
    /// </summary>
    /// <remarks>
    /// Pools are built from a catalogue by filtering on rarity, so pool membership is resolved
    /// once here rather than during opening.
    /// </remarks>
    public sealed class PackDefinitionBuilder
    {
        private readonly List<PackSlot> _slots = new List<PackSlot>();
        private readonly Catalogue _catalogue;
        private readonly string _name;

        public PackDefinitionBuilder(Catalogue catalogue, string name)
        {
            _catalogue = catalogue ?? throw new ArgumentNullException(nameof(catalogue));
            _name = name ?? throw new ArgumentNullException(nameof(name));
        }

        /// <summary>
        /// Builds an equal-weight pool of every printing carrying the given rarity label.
        /// </summary>
        /// <remarks>
        /// Rarity is a label, so this filter is exact-match. Comparison filters over the rarity
        /// ladder arrive with M2.
        /// </remarks>
        public CardPool PoolByRarity(string rarity, uint weight = 1)
        {
            var label = new Rarity(rarity);
            var cards = _catalogue.Cards;
            var entries = new List<PoolEntry>();

            // Iterate the catalogue's authoring-ordered card list, never a dictionary (§5.3).
            for (var i = 0; i < cards.Count; i++)
            {
                if (cards[i].Rarity == label)
                {
                    entries.Add(new PoolEntry(cards[i], weight));
                }
            }

            if (entries.Count == 0)
            {
                throw new ArgumentException($"No cards in the catalogue have rarity '{rarity}'.", nameof(rarity));
            }

            return new CardPool(rarity, entries);
        }

        /// <summary>Builds a pool from explicitly named printings and weights.</summary>
        public CardPool Pool(string name, params (string CardId, uint Weight)[] entries)
        {
            if (entries is null || entries.Length == 0)
            {
                throw new ArgumentException($"Pool '{name}' must contain at least one entry.", nameof(entries));
            }

            var built = new List<PoolEntry>(entries.Length);

            for (var i = 0; i < entries.Length; i++)
            {
                var id = new CardId(entries[i].CardId);

                if (!_catalogue.TryGetCard(id, out var card))
                {
                    throw new ArgumentException($"Pool '{name}' references unknown card '{id}'.", nameof(entries));
                }

                built.Add(new PoolEntry(card, entries[i].Weight));
            }

            return new CardPool(name, built);
        }

        public PackDefinitionBuilder AddSlot(string name, CardPool pool, SlotUpgrade? upgrade = null)
        {
            _slots.Add(new PackSlot(name, pool, upgrade));
            return this;
        }

        /// <summary>Adds <paramref name="count"/> identical slots, e.g. six common slots.</summary>
        public PackDefinitionBuilder AddSlots(int count, string name, CardPool pool, SlotUpgrade? upgrade = null)
        {
            if (count <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), "Slot count must be greater than zero.");
            }

            for (var i = 0; i < count; i++)
            {
                _slots.Add(new PackSlot(name, pool, upgrade));
            }

            return this;
        }

        public PackDefinition Build() => new PackDefinition(_name, _slots);
    }
}
