using System;
using System.Collections.Generic;

namespace Fortuitous.Cards
{
    /// <summary>
    /// The catalogue's declared rarity ordering (ARCHITECTURE.md §2.5).
    /// </summary>
    /// <remarks>
    /// The main ladder is a total order; side tiers sit off it entirely. Rarities on the ladder
    /// are <b>ranked</b> and participate in comparisons; any other rarity is <b>unranked</b> and
    /// never satisfies a comparison filter — a slot wanting promos must name them explicitly.
    /// <para>
    /// The progression lives in one reviewable place, so inserting a tier is a single edit
    /// rather than a renumbering.
    /// </para>
    /// </remarks>
    public sealed class RarityLadder
    {
        private readonly Dictionary<Rarity, int> _ranks;
        private readonly Rarity[] _ranked;

        /// <summary>A ladder with no ranked tiers. Every rarity is unranked.</summary>
        public static RarityLadder Empty { get; } = new RarityLadder(Array.Empty<Rarity>());

        /// <param name="ascending">Rarity tiers from least to most rare.</param>
        public RarityLadder(IReadOnlyList<Rarity> ascending)
        {
            if (ascending is null)
            {
                throw new ArgumentNullException(nameof(ascending));
            }

            _ranked = new Rarity[ascending.Count];
            _ranks = new Dictionary<Rarity, int>(ascending.Count);

            for (var i = 0; i < ascending.Count; i++)
            {
                var rarity = ascending[i];

                if (!rarity.HasValue)
                {
                    throw new ArgumentException("Rarity ladder entries must be initialised.", nameof(ascending));
                }

                if (_ranks.ContainsKey(rarity))
                {
                    throw new ArgumentException($"Rarity '{rarity}' appears more than once in the ladder.", nameof(ascending));
                }

                _ranks.Add(rarity, i);
                _ranked[i] = rarity;
            }
        }

        /// <summary>Ranked tiers, least to most rare. Ordering is stable.</summary>
        public IReadOnlyList<Rarity> Ranked => _ranked;

        /// <summary>Whether a tier appears on the ladder at all.</summary>
        /// <remarks>
        /// An unranked tier is legitimate content — a promo, a basic land — and is deliberately
        /// unreachable by <see cref="IsAtLeast"/>, so it can never leak into a comparison filter
        /// that did not name it (ARCHITECTURE.md §2.5).
        /// </remarks>
        /// <param name="rarity">The tier to check.</param>
        /// <returns>True when the tier has a ladder position.</returns>
        public bool IsRanked(Rarity rarity) => _ranks.ContainsKey(rarity);

        /// <summary>Returns the ladder position of a ranked rarity; false for unranked tiers.</summary>
        public bool TryGetRank(Rarity rarity, out int rank) => _ranks.TryGetValue(rarity, out rank);

        /// <summary>
        /// True when <paramref name="rarity"/> sits at or above <paramref name="minimum"/> on the
        /// ladder. Always false when either rarity is unranked — an unranked tier can never leak
        /// into a slot that did not name it.
        /// </summary>
        public bool IsAtLeast(Rarity rarity, Rarity minimum)
        {
            return TryGetRank(rarity, out var rank)
                && TryGetRank(minimum, out var floor)
                && rank >= floor;
        }
    }
}
