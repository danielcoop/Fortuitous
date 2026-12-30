using System;
using System.Globalization;

namespace Fortuitous.Cards
{
    /// <summary>
    /// Says that copies of a printing are told apart, and how many exist (ARCHITECTURE.md §2.4).
    /// </summary>
    /// <remarks>
    /// Three states, on <see cref="CardDefinition.PrintRun"/>: null, where every copy is the same as
    /// any other, as for an ordinary card; <see cref="Unlimited"/>; and <see cref="Limited"/>.
    /// <para>
    /// <b>It hands out no numbers.</b> Deciding who gets <c>#47 of 500</c>, and refusing a 501st,
    /// takes shared storage, which an opening never touches. A pack can therefore produce a limited
    /// card more often than its run allows, and stopping that is the job of whatever issues copies.
    /// </para>
    /// </remarks>
    public readonly struct PrintRun : IEquatable<PrintRun>
    {
        private readonly bool _hasValue;
        private readonly uint _size;

        private PrintRun(uint size)
        {
            _hasValue = true;
            _size = size;
        }

        /// <summary>Copies are told apart, and there is no fixed number of them.</summary>
        public static PrintRun Unlimited { get; } = new PrintRun(0);

        /// <summary>Copies are told apart, and only so many exist.</summary>
        /// <param name="size">How many exist. One is a true one-of-one.</param>
        /// <returns>The run.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="size"/> is zero.</exception>
        public static PrintRun Limited(uint size)
        {
            if (size == 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(size),
                    "A print run must be at least 1. A run of zero is a card that can never exist.");
            }

            return new PrintRun(size);
        }

        /// <summary>False for a default-constructed value, which is never valid content.</summary>
        public bool HasValue => _hasValue;

        /// <summary>True when only so many copies exist.</summary>
        public bool IsLimited => _size != 0;

        /// <summary>How many copies exist, or null when there is no fixed number.</summary>
        public uint? Size => IsLimited ? _size : (uint?)null;

        /// <summary>Compares two runs.</summary>
        /// <param name="other">The run to compare against.</param>
        /// <returns>True when both are the same kind and size.</returns>
        public bool Equals(PrintRun other) => _hasValue == other._hasValue && _size == other._size;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is PrintRun other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => HashCode.Combine(_hasValue, _size);

        /// <summary>Describes the run for diagnostics.</summary>
        /// <returns><c>limited to 500</c>, <c>unlimited</c>, or an empty string for a default value.</returns>
        public override string ToString()
        {
            if (!_hasValue)
            {
                return string.Empty;
            }

            return IsLimited ? "limited to " + _size.ToString(CultureInfo.InvariantCulture) : "unlimited";
        }

        /// <summary>Compares two runs.</summary>
        /// <param name="left">The left value.</param>
        /// <param name="right">The right value.</param>
        /// <returns>True when both are the same kind and size.</returns>
        public static bool operator ==(PrintRun left, PrintRun right) => left.Equals(right);

        /// <summary>Compares two runs.</summary>
        /// <param name="left">The left value.</param>
        /// <param name="right">The right value.</param>
        /// <returns>True when they differ in kind or size.</returns>
        public static bool operator !=(PrintRun left, PrintRun right) => !left.Equals(right);
    }
}
