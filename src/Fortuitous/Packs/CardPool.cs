using System;
using System.Collections.Generic;

namespace Fortuitous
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
    /// </remarks>
    public sealed class CardPool
    {
        private readonly PoolEntry[] _entries;

        public CardPool(string name, IReadOnlyList<PoolEntry> entries)
        {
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
                total += entry.Weight;
            }

            TotalWeight = total;
        }

        public string Name { get; }

        /// <summary>Entries in authoring order. Ordering is stable and load-bearing (§5.3).</summary>
        public IReadOnlyList<PoolEntry> Entries => _entries;

        public ulong TotalWeight { get; }

        public override string ToString() => $"{Name} ({_entries.Length} entries, weight {TotalWeight})";
    }
}
