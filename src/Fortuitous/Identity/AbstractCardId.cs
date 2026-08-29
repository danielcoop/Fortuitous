using System;

namespace Fortuitous
{
    /// <summary>
    /// Groups printings that are manifestations of the same abstract card — reprints across
    /// sets and finishes of one printing alike (ARCHITECTURE.md §2.3).
    /// </summary>
    /// <remarks>
    /// A grouping key, not a reference to an entity: there is no abstract-card definition to
    /// dangle. Optional — content that never populates it costs nothing.
    /// </remarks>
    public readonly struct AbstractCardId : IEquatable<AbstractCardId>, IComparable<AbstractCardId>
    {
        private readonly string? _value;

        /// <summary>Wraps validated text as an abstract card id.</summary>
        /// <param name="value">
        /// The identifying text. Trimmed of surrounding whitespace; null, empty, or
        /// whitespace-only text is rejected.
        /// </param>
        /// <exception cref="ArgumentException"><paramref name="value"/> is null or blank.</exception>
        public AbstractCardId(string value)
        {
            _value = IdText.Validate(value, nameof(value), "Abstract card id");
        }

        /// <summary>The underlying text, or an empty string for a default-constructed value.</summary>
        public string Value => _value ?? string.Empty;

        /// <summary>False for a default-constructed value, which is never valid content.</summary>
        public bool HasValue => _value is not null;

        /// <summary>Ordinal equality — never culture-sensitive (ARCHITECTURE.md §3.1, §5.3).</summary>
        /// <param name="other">The value to compare against.</param>
        /// <returns>True when both hold the same text.</returns>
        public bool Equals(AbstractCardId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is AbstractCardId other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

        /// <summary>Ordinal ordering, which is what keeps content order stable across locales.</summary>
        /// <param name="other">The value to compare against.</param>
        /// <returns>
        /// A negative number, zero, or a positive number, as
        /// <see cref="string.CompareOrdinal(string, string)"/> would return.
        /// </returns>
        public int CompareTo(AbstractCardId other) => string.CompareOrdinal(Value, other.Value);

        /// <summary>Returns <see cref="Value"/> unchanged.</summary>
        /// <returns>The underlying text.</returns>
        public override string ToString() => Value;

        /// <summary>Ordinal equality.</summary>
        /// <param name="left">The left value.</param>
        /// <param name="right">The right value.</param>
        /// <returns>True when both hold the same text.</returns>
        public static bool operator ==(AbstractCardId left, AbstractCardId right) => left.Equals(right);

        /// <summary>Ordinal inequality.</summary>
        /// <param name="left">The left value.</param>
        /// <param name="right">The right value.</param>
        /// <returns>True when the two hold different text.</returns>
        public static bool operator !=(AbstractCardId left, AbstractCardId right) => !left.Equals(right);
    }
}
