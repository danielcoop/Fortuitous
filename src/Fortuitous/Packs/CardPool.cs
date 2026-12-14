using System;
using System.Collections.Generic;
using Fortuitous.Cards;

namespace Fortuitous.Packs
{
    /// <summary>
    /// A weighted set of printings a slot can draw from.
    /// </summary>
    /// <remarks>
    /// Weights are <b>integers</b>. Floating-point weights would make selection depend on JIT
    /// choices such as FMA contraction, so the same seed could resolve differently on ARM than
    /// on x64 (ARCHITECTURE.md §5.3).
    /// <para>
    /// Entries hold direct references to definitions, resolved once at authoring time. Pools
    /// never contain aliases, so alias resolution has no determinism impact (§3.4).
    /// </para>
    /// <para>
    /// A pool is <b>immutable and shared</b> across every opening that draws from it.
    /// <see cref="DrawsWithoutReplacement"/> does not change that: the engine tracks what a
    /// single pack has already taken, and the pool itself never learns about any opening.
    /// </para>
    /// </remarks>
    public sealed class CardPool
    {
        private readonly PoolEntry[] _entries;
        private readonly CardId[] _cardIds;

        /// <remarks>
        /// <b>Internal.</b> A pool holds direct references to definitions that a
        /// <see cref="Catalogue"/> has already validated, and entry order is load-bearing for
        /// determinism (§5.3). Both are properties of how the pool was built, not of the list
        /// handed in, so pools are authored through <see cref="CardPoolBuilder"/> — which is
        /// also the only path that can round-trip authored odds back out of stored weights.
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
        /// When true, one pack never draws the same printing from this pool twice
        /// (ARCHITECTURE.md §4.1).
        /// </summary>
        /// <remarks>
        /// <b>Opt-in, and off by default</b>, because turning it on changes results for every
        /// seed drawing from this pool — it removes entries before the selection roll, which
        /// changes the pool's total weight and therefore the bound handed to the generator. A
        /// pool that does not set it is unaffected, which is what lets this exist without
        /// invalidating a single persisted seed.
        /// <para>
        /// This is a <b>pool-level property, not a cross-slot constraint</b>. §4.1 excludes
        /// cross-slot rules because they turn generation into constraint satisfaction, which can
        /// fail and whose rejection sampling skews authored weights. Removing an entry before a
        /// single roll does neither: it is O(n), it consumes exactly one draw like every other
        /// slot, and its effect on the remaining odds is exactly "renormalised over what is
        /// left".
        /// </para>
        /// <para>
        /// Adopted on M5 evidence: a real booster cannot deal the same common twice, and
        /// modelling one produced a duplicate common in 23.2% of packs. See
        /// <c>docs/M5-FINDINGS.md</c>, Finding 1.
        /// </para>
        /// </remarks>
        public bool DrawsWithoutReplacement { get; }

        /// <summary>Entries in authoring order. Ordering is stable and load-bearing (§5.3).</summary>
        public IReadOnlyList<PoolEntry> Entries => _entries;

        /// <summary>
        /// The pool's card ids in entry order, for the bulk collection question of §6.
        /// </summary>
        /// <remarks>
        /// Precomputed so duplicate protection can ask "which of these does the player own?"
        /// once per pool without allocating the list on every opening.
        /// </remarks>
        public IReadOnlyList<CardId> CardIds => _cardIds;

        /// <summary>
        /// The sum of every entry's weight — the bound the selection roll is taken against.
        /// </summary>
        /// <remarks>
        /// Duplicate protection reshapes a pool before that roll, which changes this total and
        /// therefore the bound handed to the generator. That is why the context is a term of the
        /// determinism contract (ARCHITECTURE.md §5.1).
        /// </remarks>
        public ulong TotalWeight { get; }

        /// <summary>
        /// Recovers an entry's authored odds from its stored weight (ARCHITECTURE.md §4.4).
        /// </summary>
        /// <remarks>
        /// The round trip odds authoring promises: a card written as <c>1 in 8</c> reads back as
        /// <c>1 in 8</c>, whatever common denominator the pool ended up with. Returns false only
        /// when the reduced ratio needs a denominator wider than 32 bits.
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
