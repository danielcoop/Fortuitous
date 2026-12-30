using System;
using System.Collections.Generic;
using Fortuitous.Packs;

namespace Fortuitous.Opening
{
    /// <summary>
    /// How many consecutive times each pity-protected upgrade has missed (ARCHITECTURE.md §4.2).
    /// </summary>
    /// <remarks>
    /// This is caller-owned state passed in and handed back, never state the engine keeps.
    /// <see cref="PackOpener.Open"/> reads the counters it needs and returns the updated set on
    /// <see cref="OpeningResult.UpdatedPityCounters"/>; persisting those and supplying them to
    /// the next opening is the caller's job, and is what makes an opening replayable from
    /// <c>(pack, context, seed)</c> alone.
    /// <para>
    /// Immutable, so one instance can safely seed many parallel openings.
    /// </para>
    /// </remarks>
    public sealed class PityCounters
    {
        private readonly Dictionary<PityCounterKey, uint> _misses;
        private readonly PityCounterKey[] _keys;

        private PityCounters(Dictionary<PityCounterKey, uint> misses)
        {
            _misses = misses;

            _keys = new PityCounterKey[misses.Count];
            misses.Keys.CopyTo(_keys, 0);

            // Sorted by the key's own ordinal ordering, so the exposed key order is stable for display and persistence.
            // Nothing in selection reads this ordering.
            Array.Sort(_keys);
        }

        /// <summary>No misses recorded against any counter — a player starting fresh.</summary>
        public static PityCounters None { get; } = new PityCounters(new Dictionary<PityCounterKey, uint>());

        /// <summary>Counters restored from storage.</summary>
        public static PityCounters From(params (PityCounterKey CounterKey, uint Misses)[] counters)
        {
            if (counters is null)
            {
                throw new ArgumentNullException(nameof(counters));
            }

            var misses = new Dictionary<PityCounterKey, uint>(counters.Length);

            for (var i = 0; i < counters.Length; i++)
            {
                var key = counters[i].CounterKey;

                if (!key.HasValue)
                {
                    throw new ArgumentException("Pity counter keys must be initialised.", nameof(counters));
                }

                if (misses.ContainsKey(key))
                {
                    throw new ArgumentException($"Pity counter '{key}' appears more than once.", nameof(counters));
                }

                if (counters[i].Misses > 0)
                {
                    misses.Add(key, counters[i].Misses);
                }
            }

            return misses.Count == 0 ? None : new PityCounters(misses);
        }

        /// <summary>The keys carrying a non-zero count, ordered ordinally.</summary>
        public IReadOnlyList<PityCounterKey> Keys => _keys;

        /// <summary>How many consecutive misses stand against a counter.</summary>
        public uint MissesFor(PityCounterKey counterKey)
        {
            if (!counterKey.HasValue)
            {
                throw new ArgumentException("Pity counter key must be initialised.", nameof(counterKey));
            }

            _misses.TryGetValue(counterKey, out var misses);
            return misses;
        }

        /// <summary>Summarises the counters for diagnostics.</summary>
        /// <returns>Text such as <c>2 pity counter(s)</c>, or <c>no pity counters</c>.</returns>
        public override string ToString() => _keys.Length == 0 ? "no pity counters" : $"{_keys.Length} pity counter(s)";

        /// <summary>Starts a mutable copy for one opening to update.</summary>
        internal Dictionary<PityCounterKey, uint> ToMutable() =>
            new Dictionary<PityCounterKey, uint>(_misses);

        internal static PityCounters FromMutable(Dictionary<PityCounterKey, uint>? misses, PityCounters unchanged)
        {
            if (misses is null)
            {
                return unchanged;
            }

            // Drop zeroed counters so a reset counter does not persist as noise.
            var kept = new Dictionary<PityCounterKey, uint>(misses.Count);

            foreach (var entry in misses)
            {
                if (entry.Value > 0)
                {
                    kept.Add(entry.Key, entry.Value);
                }
            }

            return kept.Count == 0 ? None : new PityCounters(kept);
        }
    }
}
