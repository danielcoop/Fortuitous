using System;
using System.Collections.Generic;

namespace Fortuitous.Cards
{
    /// <summary>
    /// Code-first authoring for a <see cref="Catalogue"/> (ARCHITECTURE.md §2, §7.1).
    /// </summary>
    /// <remarks>
    /// Authoring order is preserved throughout and is load-bearing: it determines pool ordering,
    /// which the determinism contract depends on (§5.3).
    /// </remarks>
    public sealed class CatalogueBuilder
    {
        private readonly List<SetDefinition> _sets = new List<SetDefinition>();
        private RarityLadder _rarityLadder = RarityLadder.Empty;

        /// <summary>
        /// Declares the rarity ordering, least to most rare. Tiers omitted here are unranked and
        /// never satisfy a comparison filter (§2.5).
        /// </summary>
        public CatalogueBuilder WithRarityLadder(params string[] ascending)
        {
            if (ascending is null)
            {
                throw new ArgumentNullException(nameof(ascending));
            }

            var rarities = new Rarity[ascending.Length];
            for (var i = 0; i < ascending.Length; i++)
            {
                rarities[i] = new Rarity(ascending[i]);
            }

            _rarityLadder = new RarityLadder(rarities);
            return this;
        }

        /// <summary>
        /// Declares the rarity ordering, least to most rare, from tiers a consumer keeps as
        /// <see cref="Rarity"/> constants rather than repeating as strings.
        /// </summary>
        /// <exception cref="ArgumentException">A tier is default-constructed.</exception>
        public CatalogueBuilder WithRarityLadder(params Rarity[] ascending)
        {
            if (ascending is null)
            {
                throw new ArgumentNullException(nameof(ascending));
            }

            _rarityLadder = new RarityLadder(ascending);
            return this;
        }

        /// <summary>Adds a set, configured through a nested builder.</summary>
        /// <param name="id">The set id.</param>
        /// <param name="name">The set's display name.</param>
        /// <param name="configure">Adds the set's printings, in authoring order.</param>
        /// <returns>This builder, for chaining.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="configure"/> is null.</exception>
        public CatalogueBuilder AddSet(string id, string name, Action<SetBuilder> configure)
        {
            if (configure is null)
            {
                throw new ArgumentNullException(nameof(configure));
            }

            var setId = new SetId(id);
            var builder = new SetBuilder(setId, name);
            configure(builder);
            _sets.Add(builder.Build());
            return this;
        }

        /// <summary>Validates the content and produces an immutable catalogue.</summary>
        /// <exception cref="CatalogueValidationException">Content violates a load-time invariant.</exception>
        public Catalogue Build() => new Catalogue(_sets, _rarityLadder);
    }
}
