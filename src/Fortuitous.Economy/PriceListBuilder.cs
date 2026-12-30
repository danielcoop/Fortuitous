using System;
using System.Collections.Generic;
using System.Linq;
using Fortuitous.Packs;

namespace Fortuitous.Economy
{
    /// <summary>Writes a <see cref="PriceList"/>.</summary>
    public sealed class PriceListBuilder
    {
        private readonly Dictionary<string, PackPriceBuilder> _packs = new Dictionary<string, PackPriceBuilder>(StringComparer.Ordinal);
        private readonly Dictionary<FreePackId, FreePackRule> _rules = new Dictionary<FreePackId, FreePackRule>();

        /// <summary>Declares a supply of free packs, for one pack or several to use.</summary>
        /// <param name="id">Its name.</param>
        /// <param name="rule">How it comes back.</param>
        /// <returns>This builder, for chaining.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="rule"/> is null.</exception>
        /// <exception cref="ArgumentException">The id is a default value or already declared.</exception>
        public PriceListBuilder FreePacks(FreePackId id, FreePackRule rule)
        {
            if (rule is null)
            {
                throw new ArgumentNullException(nameof(rule));
            }

            if (!id.HasValue || !_rules.TryAdd(id, rule))
            {
                throw new ArgumentException($"Free packs '{id}' are blank or already declared.", nameof(id));
            }

            return this;
        }

        /// <summary>Says what a pack costs: a free supply, prices, bundles, or any mix of them.</summary>
        /// <param name="pack">The pack. It is known by its name.</param>
        /// <param name="terms">Declares the cost.</param>
        /// <returns>This builder, for chaining.</returns>
        /// <exception cref="ArgumentNullException">Either argument is null.</exception>
        /// <exception cref="ArgumentException">
        /// A pack of this name is already priced, or nothing was declared for this one.
        /// </exception>
        public PriceListBuilder Pack(PackDefinition pack, Action<PackPriceBuilder> terms)
        {
            if (pack is null)
            {
                throw new ArgumentNullException(nameof(pack));
            }

            if (terms is null)
            {
                throw new ArgumentNullException(nameof(terms));
            }

            var cost = new PackPriceBuilder();
            terms(cost);

            if (cost.FreeId is null && cost.Prices.Count == 0 && cost.Bundles.Count == 0)
            {
                throw new ArgumentException($"'{pack.Name}' has neither a price nor free packs, so nobody could open it.", nameof(terms));
            }

            if (!_packs.TryAdd(pack.Name, cost.Copy()))
            {
                throw new ArgumentException($"'{pack.Name}' already has a price.", nameof(pack));
            }

            return this;
        }

        /// <summary>Builds the list.</summary>
        /// <returns>The list. Changing this builder afterwards does not change it.</returns>
        /// <exception cref="InvalidOperationException">A pack uses free packs that were never declared.</exception>
        public PriceList Build()
        {
            foreach (var pack in _packs.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                if (pack.Value.FreeId is { } id && !_rules.ContainsKey(id))
                {
                    throw new InvalidOperationException($"'{pack.Key}' uses free packs '{id}', which are not declared. Call {nameof(FreePacks)} for them.");
                }
            }

            return new PriceList(
                new Dictionary<string, PackPriceBuilder>(_packs, StringComparer.Ordinal),
                new Dictionary<FreePackId, FreePackRule>(_rules));
        }
    }

    /// <summary>Says what one pack costs. Handed out by <see cref="PriceListBuilder.Pack"/>.</summary>
    public sealed class PackPriceBuilder
    {
        private readonly List<Price> _prices = new List<Price>();
        private readonly List<BundlePrice> _bundles = new List<BundlePrice>();

        internal PackPriceBuilder()
        {
        }

        internal FreePackId? FreeId { get; private set; }

        internal IReadOnlyList<Price> Prices => _prices;

        internal IReadOnlyList<BundlePrice> Bundles => _bundles;

        /// <summary>Lets this pack be opened from a supply of free ones, which are always used first.</summary>
        /// <param name="id">The supply, declared with <see cref="PriceListBuilder.FreePacks"/>.</param>
        /// <returns>This builder, for chaining.</returns>
        /// <exception cref="ArgumentException">The id is a default value, or this pack already has a supply.</exception>
        public PackPriceBuilder Free(FreePackId id)
        {
            if (!id.HasValue || FreeId is { })
            {
                throw new ArgumentException("The free pack id is blank, or this pack already has one.", nameof(id));
            }

            FreeId = id;
            return this;
        }

        /// <summary>Adds a price. With several, the player chooses which to pay.</summary>
        /// <param name="currency">The currency.</param>
        /// <param name="amount">How much. At least 1.</param>
        /// <returns>This builder, for chaining.</returns>
        /// <exception cref="ArgumentException">
        /// The currency is a default value, or this pack already has a price in it.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> is less than 1.</exception>
        public PackPriceBuilder Price(CurrencyId currency, long amount)
        {
            if (amount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "A price is at least 1. For a pack that costs nothing, use Free.");
            }

            if (!currency.HasValue || _prices.Any(price => price.Currency == currency))
            {
                throw new ArgumentException("The currency is blank, or this pack already has a price in it.", nameof(currency));
            }

            _prices.Add(new Price(currency, amount));
            return this;
        }

        /// <summary>
        /// Adds one price for several of this pack, bought together with <see cref="Purse.PayForBundle"/>.
        /// </summary>
        /// <param name="packs">How many. At least 2.</param>
        /// <param name="currency">The currency.</param>
        /// <param name="amount">The price for all of them together. At least 1.</param>
        /// <returns>This builder, for chaining.</returns>
        /// <exception cref="ArgumentException">
        /// The currency is a default value, or this pack already has a bundle of this size in it.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">Either number is too small.</exception>
        public PackPriceBuilder Bundle(uint packs, CurrencyId currency, long amount)
        {
            if (packs < 2)
            {
                throw new ArgumentOutOfRangeException(nameof(packs), packs, "A bundle holds at least 2. For one pack, use Price.");
            }

            if (amount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "A price is at least 1.");
            }

            if (!currency.HasValue || _bundles.Any(bundle => bundle.Packs == packs && bundle.Price.Currency == currency))
            {
                throw new ArgumentException($"The currency is blank, or this pack already has a bundle of {packs} in it.", nameof(currency));
            }

            _bundles.Add(new BundlePrice(packs, new Price(currency, amount)));
            return this;
        }

        internal PackPriceBuilder Copy()
        {
            var copy = new PackPriceBuilder { FreeId = FreeId };
            copy._prices.AddRange(_prices);
            copy._bundles.AddRange(_bundles);
            return copy;
        }
    }
}
