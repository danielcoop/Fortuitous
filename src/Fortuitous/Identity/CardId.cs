using System;

namespace Fortuitous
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

        public CardId(string value)
        {
            _value = IdText.Validate(value, nameof(value), "Card id");
        }

        /// <summary>The underlying text, or an empty string for a default-constructed id.</summary>
        public string Value => _value ?? string.Empty;

        /// <summary>False for a default-constructed id, which is never valid content.</summary>
        public bool HasValue => _value is not null;

        public bool Equals(CardId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

        public override bool Equals(object? obj) => obj is CardId other && Equals(other);

        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

        public int CompareTo(CardId other) => string.CompareOrdinal(Value, other.Value);

        public override string ToString() => Value;

        public static bool operator ==(CardId left, CardId right) => left.Equals(right);

        public static bool operator !=(CardId left, CardId right) => !left.Equals(right);
    }
}
