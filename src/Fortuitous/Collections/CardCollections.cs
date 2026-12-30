using System;
using System.Collections.Generic;
using Fortuitous.Cards;

namespace Fortuitous.Collections
{
    /// <summary>
    /// Ready-made <see cref="ICardCollection"/> implementations for callers who do not have
    /// storage to read from yet.
    /// </summary>
    /// <remarks>
    /// A real product implements <see cref="ICardCollection"/> over its own database. These
    /// exist so a new player, a test, or a sample does not have to.
    /// </remarks>
    public static class CardCollections
    {
        /// <summary>A player who owns nothing. Duplicate protection reads every card as new.</summary>
        public static ICardCollection Empty { get; } = new InMemoryCardCollection(new Dictionary<CardId, int>());

        /// <summary>One copy of each named printing.</summary>
        /// <exception cref="ArgumentException">An id is default-constructed.</exception>
        public static ICardCollection Owning(params CardId[] cardIds)
        {
            if (cardIds is null)
            {
                throw new ArgumentNullException(nameof(cardIds));
            }

            var counts = new Dictionary<CardId, int>(cardIds.Length);

            for (var i = 0; i < cardIds.Length; i++)
            {
                var id = cardIds[i];

                if (!id.HasValue)
                {
                    throw new ArgumentException("Card ids must be initialised.", nameof(cardIds));
                }

                counts.TryGetValue(id, out var current);
                counts[id] = current + 1;
            }

            return new InMemoryCardCollection(counts);
        }

        /// <summary>Explicit counts per printing.</summary>
        /// <exception cref="ArgumentException">An id is default-constructed.</exception>
        public static ICardCollection FromCounts(IReadOnlyList<KeyValuePair<CardId, int>> counts)
        {
            if (counts is null)
            {
                throw new ArgumentNullException(nameof(counts));
            }

            var map = new Dictionary<CardId, int>(counts.Count);

            for (var i = 0; i < counts.Count; i++)
            {
                if (!counts[i].Key.HasValue)
                {
                    throw new ArgumentException("Card ids must be initialised.", nameof(counts));
                }

                if (counts[i].Value > 0)
                {
                    map[counts[i].Key] = counts[i].Value;
                }
            }

            return new InMemoryCardCollection(map);
        }

        private sealed class InMemoryCardCollection : ICardCollection
        {
            private readonly Dictionary<CardId, int> _counts;

            internal InMemoryCardCollection(Dictionary<CardId, int> counts)
            {
                _counts = counts;
            }

            public OwnedCards GetOwned(IReadOnlyList<CardId> ids)
            {
                if (ids is null)
                {
                    throw new ArgumentNullException(nameof(ids));
                }

                if (_counts.Count == 0)
                {
                    return OwnedCards.None;
                }

                var owned = new List<KeyValuePair<CardId, int>>();

                for (var i = 0; i < ids.Count; i++)
                {
                    if (_counts.TryGetValue(ids[i], out var count) && count > 0)
                    {
                        owned.Add(new KeyValuePair<CardId, int>(ids[i], count));
                    }
                }

                return owned.Count == 0 ? OwnedCards.None : OwnedCards.FromCounts(owned);
            }
        }
    }
}
