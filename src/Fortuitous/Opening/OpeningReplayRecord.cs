using System;
using System.Collections.Generic;
using Fortuitous.Cards;
using Fortuitous.Packs;
using Fortuitous.Randomness;

namespace Fortuitous.Opening
{
    /// <summary>
    /// What an opening actually read, so it can be produced again (ARCHITECTURE.md §5.4).
    /// </summary>
    /// <remarks>
    /// Provenance (<see cref="OpenedCard"/>) answers <i>why this card</i>. This answers a
    /// different question — <i>what would I need in order to run this opening again</i> — and
    /// the two are deliberately separate: one is for players and analytics, the other is for
    /// verification.
    /// <para>
    /// <b>Why a snapshot rather than a collection.</b> Replaying an opening naively means
    /// reproducing the player's entire collection as it stood, which is unbounded and, for a
    /// mature player, absurd to persist per opening. But the engine only ever asks about the
    /// cards in the pools it touched, so what actually influenced the outcome is small and
    /// bounded by pack size. Recording it turns replay from "snapshot the player" into "store a
    /// handful of ids".
    /// </para>
    /// <para>
    /// <b>What is not here, and why.</b> The seed is absent: the engine is handed an
    /// <see cref="IRandomSource"/>, never a seed, so it cannot report one and does not guess. A
    /// caller who wants to replay must persist the seed alongside this record. There is also no
    /// sealed "replay envelope" bundling pack id, seed and result together — that would require
    /// core to have opinions about how packs and players are identified in the consumer's
    /// system, which is persistence policy, and core owns none (§11.2).
    /// </para>
    /// <para>
    /// Returning this data is not the same as storing it. What a consumer keeps, where, and for
    /// how long remains entirely theirs.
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
        /// A replay run against a different algorithm id should refuse rather than proceed: the
        /// cards it produces would be a different opening wearing the same seed.
        /// </remarks>
        public string AlgorithmId { get; }

        /// <summary>
        /// The caller's identifier for the content this opening ran against, as supplied through
        /// <see cref="OpeningContext.WithContentId"/>; <see langword="null"/> if none was.
        /// </summary>
        /// <remarks>
        /// The content term of §5.1, recorded. A replay run against content with a different id
        /// should refuse rather than proceed, as it would on a different
        /// <see cref="AlgorithmId"/>. A null id records nothing, so it can never prove a match.
        /// </remarks>
        public string? ContentId { get; }

        /// <summary>
        /// The ownership the opening read, one entry per pool it drew from, in the order the
        /// pools were first questioned. Empty when no duplicate-protection policy was in force,
        /// because then the collection was never read at all.
        /// </summary>
        public IReadOnlyList<PoolOwnership> Ownership => _ownership;

        /// <summary>
        /// The pity counters as they stood when this opening read them — the inputs, not the
        /// outputs. <see cref="OpeningResult.UpdatedPityCounters"/> holds what they became.
        /// </summary>
        /// <remarks>
        /// Only the keys this pack advances appear, so the record stays small. A key absent here
        /// stood at zero, which is what <see cref="PityCounters.MissesFor"/> reports for it
        /// anyway. <see cref="PackDefinition.PityCounterKeys"/> names which keys a pack reads.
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

        /// <summary>The authored pool that was questioned.</summary>
        public string PoolName { get; }

        /// <summary>
        /// The owned printings, in the pool's own entry order. Printings the player did not own
        /// are omitted; the pool itself is the record of what was asked about.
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

        /// <summary>How many copies. Always greater than zero — unowned printings are omitted.</summary>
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
