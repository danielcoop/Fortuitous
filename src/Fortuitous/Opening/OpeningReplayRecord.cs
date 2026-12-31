using System;
using System.Collections.Generic;
using Fortuitous.Cards;
using Fortuitous.Packs;
using Fortuitous.Randomness;

namespace Fortuitous.Opening
{
    /// <summary>
    /// What an opening read, so that it can be run again (ARCHITECTURE.md §5.4).
    /// </summary>
    /// <remarks>
    /// <see cref="OpenedCard"/> says why a player got a card. This says what you need to run the
    /// opening again and verify it.
    /// <para>
    /// <b>It is small.</b> It holds only what the player owned of the pools the opening drew from,
    /// so its size depends on the pack and not on the whole collection.
    /// </para>
    /// <para>
    /// <b>The seed is not here.</b> The engine is given an <see cref="IRandomSource"/> and never
    /// sees a seed, so you must save the seed alongside this record. You must also save which pack
    /// was opened and for whom, because core does not know how your system identifies them (§11.2).
    /// </para>
    /// </remarks>
    public sealed class OpeningReplayRecord
    {
        private readonly PoolOwnership[] _ownership;

        internal OpeningReplayRecord(
            string algorithmId,
            IReadOnlyList<PoolOwnership> ownership,
            PityCounters pityCountersRead,
            string? contentId)
        {
            AlgorithmId = algorithmId;
            ContentId = contentId;

            _ownership = new PoolOwnership[ownership.Count];
            for (var i = 0; i < ownership.Count; i++)
            {
                _ownership[i] = ownership[i];
            }

            PityCountersRead = pityCountersRead;
        }

        /// <summary>
        /// The algorithm and version of the source that produced this opening.
        /// </summary>
        /// <remarks>
        /// A replay should refuse to run on a different algorithm id, because the same seed would
        /// give different cards.
        /// </remarks>
        public string AlgorithmId { get; }

        /// <summary>
        /// The caller's identifier for the content this opening ran against, as supplied through
        /// <see cref="OpeningContext.WithContentId"/>; <see langword="null"/> if none was.
        /// </summary>
        /// <remarks>
        /// A replay should refuse to run against content with a different id, as it should on a
        /// different <see cref="AlgorithmId"/>. A null id cannot prove a match (§5.1).
        /// </remarks>
        public string? ContentId { get; }

        /// <summary>
        /// What the player owned of each pool the opening drew from, in the order the pools were
        /// first asked about. Empty when no duplicate-protection policy was in force, because the
        /// collection was never read.
        /// </summary>
        public IReadOnlyList<PoolOwnership> Ownership => _ownership;

        /// <summary>
        /// The pity counters as they stood when this opening read them.
        /// <see cref="OpeningResult.UpdatedPityCounters"/> holds what they became.
        /// </summary>
        /// <remarks>
        /// Only the keys this pack advances appear. A key that is missing here stood at zero.
        /// <see cref="PackDefinition.PityCounterKeys"/> names which keys a pack reads.
        /// </remarks>
        public PityCounters PityCountersRead { get; }

        /// <summary>Summarises the record for logs and diagnostics.</summary>
        /// <returns>Text such as <c>xoshiro256**/1, 3 pool read(s)</c>.</returns>
        public override string ToString() =>
            ContentId is null
                ? $"{AlgorithmId}, {_ownership.Length} pool read(s)"
                : $"{AlgorithmId}, content {ContentId}, {_ownership.Length} pool read(s)";
    }

    /// <summary>
    /// What the player owned of one pool's printings, at the moment the opening asked.
    /// </summary>
    public sealed class PoolOwnership
    {
        private readonly OwnedEntry[] _owned;

        internal PoolOwnership(string poolName, IReadOnlyList<OwnedEntry> owned)
        {
            PoolName = poolName;

            _owned = new OwnedEntry[owned.Count];
            for (var i = 0; i < owned.Count; i++)
            {
                _owned[i] = owned[i];
            }
        }

        /// <summary>The authored pool that was asked about.</summary>
        public string PoolName { get; }

        /// <summary>
        /// The owned printings, in the pool's own entry order. Printings the player did not own are
        /// omitted.
        /// </summary>
        public IReadOnlyList<OwnedEntry> Owned => _owned;

        /// <summary>Summarises the pool's ownership for logs and diagnostics.</summary>
        /// <returns>Text such as <c>commons: 4 owned</c>.</returns>
        public override string ToString() => $"{PoolName}: {_owned.Length} owned";
    }

    /// <summary>One printing the player held, and how many.</summary>
    public readonly struct OwnedEntry : IEquatable<OwnedEntry>
    {
        internal OwnedEntry(CardId card, int count)
        {
            Card = card;
            Count = count;
        }

        /// <summary>The printing held.</summary>
        public CardId Card { get; }

        /// <summary>
        /// How many copies. Always greater than zero, because unowned printings are omitted.
        /// </summary>
        public int Count { get; }

        /// <summary>Equality by printing and count.</summary>
        /// <param name="other">The entry to compare against.</param>
        /// <returns>True when both name the same printing at the same count.</returns>
        public bool Equals(OwnedEntry other) => Card == other.Card && Count == other.Count;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is OwnedEntry other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => unchecked((Card.GetHashCode() * 397) ^ Count);

        /// <summary>Renders the entry as <c>card-id xCount</c>.</summary>
        /// <returns>Text such as <c>emberfall-001 x2</c>.</returns>
        public override string ToString() => $"{Card} x{Count}";

        /// <summary>Equality by printing and count.</summary>
        /// <param name="left">The left entry.</param>
        /// <param name="right">The right entry.</param>
        /// <returns>True when both name the same printing at the same count.</returns>
        public static bool operator ==(OwnedEntry left, OwnedEntry right) => left.Equals(right);

        /// <summary>Inequality by printing or count.</summary>
        /// <param name="left">The left entry.</param>
        /// <param name="right">The right entry.</param>
        /// <returns>True when the two differ in printing or count.</returns>
        public static bool operator !=(OwnedEntry left, OwnedEntry right) => !left.Equals(right);
    }
}
