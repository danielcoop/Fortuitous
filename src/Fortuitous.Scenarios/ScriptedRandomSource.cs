using System;
using System.Collections.Generic;
using Fortuitous.Randomness;

namespace Fortuitous.Scenarios
{
    /// <summary>
    /// A random source that returns pre-programmed bounded values in order, so a test can state the
    /// outcome it wants without searching for a seed.
    /// </summary>
    /// <remarks>
    /// You script what <see cref="IRandomSource.NextBounded"/> returns, so you do not need to know
    /// how a generator turns raw bits into a bounded value.
    /// <para>
    /// It throws when the script runs out or a value is out of range, so a script that no longer
    /// matches the engine's draw order fails loudly.
    /// </para>
    /// <para>
    /// The draw order for each slot is one upgrade roll per tier that is <i>reached</i>, then the
    /// selection roll. A chain that stops at its first tier therefore needs fewer values than one
    /// that goes all the way up.
    /// </para>
    /// </remarks>
    public sealed class ScriptedRandomSource : IRandomSource
    {
        private readonly Queue<ulong> _values;
        private int _consumed;

        /// <summary>Scripts the bounded draws an opening will consume, in order.</summary>
        /// <param name="values">
        /// The values <see cref="NextBounded"/> returns, in the engine's draw order: per slot,
        /// one upgrade roll per tier of the slot's chain that is reached, then the selection roll.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="values"/> is null.</exception>
        public ScriptedRandomSource(params ulong[] values)
        {
            if (values is null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            _values = new Queue<ulong>(values);
        }

        /// <summary>
        /// Identifies this as a scripted source.
        /// </summary>
        /// <remarks>
        /// It appears on every result this source produces, to show that the opening did not come
        /// from a seed and cannot be replayed from one (ARCHITECTURE.md §5.4).
        /// </remarks>
        public string AlgorithmId => "scripted/1";

        /// <summary>
        /// How many values the engine has drawn so far, which helps when a script does not match.
        /// </summary>
        public int Consumed => _consumed;

        /// <inheritdoc />
        /// <exception cref="InvalidOperationException"> The script has run out, or its next value
        /// is out of range for the bound the engine asked for. Either means that it no longer
        /// matches the draw order. </exception>
        public ulong NextBounded(ulong exclusiveUpperBound)
        {
            if (exclusiveUpperBound == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(exclusiveUpperBound), "Bound must be greater than zero.");
            }

            if (_values.Count == 0)
            {
                throw new InvalidOperationException(
                    $"Scripted random source exhausted after {_consumed} draw(s). " +
                    "The script has fewer values than the engine requested.");
            }

            var value = _values.Dequeue();
            _consumed++;

            if (value >= exclusiveUpperBound)
            {
                throw new InvalidOperationException(
                    $"Scripted value {value} at draw {_consumed} is out of range for bound {exclusiveUpperBound}. " +
                    "The script is out of step with the engine's draw order.");
            }

            return value;
        }
    }
}
