using System;
using Fortuitous.Collections;

namespace Fortuitous.Opening
{
    /// <summary>
    /// What an opening may read about the player (ARCHITECTURE.md §4.2).
    /// </summary>
    /// <remarks>
    /// Opening is a pure function of <c>(pack, context, rng)</c>. The player's collection, pity
    /// counters and duplicate-protection policy are passed in here and never kept by the engine, so
    /// an opening can be replayed and many can run at once.
    /// <para>
    /// To replay an opening later, you need its context as well as its seed. The determinism
    /// contract is <i>same seed + same content + same algorithm version + same context</i>, so a
    /// different collection or pity counter is a different opening.
    /// </para>
    /// <para>
    /// Immutable, and safe to share across parallel openings.
    /// </para>
    /// </remarks>
    public sealed class OpeningContext
    {
        /// <param name="collection">
        /// What the player owns. Required when <paramref name="duplicateProtection"/> is in
        /// force; pass <see cref="CardCollections.Empty"/> for a player who owns nothing.
        /// </param>
        /// <param name="pityCounters">
        /// Consecutive misses per pity counter, as returned by the previous opening.
        /// </param>
        /// <param name="duplicateProtection">How to treat cards the player already owns.</param>
        public OpeningContext(
            ICardCollection? collection = null,
            PityCounters? pityCounters = null,
            DuplicateProtection? duplicateProtection = null)
        {
            var protection = duplicateProtection ?? DuplicateProtection.None;

            if (protection.Mode != DuplicateProtectionMode.None && collection is null)
            {
                // Treating a missing collection as "owns nothing" would make the policy do nothing
                // while appearing to work.
                throw new ArgumentException(
                    $"Duplicate protection ({protection}) has no collection to read. Pass one, or " +
                    "CardCollections.Empty for a player who owns nothing.",
                    nameof(collection));
            }

            Collection = collection ?? CardCollections.Empty;
            PityCounters = pityCounters ?? PityCounters.None;
            DuplicateProtection = protection;
        }

        /// <summary>A context carrying no state: no collection, no counters, no policies.</summary>
        public static OpeningContext Empty { get; } = new OpeningContext();

        /// <summary>What the player owns (§6).</summary>
        public ICardCollection Collection { get; }

        /// <summary>Consecutive misses per pity counter, carried in from the caller's storage.</summary>
        public PityCounters PityCounters { get; }

        /// <summary>The duplicate-protection policy in force for this opening.</summary>
        public DuplicateProtection DuplicateProtection { get; }

        /// <summary>
        /// The caller's identifier for the content this opening runs against, or <see langword="null"/>
        /// when none was supplied. Copied onto <see cref="OpeningReplayRecord.ContentId"/>.
        /// </summary>
        public string? ContentId { get; }

        /// <summary>
        /// Returns this context with an identifier for the content the opening runs against, such
        /// as a version number or a hash of the loaded document.
        /// </summary>
        /// <remarks>
        /// After a content patch, every saved seed replays differently, with no warning (§5.1).
        /// Core cannot identify your content, so it copies the id you supply onto
        /// <see cref="OpeningReplayRecord.ContentId"/>. A replay can then compare it and refuse on
        /// a mismatch, as it can with <see cref="OpeningReplayRecord.AlgorithmId"/>.
        /// <para>
        /// It does not affect which cards are drawn.
        /// </para>
        /// </remarks>
        /// <param name="contentId">Any non-blank text that changes whenever the content
        /// does.</param>
        /// <returns>A new context; this one is unchanged.</returns>
        /// <exception cref="ArgumentException"><paramref name="contentId"/> is null, empty or
        /// whitespace.</exception>
        public OpeningContext WithContentId(string contentId)
        {
            if (string.IsNullOrWhiteSpace(contentId))
            {
                throw new ArgumentException("A content id must be non-blank text.", nameof(contentId));
            }

            return new OpeningContext(this, contentId);
        }

        private OpeningContext(OpeningContext source, string contentId)
        {
            Collection = source.Collection;
            PityCounters = source.PityCounters;
            DuplicateProtection = source.DuplicateProtection;
            ContentId = contentId;
        }

        /// <summary>Summarises the context for diagnostics.</summary>
        /// <returns>Text such as <c>context: prefer new x3, 1 pity counter(s)</c>.</returns>
        public override string ToString() =>
            ContentId is null
                ? $"context: {DuplicateProtection}, {PityCounters}"
                : $"context: {DuplicateProtection}, {PityCounters}, content {ContentId}";
    }
}
