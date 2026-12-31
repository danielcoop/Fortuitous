using System;
using System.Collections.Generic;
using Fortuitous.Cards;

namespace Fortuitous.Packs
{
    /// <summary>
    /// A weighted set of printings a slot can draw from.
    /// </summary>
    /// <remarks>
    /// Weights are <b>integers</b>. With floating-point weights, the same seed could give different
    /// cards on ARM and x64 (ARCHITECTURE.md §5.3).
    /// <para>
    /// Entries hold direct references to card definitions, so aliases cannot affect a result
    /// (§3.4).
    /// </para>
    /// <para>
    /// A pool is <b>immutable and shared</b> across every opening that draws from it. With
    /// <see cref="DrawsWithoutReplacement"/> too, the engine tracks what each pack has taken and
    /// the pool does not change.
    /// </para>
    /// </remarks>
    public sealed class CardPool
    {
        private readonly PoolEntry[] _entries;
        private readonly CardId[] _cardIds;

        /// <remarks>
        /// <b>Internal</b>, because the determinism contract depends on entry order (§5.3) and the
        /// cards must come from a validated <see cref="Catalogue"/>. <see cref="CardPoolBuilder"/>
        /// takes care of both, and is also what lets authored odds be read back out of the stored
        /// weights.
        /// </remarks>
        internal CardPool(string name, IReadOnlyList<PoolEntry> entries, bool drawsWithoutReplacement = false)
        {
            DrawsWithoutReplacement = drawsWithoutReplacement;

            Name = name ?? throw new ArgumentNullException(nameof(name));

            if (entries is null)
            {
                throw new ArgumentNullException(nameof(entries));
            }

            if (entries.Count == 0)
            {
                throw new ArgumentException($"Pool '{name}' must contain at least one entry.", nameof(entries));
            }

            _entries = new PoolEntry[entries.Count];
            _cardIds = new CardId[entries.Count];
            ulong total = 0;

            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];

                if (entry.Weight == 0)
                {
                    throw new ArgumentException(
                        $"Pool '{name}' contains '{entry.Card.Id}' with zero weight. Omit the card instead.",
                        nameof(entries));
                }

                _entries[i] = entry;
                _cardIds[i] = entry.Card.Id;
                total += entry.Weight;
            }

            TotalWeight = total;
        }

        /// <summary>The pool's name, as it appears in provenance and diagnostics.</summary>
        public string Name { get; }

        /// <summary>
        /// When true, one pack never draws the same printing from this pool twice (ARCHITECTURE.md
        /// §4.1).
        /// </summary>
        /// <remarks>
        /// <b>Off by default</b>, because turning it on changes results for every seed that draws
        /// from this pool. Cards already taken are removed before the selection roll, which changes
        /// the bound given to the generator. It takes no extra draws.
        /// <para>
        /// A real booster cannot deal the same common twice. Without this setting, a model of one
        /// repeated a common in 23.2% of packs. See <c>docs/REAL-PRODUCT-VALIDATION.md</c>.
        /// </para>
        /// </remarks>
        public bool DrawsWithoutReplacement { get; }

        /// <summary>
        /// Entries in authoring order. The determinism contract depends on this order (§5.3).
        /// </summary>
        public IReadOnlyList<PoolEntry> Entries => _entries;

        /// <summary>
        /// The pool's card ids in entry order, for asking what the player owns (§6).
        /// </summary>
        /// <remarks>
        /// Built once, so that duplicate protection does not allocate the list on every opening.
        /// </remarks>
        public IReadOnlyList<CardId> CardIds => _cardIds;

        /// <summary>
        /// The sum of every entry's weight. The selection roll is taken against it.
        /// </summary>
        /// <remarks>
        /// Duplicate protection changes the total before that roll, which is why the same seed with
        /// a different collection is a different opening (ARCHITECTURE.md §5.1).
        /// </remarks>
        public ulong TotalWeight { get; }

        /// <summary>
        /// Recovers an entry's authored odds from its stored weight (ARCHITECTURE.md §4.4).
        /// </summary>
        /// <remarks>
        /// A card written as <c>1 in 8</c> reads back as <c>1 in 8</c>. Returns false only when the
        /// reduced ratio needs a denominator wider than 32 bits.
        /// </remarks>
        public bool TryGetOdds(int entryIndex, out Odds odds)
        {
            if (entryIndex < 0 || entryIndex >= _entries.Length)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(entryIndex),
                    $"Pool '{Name}' has {_entries.Length} entries.");
            }

            return Odds.TryFromWeight(_entries[entryIndex].Weight, TotalWeight, out odds);
        }

        /// <summary>Summarises the pool for diagnostics.</summary>
        /// <returns>Text such as <c>commons (81 entries, weight 81)</c>.</returns>
        public override string ToString() =>
            DrawsWithoutReplacement
                ? $"{Name} ({_entries.Length} entries, weight {TotalWeight}, without replacement)"
                : $"{Name} ({_entries.Length} entries, weight {TotalWeight})";
    }
}
