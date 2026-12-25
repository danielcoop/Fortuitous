using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Fortuitous.Generators
{
    /// <summary>One name in the document and the text it stands for.</summary>
    internal readonly struct Constant
    {
        internal Constant(string identifier, string value, string label)
        {
            Identifier = identifier;
            Value = value;
            Label = label;
        }

        internal string Identifier { get; }

        internal string Value { get; }

        /// <summary>What an editor shows beside the constant — a card's display name.</summary>
        internal string Label { get; }
    }

    /// <summary>
    /// The constants of one kind — every card, every set — in document order, and the rules that
    /// name them.
    /// </summary>
    /// <remarks>
    /// <b>Named from the id, never from the display name.</b> An id is unique and must never change
    /// (ARCHITECTURE.md §3.3); a display name is shared by every printing of a card and may be
    /// corrected at any time. The display name goes in the documentation comment, which is where
    /// autocomplete shows it.
    /// <para>
    /// <b>Two ids that would share a name get none.</b> Picking a winner, or numbering them, would
    /// mean that adding a card could silently repoint an existing constant at a different one.
    /// </para>
    /// </remarks>
    internal sealed class ConstantGroup
    {
        // Members every class inherits. A field hiding one is a compiler warning in code the
        // consumer cannot edit.
        private static readonly HashSet<string> Inherited = new HashSet<string>(StringComparer.Ordinal)
        {
            "Equals", "Finalize", "GetHashCode", "GetType", "MemberwiseClone", "ReferenceEquals", "ToString",
        };

        private readonly List<string> _values = new List<string>();
        private readonly Dictionary<string, string> _labels = new Dictionary<string, string>(StringComparer.Ordinal);

        internal ConstantGroup(string className, string typeName)
        {
            ClassName = className;
            TypeName = typeName;
        }

        /// <summary>The nested class the constants go in.</summary>
        internal string ClassName { get; }

        /// <summary>The value type each constant holds, or <c>string</c> for a label.</summary>
        internal string TypeName { get; }

        /// <summary>Records a name. Repeats are one constant; the first label wins.</summary>
        internal void Add(string? value, string label)
        {
            if (string.IsNullOrEmpty(value) || _labels.ContainsKey(value!))
            {
                return;
            }

            _values.Add(value!);
            _labels.Add(value!, label);
        }

        /// <summary>Names every value, reporting the ones that cannot have a name.</summary>
        internal List<Constant> Resolve(Action<string> report)
        {
            var owners = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var identifiers = new string?[_values.Count];

            for (var i = 0; i < _values.Count; i++)
            {
                var value = _values[i];

                if (value.Trim().Length != value.Length)
                {
                    // The value types reject this, so a constant would throw when first touched.
                    report($"'{value}' has leading or trailing whitespace, which Fortuitous rejects");
                    continue;
                }

                var identifier = ToIdentifier(value);

                if (identifier.Length == 0)
                {
                    report($"'{value}' contains no letter or digit to make a name from");
                    continue;
                }

                if (identifier == ClassName || Inherited.Contains(identifier))
                {
                    identifier += "_";
                }

                identifiers[i] = identifier;

                if (!owners.TryGetValue(identifier, out var sharing))
                {
                    sharing = new List<string>();
                    owners.Add(identifier, sharing);
                }

                sharing.Add(value);
            }

            var constants = new List<Constant>(_values.Count);

            // Document order, so the output is stable and reads like the document.
            for (var i = 0; i < _values.Count; i++)
            {
                if (identifiers[i] is not { } identifier)
                {
                    continue;
                }

                var sharing = owners[identifier];

                if (sharing.Count == 1)
                {
                    constants.Add(new Constant(identifier, _values[i], _labels[_values[i]]));
                }
                else if (sharing[0] == _values[i])
                {
                    report(
                        $"'{string.Join("', '", sharing)}' would all be named {ClassName}.{identifier}, so none of " +
                        "them is");
                }
            }

            return constants;
        }

        /// <summary>
        /// Turns an id into a C# name: <c>ember-001-foil</c> becomes <c>Ember001Foil</c>.
        /// </summary>
        /// <remarks>
        /// Two runs of digits keep an underscore between them. Set codes and collector numbers make
        /// <c>set1-11</c> and <c>set11-1</c> ordinary ids, and joined up they are the same name.
        /// </remarks>
        internal static string ToIdentifier(string value)
        {
            var name = new StringBuilder(value.Length + 1);
            var startsWord = true;

            foreach (var c in value)
            {
                if (!IsNameCharacter(c))
                {
                    startsWord = true;
                    continue;
                }

                if (startsWord && IsDigit(c) && (name.Length == 0 || IsDigit(name[name.Length - 1])))
                {
                    name.Append('_');
                }

                name.Append(startsWord ? char.ToUpperInvariant(c) : c);
                startsWord = false;
            }

            return name.ToString();
        }

        private static bool IsDigit(char c) =>
            CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.DecimalDigitNumber;

        // The categories C# allows in a name and that read as part of a word. Everything else,
        // surrogate halves included, separates words.
        private static bool IsNameCharacter(char c)
        {
            switch (CharUnicodeInfo.GetUnicodeCategory(c))
            {
                case UnicodeCategory.UppercaseLetter:
                case UnicodeCategory.LowercaseLetter:
                case UnicodeCategory.TitlecaseLetter:
                case UnicodeCategory.ModifierLetter:
                case UnicodeCategory.OtherLetter:
                case UnicodeCategory.LetterNumber:
                case UnicodeCategory.DecimalDigitNumber:
                    return true;
                default:
                    return false;
            }
        }
    }
}
