using System;
using System.Collections.Generic;
using System.Linq;

namespace Fortuitous.Economy
{
    /// <summary>What opening a pack would cost one player right now.</summary>
    public sealed class PackQuote
    {
        internal PackQuote(uint freePacks, DateTimeOffset? nextFreePackAt, IReadOnlyList<Price> prices, IReadOnlyList<BundlePrice> bundles)
        {
            FreePacks = freePacks;
            NextFreePackAt = nextFreePackAt;
            Prices = prices;
            Bundles = bundles;
        }

        /// <summary>How many they could open free, one after another.</summary>
        public uint FreePacks { get; }

        /// <summary>When the next free one arrives. Null when they hold the most they can, or this pack is never free.</summary>
        public DateTimeOffset? NextFreePackAt { get; }

        /// <summary>The prices to choose from once there is no free one, as authored. Empty when it cannot be bought.</summary>
        public IReadOnlyList<Price> Prices { get; }

        /// <summary>The prices for several at once, as authored. Empty when there are none.</summary>
        public IReadOnlyList<BundlePrice> Bundles { get; }

        /// <summary>Summarises the quote for diagnostics.</summary>
        /// <returns>Text such as <c>1 free, or 100 coins, or 5 gems</c>.</returns>
        public override string ToString() => string.Join(", or ", Prices.Cast<object>().Concat(Bundles).Prepend($"{FreePacks} free"));
    }
}
