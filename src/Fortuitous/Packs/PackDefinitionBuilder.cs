using System;
using System.Collections.Generic;
using Fortuitous.Cards;

namespace Fortuitous.Packs
{
    /// <summary>
    /// Code-first authoring for packs and their pools (ARCHITECTURE.md §4.1).
    /// </summary>
    /// <remarks>
    /// Pools are built from a catalogue by filtering, so pool membership is resolved once here
    /// rather than during opening.
    /// <para>
    /// <b>Scope pools to a set.</b> A pack belongs to a product, and a catalogue holds every
    /// set a game has ever shipped. A filter with no <see cref="CardFilter.FromSet"/> matches
    /// across all of them, which is invisible while only one set is loaded and wrong the moment
    /// a second arrives.
    /// </para>
    /// </remarks>
    public sealed class PackDefinitionBuilder
    {
        private readonly List<PackSlot> _slots = new List<PackSlot>();
        private readonly Catalogue _catalogue;
        private readonly string _name;

        /// <summary>Starts a pack over a validated catalogue.</summary>
        /// <param name="catalogue">The catalogue pools are built from.</param>
        /// <param name="name">The pack's name.</param>
        /// <exception cref="ArgumentNullException">Either argument is null.</exception>
        public PackDefinitionBuilder(Catalogue catalogue, string name)
        {
            _catalogue = catalogue ?? throw new ArgumentNullException(nameof(catalogue));
            _name = name ?? throw new ArgumentNullException(nameof(name));
        }

        /// <summary>
        /// Builds an equal-weight pool of every printing the filter matches, in catalogue
        /// authoring order.
        /// </summary>
        public CardPool Pool(string name, CardFilter filter, uint weight = 1)
        {
            if (filter is null)
            {
                throw new ArgumentNullException(nameof(filter));
            }

            return new CardPoolBuilder(_catalogue, name).AddAll(filter, weight).Build();
        }

        /// <summary>Builds a pool from explicitly named printings and weights.</summary>
        public CardPool Pool(string name, params (CardId CardId, uint Weight)[] entries)
        {
            if (entries is null || entries.Length == 0)
            {
                throw new ArgumentException($"Pool '{name}' must contain at least one entry.", nameof(entries));
            }

            var builder = new CardPoolBuilder(_catalogue, name);

            for (var i = 0; i < entries.Length; i++)
            {
                builder.Add(entries[i].CardId, entries[i].Weight);
            }

            return builder.Build();
        }

        /// <summary>
        /// Starts a pool authored entry by entry — mixed weights, or <c>1 in N</c> odds with a
        /// remainder (ARCHITECTURE.md §4.4).
        /// </summary>
        public CardPoolBuilder PoolBuilder(string name) => new CardPoolBuilder(_catalogue, name);

        /// <summary>Appends one slot to the pack.</summary>
        /// <param name="name">The slot's name, as it appears in provenance.</param>
        /// <param name="pool">The pool the slot draws from when no upgrade fires.</param>
        /// <param name="upgrade">The optional upgrade rule.</param>
        /// <returns>This builder, for chaining.</returns>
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

        /// <summary>Produces the pack from the slots added so far.</summary>
        /// <returns>The finished <see cref="PackDefinition"/>.</returns>
        /// <exception cref="ArgumentException">No slots have been added.</exception>
        public PackDefinition Build() => new PackDefinition(_name, _slots);
    }
}
