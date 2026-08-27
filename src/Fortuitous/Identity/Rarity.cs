using System;

namespace Fortuitous
{
    /// <summary>
    /// A rarity label. Open and user-defined, never a fixed enum (ARCHITECTURE.md §2.5).
    /// </summary>
    /// <remarks>
    /// A rarity is a <b>label</b>, not a probability. Pull probability lives in pack slots, so
    /// the same card can be common in one product and rare in another, and rebalancing pack
    /// maths never touches card data.
    /// <para>Ordering is not a property of the label — it comes from the catalogue's
    /// <see cref="RarityLadder"/>.</para>
    /// </remarks>
    public readonly struct Rarity : IEquatable<Rarity>, IComparable<Rarity>
    {
        private readonly string? _value;

        public Rarity(string value)
        {
            _value = IdText.Validate(value, nameof(value), "Rarity");
        }

        public string Value => _value ?? string.Empty;

        public bool HasValue => _value is not null;

        public bool Equals(Rarity other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

        public override bool Equals(object? obj) => obj is Rarity other && Equals(other);

        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

        /// <summary>
        /// Ordinal comparison of the label text. This is <b>not</b> rarity ordering — use
        /// <see cref="RarityLadder"/> for that.
        /// </summary>
        public int CompareTo(Rarity other) => string.CompareOrdinal(Value, other.Value);

        public override string ToString() => Value;

        public static bool operator ==(Rarity left, Rarity right) => left.Equals(right);

        public static bool operator !=(Rarity left, Rarity right) => !left.Equals(right);
    }
}
