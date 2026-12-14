using System;

namespace Fortuitous.Cards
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

        /// <summary>Wraps validated text as a rarity label.</summary>
        /// <param name="value">
        /// The identifying text. Trimmed of surrounding whitespace; null, empty, or
        /// whitespace-only text is rejected.
        /// </param>
        /// <exception cref="ArgumentException"><paramref name="value"/> is null or blank.</exception>
        public Rarity(string value)
        {
            _value = IdText.Validate(value, nameof(value), "Rarity");
        }

        /// <summary>The underlying text, or an empty string for a default-constructed value.</summary>
        public string Value => _value ?? string.Empty;

        /// <summary>False for a default-constructed value, which is never valid content.</summary>
        public bool HasValue => _value is not null;

        /// <summary>Ordinal equality — never culture-sensitive (ARCHITECTURE.md §3.1, §5.3).</summary>
        /// <param name="other">The value to compare against.</param>
        /// <returns>True when both hold the same text.</returns>
        public bool Equals(Rarity other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is Rarity other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

        /// <summary>
        /// Ordinal comparison of the label text. This is <b>not</b> rarity ordering — use
        /// <see cref="RarityLadder"/> for that.
        /// </summary>
        /// <summary>Ordinal ordering, which is what keeps content order stable across locales.</summary>
        /// <param name="other">The value to compare against.</param>
        /// <returns>
        /// A negative number, zero, or a positive number, as
        /// <see cref="string.CompareOrdinal(string, string)"/> would return.
        /// </returns>
        public int CompareTo(Rarity other) => string.CompareOrdinal(Value, other.Value);

        /// <summary>Returns <see cref="Value"/> unchanged.</summary>
        /// <returns>The underlying text.</returns>
        public override string ToString() => Value;

        /// <summary>Ordinal equality.</summary>
        /// <param name="left">The left value.</param>
        /// <param name="right">The right value.</param>
        /// <returns>True when both hold the same text.</returns>
        public static bool operator ==(Rarity left, Rarity right) => left.Equals(right);

        /// <summary>Ordinal inequality.</summary>
        /// <param name="left">The left value.</param>
        /// <param name="right">The right value.</param>
        /// <returns>True when the two hold different text.</returns>
        public static bool operator !=(Rarity left, Rarity right) => !left.Equals(right);
    }
}
