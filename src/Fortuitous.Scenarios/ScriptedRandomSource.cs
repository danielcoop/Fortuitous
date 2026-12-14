using System;
using System.Collections.Generic;
using Fortuitous.Randomness;

namespace Fortuitous.Scenarios
{
    /// <summary>
    /// A random source that returns pre-programmed bounded values in order, so a test can state
    /// the outcome it wants instead of hunting for a seed that produces it.
    /// </summary>
    /// <remarks>
    /// Scripts the <see cref="IRandomSource.NextBounded"/> seam directly rather than raw bits.
    /// Scripting raw bits would require the test author to know the generator's rejection
    /// behaviour, and a value that always rejects would hang rather than fail. There are no raw
    /// bits behind these values at all, which is why <see cref="IRandomSource"/> does not ask
    /// for any.
    /// <para>
    /// Both exhaustion and out-of-range values throw, so a script that drifts out of step with
    /// the engine's draw order fails loudly instead of silently testing the wrong thing.
    /// </para>
    /// <para>
    /// Draw order is part of the determinism contract: per slot, the upgrade rolls precede the
    /// selection roll — one roll per tier of the slot's upgrade chain that is <i>reached</i>, so
    /// a chained slot that stops at its first tier scripts fewer values than one that goes all
    /// the way up.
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
        /// Identifies this as a scripted source rather than a real generator.
        /// </summary>
        /// <remarks>
        /// It appears on every result this source produces (ARCHITECTURE.md §5.4), which is the
        /// point: an opening stamped <c>scripted/1</c> did not come from a seed and cannot be
        /// replayed from one. A golden file or an audit record carrying this id is visibly a
        /// test artefact.
        /// </remarks>
        public string AlgorithmId => "scripted/1";

        /// <summary>How many values the engine has drawn so far — useful when a script mismatches.</summary>
        public int Consumed => _consumed;

        /// <inheritdoc />
        /// <exception cref="InvalidOperationException">
        /// The script is exhausted, or the next scripted value is out of range for the bound the
        /// engine asked for — either of which means the script has drifted out of step with the
        /// draw order, so it fails rather than testing something else.
        /// </exception>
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
