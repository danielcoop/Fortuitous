using System;
using System.Collections.Generic;

namespace Fortuitous.Economy
{
    /// <summary>What opening a pack would cost one player right now.</summary>
    public sealed class PackQuote
    {
        internal PackQuote(uint freePacks, DateTimeOffset? nextFreePackAt, IReadOnlyList<Price> prices)
        {
            FreePacks = freePacks;
            NextFreePackAt = nextFreePackAt;
            Prices = prices;
        }

        /// <summary>How many they could open free, one after another.</summary>
        public uint FreePacks { get; }

        /// <summary>When the next free one arrives. Null when they hold the most they can, or this pack is never free.</summary>
        public DateTimeOffset? NextFreePackAt { get; }

        /// <summary>The prices to choose from once there is no free one, as authored. Empty when it cannot be bought.</summary>
        public IReadOnlyList<Price> Prices { get; }

        /// <summary>Summarises the quote for diagnostics.</summary>
        /// <returns>Text such as <c>1 free, or 100 coins, or 5 gems</c>.</returns>
        public override string ToString() => $"{FreePacks} free" + (Prices.Count == 0 ? string.Empty : ", or " + string.Join(", or ", Prices));
    }
}
