using System;

namespace Fortuitous.Cards
{
    /// <summary>
    /// A free label on a printing — a cycle, a subset, a season, a chase grouping
    /// (ARCHITECTURE.md §2.1).
    /// </summary>
    /// <remarks>
    /// Core attaches no meaning to any particular tag. It exists to be selected on, through
    /// <see cref="Fortuitous.Packs.CardFilter.Tagged"/>.
    /// </remarks>
    public readonly struct Tag : IEquatable<Tag>, IComparable<Tag>
    {
        private readonly string? _value;

        /// <summary>Wraps validated text as a tag.</summary>
        /// <param name="value">
        /// The identifying text. Null, empty, or whitespace-only text is rejected, as is leading or
        /// trailing whitespace.
        /// </param>
        /// <exception cref="ArgumentException"><paramref name="value"/> is empty or has surrounding whitespace.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="value"/> is null.</exception>
        public Tag(string value)
        {
            _value = IdText.Validate(value, nameof(value), "Tag");
        }

        /// <summary>The underlying text, or an empty string for a default-constructed value.</summary>
        public string Value => _value ?? string.Empty;

        /// <summary>False for a default-constructed value, which is never valid content.</summary>
        public bool HasValue => _value is not null;

        /// <summary>Ordinal equality — never culture-sensitive (ARCHITECTURE.md §3.1, §5.3).</summary>
        /// <param name="other">The value to compare against.</param>
        /// <returns>True when both hold the same text.</returns>
        public bool Equals(Tag other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is Tag other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

        /// <summary>Ordinal ordering, which is what keeps content order stable across locales.</summary>
        /// <param name="other">The value to compare against.</param>
        /// <returns>
        /// A negative number, zero, or a positive number, as
        /// <see cref="string.CompareOrdinal(string, string)"/> would return.
        /// </returns>
        public int CompareTo(Tag other) => string.CompareOrdinal(Value, other.Value);

        /// <summary>Returns <see cref="Value"/> unchanged.</summary>
        /// <returns>The underlying text.</returns>
        public override string ToString() => Value;

        /// <summary>Ordinal equality.</summary>
        /// <param name="left">The left value.</param>
        /// <param name="right">The right value.</param>
        /// <returns>True when both hold the same text.</returns>
        public static bool operator ==(Tag left, Tag right) => left.Equals(right);

        /// <summary>Ordinal inequality.</summary>
        /// <param name="left">The left value.</param>
        /// <param name="right">The right value.</param>
        /// <returns>True when the two hold different text.</returns>
        public static bool operator !=(Tag left, Tag right) => !left.Equals(right);
    }
}
