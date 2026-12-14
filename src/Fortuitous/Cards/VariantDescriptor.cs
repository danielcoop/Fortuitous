using System;

namespace Fortuitous.Cards
{
    /// <summary>
    /// Describes a printing's finish or treatment — foil, reverse holo, alternate art.
    /// </summary>
    /// <remarks>
    /// Variants are <b>separate card definitions</b>, not an orthogonal axis (ARCHITECTURE.md §2.2).
    /// This descriptor makes the variant legible to the framework so grouping questions stay
    /// answerable without a second dimension; it does not itself create one.
    /// </remarks>
    public readonly struct VariantDescriptor : IEquatable<VariantDescriptor>
    {
        private readonly string? _value;

        /// <summary>Wraps validated text as a variant descriptor.</summary>
        /// <param name="value">
        /// The identifying text. Trimmed of surrounding whitespace; null, empty, or
        /// whitespace-only text is rejected.
        /// </param>
        /// <exception cref="ArgumentException"><paramref name="value"/> is null or blank.</exception>
        public VariantDescriptor(string value)
        {
            _value = IdText.Validate(value, nameof(value), "Variant descriptor");
        }

        /// <summary>The underlying text, or an empty string for a default-constructed value.</summary>
        public string Value => _value ?? string.Empty;

        /// <summary>False for a default-constructed value, which is never valid content.</summary>
        public bool HasValue => _value is not null;

        /// <summary>Ordinal equality — never culture-sensitive (ARCHITECTURE.md §3.1, §5.3).</summary>
        /// <param name="other">The value to compare against.</param>
        /// <returns>True when both hold the same text.</returns>
        public bool Equals(VariantDescriptor other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is VariantDescriptor other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

        /// <summary>Returns <see cref="Value"/> unchanged.</summary>
        /// <returns>The underlying text.</returns>
        public override string ToString() => Value;

        /// <summary>Ordinal equality.</summary>
        /// <param name="left">The left value.</param>
        /// <param name="right">The right value.</param>
        /// <returns>True when both hold the same text.</returns>
        public static bool operator ==(VariantDescriptor left, VariantDescriptor right) => left.Equals(right);

        /// <summary>Ordinal inequality.</summary>
        /// <param name="left">The left value.</param>
        /// <param name="right">The right value.</param>
        /// <returns>True when the two hold different text.</returns>
        public static bool operator !=(VariantDescriptor left, VariantDescriptor right) => !left.Equals(right);
    }
}
