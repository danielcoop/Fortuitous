using System;

namespace Fortuitous.Economy
{
    /// <summary>The player does not have enough of a currency. Nothing was taken.</summary>
    public sealed class InsufficientFundsException : Exception
    {
        internal InsufficientFundsException(CurrencyId currency, long needed, long held)
            : base($"This costs {needed} {currency}, and the player has {held}.")
        {
            Currency = currency;
            Needed = needed;
            Held = held;
        }

        /// <summary>The currency that ran short.</summary>
        public CurrencyId Currency { get; }

        /// <summary>How much was asked for.</summary>
        public long Needed { get; }

        /// <summary>How much the player has.</summary>
        public long Held { get; }
    }

    /// <summary>
    /// The player has no free pack, and no currency was named to pay with instead. Nothing was taken.
    /// </summary>
    public sealed class NoFreePackException : Exception
    {
        internal NoFreePackException(string packName, DateTimeOffset? nextFreePackAt)
            : base($"There is no free '{packName}' to open" + (nextFreePackAt is { } next ? $" until {next:u}." : "."))
        {
            PackName = packName;
            NextFreePackAt = nextFreePackAt;
        }

        /// <summary>The pack.</summary>
        public string PackName { get; }

        /// <summary>When the next free one arrives, or null when this pack is never free.</summary>
        public DateTimeOffset? NextFreePackAt { get; }
    }
}
