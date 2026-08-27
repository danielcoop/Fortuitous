using System;

namespace Fortuitous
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

        public VariantDescriptor(string value)
        {
            _value = IdText.Validate(value, nameof(value), "Variant descriptor");
        }

        public string Value => _value ?? string.Empty;

        public bool HasValue => _value is not null;

        public bool Equals(VariantDescriptor other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

        public override bool Equals(object? obj) => obj is VariantDescriptor other && Equals(other);

        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

        public override string ToString() => Value;

        public static bool operator ==(VariantDescriptor left, VariantDescriptor right) => left.Equals(right);

        public static bool operator !=(VariantDescriptor left, VariantDescriptor right) => !left.Equals(right);
    }
}
