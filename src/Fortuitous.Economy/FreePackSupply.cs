using System;

namespace Fortuitous.Economy
{
    /// <summary>How many free packs a player held, and when that was true.</summary>
    /// <remarks>
    /// This is what to store. How many they hold now also depends on the time and the
    /// <see cref="FreePackRule"/>, so ask <see cref="PriceList.Quote"/>.
    /// </remarks>
    public sealed class FreePackSupply
    {
        /// <summary>Describes a supply, for reading one back from a save.</summary>
        /// <param name="id">Which supply.</param>
        /// <param name="count">How many were held.</param>
        /// <param name="asOf">When. The wait for the next one is measured from here.</param>
        /// <exception cref="ArgumentException"><paramref name="id"/> is a default value.</exception>
        public FreePackSupply(FreePackId id, uint count, DateTimeOffset asOf)
        {
            if (!id.HasValue)
            {
                throw new ArgumentException("The free pack id is blank.", nameof(id));
            }

            Id = id;
            Count = count;
            AsOf = asOf.ToUniversalTime();
        }

        /// <summary>Which supply.</summary>
        public FreePackId Id { get; }

        /// <summary>How many were held at <see cref="AsOf"/>.</summary>
        public uint Count { get; }

        /// <summary>When <see cref="Count"/> was true, in UTC.</summary>
        public DateTimeOffset AsOf { get; }

        /// <summary>Summarises the supply for diagnostics.</summary>
        /// <returns>Text such as <c>daily: 1 at 2026-12-30 20:00:00Z</c>.</returns>
        public override string ToString() => $"{Id}: {Count} at {AsOf:u}";
    }
}
