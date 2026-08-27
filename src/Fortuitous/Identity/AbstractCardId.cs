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

        public AbstractCardId(string value)
        {
            _value = IdText.Validate(value, nameof(value), "Abstract card id");
        }

        public string Value => _value ?? string.Empty;

        public bool HasValue => _value is not null;

        public bool Equals(AbstractCardId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

        public override bool Equals(object? obj) => obj is AbstractCardId other && Equals(other);

        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

        public int CompareTo(AbstractCardId other) => string.CompareOrdinal(Value, other.Value);

        public override string ToString() => Value;

        public static bool operator ==(AbstractCardId left, AbstractCardId right) => left.Equals(right);

        public static bool operator !=(AbstractCardId left, AbstractCardId right) => !left.Equals(right);
    }
}
