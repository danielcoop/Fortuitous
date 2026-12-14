using System;
using System.Collections.Generic;
using Fortuitous.Cards;

namespace Fortuitous.Collections
{
    /// <summary>
    /// The answer to one bulk ownership question: how many of these printings the player holds.
    /// </summary>
    /// <remarks>
    /// A snapshot, not a live view. It answers only about the ids that were asked for; anything
    /// else reads as unowned.
    /// <para>
    /// The dictionary inside is for <b>lookup only</b> and is never enumerated. Selection walks
    /// the pool's ordered entries and asks this type about each one, so no unordered iteration
    /// reaches the determinism-critical path (§5.3).
    /// </para>
    /// </remarks>
    public sealed class OwnedCards
    {
        private readonly Dictionary<CardId, int> _counts;

        private OwnedCards(Dictionary<CardId, int> counts)
        {
            _counts = counts;
        }

        /// <summary>The player owns none of the printings asked about.</summary>
        public static OwnedCards None { get; } = new OwnedCards(new Dictionary<CardId, int>());

        /// <summary>One copy of each of the given printings.</summary>
        public static OwnedCards Of(params CardId[] ids)
        {
            if (ids is null)
            {
                throw new ArgumentNullException(nameof(ids));
            }

            var counts = new Dictionary<CardId, int>(ids.Length);

            for (var i = 0; i < ids.Length; i++)
            {
                counts.TryGetValue(ids[i], out var current);
                counts[ids[i]] = current + 1;
            }

            return new OwnedCards(counts);
        }

        /// <summary>Explicit counts. Entries at or below zero are treated as unowned.</summary>
        public static OwnedCards FromCounts(IReadOnlyList<KeyValuePair<CardId, int>> counts)
        {
            if (counts is null)
            {
                throw new ArgumentNullException(nameof(counts));
            }

            var map = new Dictionary<CardId, int>(counts.Count);

            for (var i = 0; i < counts.Count; i++)
            {
                var entry = counts[i];

                if (entry.Value > 0)
                {
                    map[entry.Key] = entry.Value;
                }
            }

            return new OwnedCards(map);
        }

        /// <summary>How many distinct printings this snapshot reports as owned.</summary>
        public int DistinctOwned => _counts.Count;

        /// <summary>How many copies of a printing the player holds; zero when unowned.</summary>
        public int CountOf(CardId id)
        {
            _counts.TryGetValue(id, out var count);
            return count;
        }

        /// <summary>Whether the player holds at least one copy of a printing.</summary>
        /// <param name="id">The printing to ask about.</param>
        /// <returns>True when <see cref="CountOf"/> would return more than zero.</returns>
        public bool Owns(CardId id) => CountOf(id) > 0;

        /// <summary>Summarises the answer for diagnostics.</summary>
        /// <returns>Text such as <c>4 printing(s) owned</c>.</returns>
        public override string ToString() => $"{_counts.Count} printing(s) owned";
    }
}
