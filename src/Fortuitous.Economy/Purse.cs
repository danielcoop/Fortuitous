using System;
using System.Collections.Generic;
using System.Linq;
using Fortuitous.Packs;

namespace Fortuitous.Economy
{
    /// <summary>What a player has to spend: their currencies and their free packs.</summary>
    /// <remarks>
    /// Immutable. Every change returns a new purse, so a refused one costs nothing. To keep one between
    /// sessions, store <see cref="Balances"/> and <see cref="FreePacks"/> and rebuild it with
    /// <see cref="From"/>, or let <c>Fortuitous.Storage</c> save it with the player.
    /// <para>
    /// <b>It handles no real money.</b> Take the payment yourself, then <see cref="Add"/> what was bought.
    /// </para>
    /// </remarks>
    public sealed class Purse
    {
        private readonly KeyValuePair<CurrencyId, long>[] _balances;
        private readonly FreePackSupply[] _supplies;

        private Purse(IEnumerable<KeyValuePair<CurrencyId, long>> balances, IEnumerable<FreePackSupply> supplies)
        {
            _balances = balances.Where(entry => entry.Value != 0).OrderBy(entry => entry.Key).ToArray();
            _supplies = supplies.OrderBy(supply => supply.Id).ToArray();
        }

        /// <summary>No currency, and nothing recorded about free packs. A new player starts here, with a full supply.</summary>
        public static Purse Empty { get; } =
            new Purse(Array.Empty<KeyValuePair<CurrencyId, long>>(), Array.Empty<FreePackSupply>());

        /// <summary>Every balance above zero, by currency id.</summary>
        public IReadOnlyList<KeyValuePair<CurrencyId, long>> Balances => _balances;

        /// <summary>
        /// The free packs as last recorded, by id. One that was never touched is absent, and is full.
        /// </summary>
        public IReadOnlyList<FreePackSupply> FreePacks => _supplies;

        /// <summary>Rebuilds a purse from what it held.</summary>
        /// <param name="balances">Its balances.</param>
        /// <param name="freePacks">Its free packs.</param>
        /// <returns>The purse.</returns>
        /// <exception cref="ArgumentNullException">Either argument, or one of the supplies, is null.</exception>
        /// <exception cref="ArgumentException">
        /// An id is a default value or appears twice, or a balance is negative.
        /// </exception>
        public static Purse From(IEnumerable<KeyValuePair<CurrencyId, long>> balances, IEnumerable<FreePackSupply> freePacks)
        {
            if (balances is null)
            {
                throw new ArgumentNullException(nameof(balances));
            }

            if (freePacks is null)
            {
                throw new ArgumentNullException(nameof(freePacks));
            }

            var amounts = balances.ToArray();
            var supplies = freePacks.ToArray();
            var currencies = new HashSet<CurrencyId>();
            var ids = new HashSet<FreePackId>();

            foreach (var (currency, amount) in amounts)
            {
                if (!currency.HasValue || amount < 0 || !currencies.Add(currency))
                {
                    throw new ArgumentException($"Balance '{currency}' is blank, negative or given twice.", nameof(balances));
                }
            }

            foreach (var supply in supplies)
            {
                if (supply is null)
                {
                    throw new ArgumentNullException(nameof(freePacks), "A supply is null.");
                }

                if (!ids.Add(supply.Id))
                {
                    throw new ArgumentException($"Free packs '{supply.Id}' are given twice.", nameof(freePacks));
                }
            }

            return new Purse(amounts, supplies);
        }

        /// <summary>How much of a currency the player has.</summary>
        /// <param name="currency">The currency.</param>
        /// <returns>The balance, or zero.</returns>
        public long BalanceOf(CurrencyId currency) => _balances.FirstOrDefault(entry => entry.Key == currency).Value;

        /// <summary>Gives the player some of a currency.</summary>
        /// <param name="currency">The currency.</param>
        /// <param name="amount">How much. At least 1.</param>
        /// <returns>A new purse; this one is unchanged.</returns>
        /// <exception cref="ArgumentException"><paramref name="currency"/> is a default value.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> is less than 1.</exception>
        /// <exception cref="OverflowException">The balance would be too large to count.</exception>
        public Purse Add(CurrencyId currency, long amount) =>
            With(currency, checked(BalanceOf(currency) + Checked(currency, amount)));

        /// <summary>Takes some of a currency, for anything other than a pack.</summary>
        /// <param name="currency">The currency.</param>
        /// <param name="amount">How much. At least 1.</param>
        /// <returns>A new purse; this one is unchanged.</returns>
        /// <exception cref="ArgumentException"><paramref name="currency"/> is a default value.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> is less than 1.</exception>
        /// <exception cref="InsufficientFundsException">The player does not have that much.</exception>
        public Purse Spend(CurrencyId currency, long amount)
        {
            var held = BalanceOf(currency);

            return Checked(currency, amount) <= held
                ? With(currency, held - amount)
                : throw new InsufficientFundsException(currency, amount, held);
        }

        /// <summary>
        /// Sets how many free packs the player holds: a gift, or fewer than a full supply for someone new.
        /// </summary>
        /// <param name="supply">
        /// The new supply. It may be above the rule's limit: the player keeps the extra ones and gains
        /// no more until they are used.
        /// </param>
        /// <returns>A new purse; this one is unchanged.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="supply"/> is null.</exception>
        public Purse WithFreePacks(FreePackSupply supply)
        {
            if (supply is null)
            {
                throw new ArgumentNullException(nameof(supply));
            }

            return new Purse(_balances, _supplies.Where(other => other.Id != supply.Id).Append(supply));
        }

        /// <summary>
        /// Pays for one pack. A free one is always used first, and currency is only ever taken when it
        /// is named.
        /// </summary>
        /// <param name="prices">The price list.</param>
        /// <param name="pack">The pack.</param>
        /// <param name="now">
        /// The time, from your server. Never one the player's device supplied: moving its clock forward
        /// would give free packs.
        /// </param>
        /// <param name="payWith">
        /// The currency to take if there is no free one. Leave it out for a "free pack" button, so that
        /// a second tap can never spend anything.
        /// </param>
        /// <returns>A new purse; this one is unchanged.</returns>
        /// <exception cref="ArgumentNullException">The price list or the pack is null.</exception>
        /// <exception cref="ArgumentException">
        /// The list has no price for this pack, or none in <paramref name="payWith"/>.
        /// </exception>
        /// <exception cref="NoFreePackException">There is no free one, and no currency was named.</exception>
        /// <exception cref="InsufficientFundsException">There is no free one, and too little of the currency.</exception>
        public Purse Pay(PriceList prices, PackDefinition pack, DateTimeOffset now, CurrencyId? payWith = null)
        {
            if (prices is null)
            {
                throw new ArgumentNullException(nameof(prices));
            }

            var terms = prices.TermsFor(pack);

            // Checked before looking for a free one, so that a wrong currency is noticed the first
            // time and not only once the free ones run out.
            var price = payWith is { } currency
                ? terms.Prices.FirstOrDefault(each => each.Currency == currency)
                    ?? throw new ArgumentException($"'{pack.Name}' has no price in '{currency}'.", nameof(payWith))
                : null;

            var free = prices.Free(this, terms, now);

            if (free is { } held && held.Supply.Count > 0)
            {
                return WithFreePacks(new FreePackSupply(held.Supply.Id, held.Supply.Count - 1, held.Supply.AsOf));
            }

            return price is null
                ? throw new NoFreePackException(pack.Name, free?.NextAt)
                : Spend(price.Currency, price.Amount);
        }

        /// <summary>
        /// Pays for several of one pack at its bundle price. Free packs are not used and not touched.
        /// </summary>
        /// <param name="prices">The price list.</param>
        /// <param name="pack">The pack.</param>
        /// <param name="packs">How many. The list must have a bundle of exactly this size.</param>
        /// <param name="payWith">The currency to take.</param>
        /// <returns>A new purse; this one is unchanged.</returns>
        /// <exception cref="ArgumentNullException">The price list or the pack is null.</exception>
        /// <exception cref="ArgumentException">The list has no such bundle.</exception>
        /// <exception cref="InsufficientFundsException">The player does not have that much.</exception>
        public Purse PayForBundle(PriceList prices, PackDefinition pack, uint packs, CurrencyId payWith)
        {
            if (prices is null)
            {
                throw new ArgumentNullException(nameof(prices));
            }

            var bundle = prices.TermsFor(pack).Bundles.FirstOrDefault(each => each.Packs == packs && each.Price.Currency == payWith)
                ?? throw new ArgumentException($"'{pack.Name}' has no bundle of {packs} in '{payWith}'.", nameof(packs));

            return Spend(bundle.Price.Currency, bundle.Price.Amount);
        }

        /// <summary>Brings a player's next free pack closer. It charges nothing.</summary>
        /// <remarks>
        /// What it costs is up to your game: <see cref="Spend"/> first, reward an advert, or give it away.
        /// A long enough time can bring more than one, up to the limit.
        /// </remarks>
        /// <param name="prices">The price list.</param>
        /// <param name="pack">A pack that uses the supply.</param>
        /// <param name="now">The time, from your server.</param>
        /// <param name="by">How much sooner. More than zero.</param>
        /// <returns>A new purse; this one is unchanged.</returns>
        /// <exception cref="ArgumentNullException">The price list or the pack is null.</exception>
        /// <exception cref="ArgumentException">The list has no price for this pack, or it is never free.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="by"/> is not more than zero.</exception>
        /// <exception cref="InvalidOperationException">
        /// The supply is already full, or it comes back daily, for which use <see cref="SkipWait"/>.
        /// </exception>
        public Purse ShortenWait(PriceList prices, PackDefinition pack, DateTimeOffset now, TimeSpan by) =>
            by > TimeSpan.Zero
                ? Sooner(prices, pack, now, by)
                : throw new ArgumentOutOfRangeException(nameof(by), by, "The time must be more than zero.");

        /// <summary>
        /// Ends the wait: the next free pack arrives now, or the whole day's supply if it comes back
        /// daily. It charges nothing.
        /// </summary>
        /// <remarks>What it costs is up to your game, as for <see cref="ShortenWait"/>.</remarks>
        /// <param name="prices">The price list.</param>
        /// <param name="pack">A pack that uses the supply.</param>
        /// <param name="now">The time, from your server. The wait for the one after starts here.</param>
        /// <returns>A new purse; this one is unchanged.</returns>
        /// <exception cref="ArgumentNullException">The price list or the pack is null.</exception>
        /// <exception cref="ArgumentException">The list has no price for this pack, or it is never free.</exception>
        /// <exception cref="InvalidOperationException">The supply is already full.</exception>
        public Purse SkipWait(PriceList prices, PackDefinition pack, DateTimeOffset now) => Sooner(prices, pack, now, null);

        /// <summary>Summarises the purse for diagnostics.</summary>
        /// <returns>Text such as <c>100 coins, 5 gems</c>, or <c>empty</c>.</returns>
        public override string ToString() =>
            _balances.Length == 0 ? "empty" : string.Join(", ", _balances.Select(entry => $"{entry.Value} {entry.Key}"));

        internal FreePackSupply? SupplyOf(FreePackId id) => _supplies.FirstOrDefault(supply => supply.Id == id);

        private Purse Sooner(PriceList prices, PackDefinition pack, DateTimeOffset now, TimeSpan? by)
        {
            if (prices is null)
            {
                throw new ArgumentNullException(nameof(prices));
            }

            var terms = prices.TermsFor(pack);

            return prices.RuleFor(terms) is { } rule && prices.Free(this, terms, now) is { } free
                ? WithFreePacks(rule.Sooner(free.Supply, now, by))
                : throw new ArgumentException($"'{pack.Name}' is never free, so there is no wait to shorten.", nameof(pack));
        }

        private static long Checked(CurrencyId currency, long amount)
        {
            if (!currency.HasValue)
            {
                throw new ArgumentException("The currency is blank.", nameof(currency));
            }

            return amount >= 1 ? amount : throw new ArgumentOutOfRangeException(nameof(amount), amount, "The amount must be at least 1.");
        }

        private Purse With(CurrencyId currency, long amount) => new Purse(
            _balances.Where(entry => entry.Key != currency).Append(new KeyValuePair<CurrencyId, long>(currency, amount)),
            _supplies);
    }
}
