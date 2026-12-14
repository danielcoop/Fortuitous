using System;

namespace Fortuitous.Cards
{
    /// <summary>
    /// Identifies a single card printing. Globally unique across a catalogue.
    /// </summary>
    /// <remarks>
    /// Core fixes representation and comparison but mandates no format: natural keys
    /// ("charizard") and UUIDs both work, and may coexist. See ARCHITECTURE.md §3.1.
    /// <para>
    /// Comparison is <b>ordinal</b>. Culture-sensitive comparison would order pool members
    /// differently under different locales and silently break the determinism contract (§5.3).
    /// </para>
    /// </remarks>
    public readonly struct CardId : IEquatable<CardId>, IComparable<CardId>
    {
        private readonly string? _value;

        /// <summary>Wraps validated text as a card printing id.</summary>
        /// <param name="value">
        /// The identifying text. Trimmed of surrounding whitespace; null, empty, or
        /// whitespace-only text is rejected.
        /// </param>
        /// <exception cref="ArgumentException"><paramref name="value"/> is null or blank.</exception>
        public CardId(string value)
        {
            _value = IdText.Validate(value, nameof(value), "Card id");
        }

        /// <summary>The underlying text, or an empty string for a default-constructed id.</summary>
        /// <summary>The underlying text, or an empty string for a default-constructed value.</summary>
        public string Value => _value ?? string.Empty;

        /// <summary>False for a default-constructed id, which is never valid content.</summary>
        /// <summary>False for a default-constructed value, which is never valid content.</summary>
        public bool HasValue => _value is not null;

        /// <summary>Ordinal equality — never culture-sensitive (ARCHITECTURE.md §3.1, §5.3).</summary>
        /// <param name="other">The value to compare against.</param>
        /// <returns>True when both hold the same text.</returns>
        public bool Equals(CardId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is CardId other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

        /// <summary>Ordinal ordering, which is what keeps content order stable across locales.</summary>
        /// <param name="other">The value to compare against.</param>
        /// <returns>
        /// A negative number, zero, or a positive number, as
        /// <see cref="string.CompareOrdinal(string, string)"/> would return.
        /// </returns>
        public int CompareTo(CardId other) => string.CompareOrdinal(Value, other.Value);

        /// <summary>Returns <see cref="Value"/> unchanged.</summary>
        /// <returns>The underlying text.</returns>
        public override string ToString() => Value;

        /// <summary>Ordinal equality.</summary>
        /// <param name="left">The left value.</param>
        /// <param name="right">The right value.</param>
        /// <returns>True when both hold the same text.</returns>
        public static bool operator ==(CardId left, CardId right) => left.Equals(right);

        /// <summary>Ordinal inequality.</summary>
        /// <param name="left">The left value.</param>
        /// <param name="right">The right value.</param>
        /// <returns>True when the two hold different text.</returns>
        public static bool operator !=(CardId left, CardId right) => !left.Equals(right);
    }
}
