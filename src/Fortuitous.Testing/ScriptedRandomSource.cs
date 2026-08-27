using System;
using System.Collections.Generic;

namespace Fortuitous.Testing
{
    /// <summary>
    /// A random source that returns pre-programmed bounded values in order, so a test can state
    /// the outcome it wants instead of hunting for a seed that produces it.
    /// </summary>
    /// <remarks>
    /// Scripts the <see cref="IRandomSource.NextBounded"/> seam directly rather than raw bits.
    /// Scripting raw bits would require the test author to know the generator's rejection
    /// behaviour, and a value that always rejects would hang rather than fail.
    /// <para>
    /// Both exhaustion and out-of-range values throw, so a script that drifts out of step with
    /// the engine's draw order fails loudly instead of silently testing the wrong thing.
    /// </para>
    /// <para>
    /// Draw order is part of the determinism contract: per slot, the upgrade roll (if any)
    /// precedes the selection roll.
    /// </para>
    /// </remarks>
    public sealed class ScriptedRandomSource : IRandomSource
    {
        private readonly Queue<ulong> _values;
        private int _consumed;

        public ScriptedRandomSource(params ulong[] values)
        {
            if (values is null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            _values = new Queue<ulong>(values);
        }

        /// <summary>How many values the engine has drawn so far — useful when a script mismatches.</summary>
        public int Consumed => _consumed;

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

        public ulong Next()
        {
            throw new NotSupportedException(
                "ScriptedRandomSource scripts bounded draws only. The pack engine never requests raw bits.");
        }
    }
}
