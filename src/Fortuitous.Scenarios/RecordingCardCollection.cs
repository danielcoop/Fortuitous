using System;
using System.Collections.Generic;
using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;

namespace Fortuitous.Scenarios
{
    /// <summary>
    /// An in-memory <see cref="ICardCollection"/> that records what the engine asked it.
    /// </summary>
    /// <remarks>
    /// The engine must ask about a whole pool at once, and not query a database for each card
    /// (ARCHITECTURE.md §6). A result cannot show that, so <see cref="Calls"/> counts the
    /// questions, and a test can check that there was one per pool per opening.
    /// <para>
    /// It also works as a player who owns a known set of cards.
    /// </para>
    /// </remarks>
    public sealed class RecordingCardCollection : ICardCollection
    {
        private readonly Dictionary<CardId, int> _counts = new Dictionary<CardId, int>();
        private readonly List<int> _batchSizes = new List<int>();

        /// <summary>A collection holding one copy of each named printing.</summary>
        /// <exception cref="ArgumentException">An id is default-constructed.</exception>
        public RecordingCardCollection(params CardId[] ownedCardIds)
        {
            if (ownedCardIds is null)
            {
                throw new ArgumentNullException(nameof(ownedCardIds));
            }

            for (var i = 0; i < ownedCardIds.Length; i++)
            {
                Add(ownedCardIds[i]);
            }
        }

        /// <summary>How many bulk questions the engine has asked.</summary>
        public int Calls => _batchSizes.Count;

        /// <summary>The size of each batch asked about, in call order.</summary>
        public IReadOnlyList<int> BatchSizes => _batchSizes;

        /// <summary>Adds a copy of a printing.</summary>
        /// <exception cref="ArgumentException"><paramref name="cardId"/> is default-constructed.</exception>
        public RecordingCardCollection Add(CardId cardId, int count = 1)
        {
            if (!cardId.HasValue)
            {
                throw new ArgumentException("Card id must be initialised.", nameof(cardId));
            }

            if (count <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), "Count must be greater than zero.");
            }

            _counts.TryGetValue(cardId, out var current);
            _counts[cardId] = current + count;
            return this;
        }

        /// <summary>
        /// Records every card an opening produced, as a player's collection would.
        /// </summary>
        /// <remarks>
        /// <b>For tests only</b>, so that one can play several openings in a row. To save a player,
        /// use the <c>Fortuitous.Storage</c> package or your own storage.
        /// </remarks>
        public RecordingCardCollection AddOpening(OpeningResult result)
        {
            if (result is null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            for (var i = 0; i < result.Cards.Count; i++)
            {
                var id = result.Cards[i].Card.Id;
                _counts.TryGetValue(id, out var current);
                _counts[id] = current + 1;
            }

            return this;
        }

        /// <summary>Forgets the recorded calls, leaving the owned cards in place.</summary>
        public void ResetCalls() => _batchSizes.Clear();

        /// <inheritdoc />
        /// <remarks>
        /// Records the call and its batch size before answering.
        /// </remarks>
        public OwnedCards GetOwned(IReadOnlyList<CardId> ids)
        {
            if (ids is null)
            {
                throw new ArgumentNullException(nameof(ids));
            }

            _batchSizes.Add(ids.Count);

            var owned = new List<KeyValuePair<CardId, int>>();

            for (var i = 0; i < ids.Count; i++)
            {
                if (_counts.TryGetValue(ids[i], out var count))
                {
                    owned.Add(new KeyValuePair<CardId, int>(ids[i], count));
                }
            }

            return owned.Count == 0 ? OwnedCards.None : OwnedCards.FromCounts(owned);
        }

        /// <summary>Summarises what was owned and how often the engine asked.</summary>
        /// <returns>Text naming the owned count and the number of calls.</returns>
        public override string ToString() => $"{_counts.Count} printing(s) owned, {_batchSizes.Count} bulk call(s)";
    }
}
