using System;
using Fortuitous.Collections;

namespace Fortuitous.Opening
{
    /// <summary>
    /// Caller-supplied state an opening may read (ARCHITECTURE.md §4.2).
    /// </summary>
    /// <remarks>
    /// Opening is a pure function of <c>(pack, context, rng)</c>. State that would otherwise
    /// hide inside a stateful opener — pity counters, bad-luck protection, the player's owned
    /// collection — arrives here as an explicit input, which is what preserves replayability
    /// and parallelism.
    /// <para>
    /// The context is part of the input, so it is part of what a replay must reproduce. The
    /// determinism contract is <i>same seed + same content + same algorithm version + same
    /// context</i>: a different collection or a different pity counter is a different opening,
    /// and a caller replaying an opening months later must store the context alongside the seed.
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
                // Silently reading an absent collection as "owns nothing" would make the policy
                // do nothing at all, and look like it was working.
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

        /// <summary>The read surface over what the player owns (§6).</summary>
        public ICardCollection Collection { get; }

        /// <summary>Consecutive misses per pity counter, carried in from the caller's storage.</summary>
        public PityCounters PityCounters { get; }

        /// <summary>The duplicate-protection policy in force for this opening.</summary>
        public DuplicateProtection DuplicateProtection { get; }

        /// <summary>Summarises the context for diagnostics.</summary>
        /// <returns>Text such as <c>context: prefer new x3, 1 pity counter(s)</c>.</returns>
        public override string ToString() =>
            $"context: {DuplicateProtection}, {PityCounters}";
    }
}
