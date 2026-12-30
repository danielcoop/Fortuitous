namespace Fortuitous.Economy
{
    /// <summary>One price for several of the same pack, such as 900 coins for ten.</summary>
    public sealed class BundlePrice
    {
        internal BundlePrice(uint packs, Price price)
        {
            Packs = packs;
            Price = price;
        }

        /// <summary>How many packs it buys. At least 2.</summary>
        public uint Packs { get; }

        /// <summary>The price for all of them together.</summary>
        public Price Price { get; }

        /// <summary>Renders the bundle for diagnostics.</summary>
        /// <returns>Text such as <c>10 for 900 coins</c>.</returns>
        public override string ToString() => $"{Packs} for {Price}";
    }
}
