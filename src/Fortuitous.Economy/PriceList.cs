using System;
using System.Collections.Generic;
using System.Linq;
using Fortuitous.Packs;

namespace Fortuitous.Economy
{
    /// <summary>What every pack costs. Build one at start-up with <see cref="PriceListBuilder"/> and share it.</summary>
    public sealed class PriceList
    {
        private readonly Dictionary<string, PackPriceBuilder> _packs;
        private readonly Dictionary<FreePackId, FreePackRule> _rules;

        internal PriceList(Dictionary<string, PackPriceBuilder> packs, Dictionary<FreePackId, FreePackRule> rules)
        {
            _packs = packs;
            _rules = rules;
        }

        /// <summary>Says what opening a pack would cost, without taking anything.</summary>
        /// <param name="purse">What the player has.</param>
        /// <param name="pack">The pack.</param>
        /// <param name="now">
        /// The time, from your server. Never one the player's device supplied: moving its clock forward
        /// would give free packs.
        /// </param>
        /// <returns>The quote.</returns>
        /// <exception cref="ArgumentNullException">The purse or the pack is null.</exception>
        /// <exception cref="ArgumentException">The list has no price for this pack.</exception>
        public PackQuote Quote(Purse purse, PackDefinition pack, DateTimeOffset now)
        {
            if (purse is null)
            {
                throw new ArgumentNullException(nameof(purse));
            }

            var terms = TermsFor(pack);
            var free = Free(purse, terms, now);
            return new PackQuote(free?.Supply.Count ?? 0, free?.NextAt, terms.Prices.ToArray(), terms.Bundles.ToArray());
        }

        internal PackPriceBuilder TermsFor(PackDefinition pack)
        {
            if (pack is null)
            {
                throw new ArgumentNullException(nameof(pack));
            }

            return _packs.TryGetValue(pack.Name, out var terms)
                ? terms
                : throw new ArgumentException($"The price list has no price for '{pack.Name}'.", nameof(pack));
        }

        internal FreePackRule? RuleFor(PackPriceBuilder terms) => terms.FreeId is { } id ? _rules[id] : null;

        internal (FreePackSupply Supply, DateTimeOffset? NextAt)? Free(Purse purse, PackPriceBuilder terms, DateTimeOffset now)
        {
            if (!(RuleFor(terms) is { } rule) || !(terms.FreeId is { } id))
            {
                return null;
            }

            return rule.At(purse.SupplyOf(id) ?? new FreePackSupply(id, rule.Limit, now), now);
        }
    }
}
