using System;

namespace Fortuitous
{
    /// <summary>
    /// Identifies a set. A card printing belongs to exactly one set (ARCHITECTURE.md §2.1).
    /// </summary>
    public readonly struct SetId : IEquatable<SetId>, IComparable<SetId>
    {
        private readonly string? _value;

        public SetId(string value)
        {
            _value = IdText.Validate(value, nameof(value), "Set id");
        }

        public string Value => _value ?? string.Empty;

        public bool HasValue => _value is not null;

        public bool Equals(SetId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

        public override bool Equals(object? obj) => obj is SetId other && Equals(other);

        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

        public int CompareTo(SetId other) => string.CompareOrdinal(Value, other.Value);

        public override string ToString() => Value;

        public static bool operator ==(SetId left, SetId right) => left.Equals(right);

        public static bool operator !=(SetId left, SetId right) => !left.Equals(right);
    }
}
