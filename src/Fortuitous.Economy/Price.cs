using System;

namespace Fortuitous.Economy
{
    /// <summary>An amount of one currency.</summary>
    public sealed class Price
    {
        internal Price(CurrencyId currency, long amount)
        {
            Currency = currency;
            Amount = amount;
        }

        /// <summary>The currency.</summary>
        public CurrencyId Currency { get; }

        /// <summary>How much of it. At least 1.</summary>
        public long Amount { get; }

        /// <summary>Renders the price for diagnostics.</summary>
        /// <returns>Text such as <c>100 coins</c>.</returns>
        public override string ToString() => $"{Amount} {Currency}";
    }
}
