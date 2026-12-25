using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Fortuitous.Generators
{
    /// <summary>The document is not JSON, with the line that says so.</summary>
    internal sealed class JsonSyntaxException : Exception
    {
        internal JsonSyntaxException(string message, int line)
            : base(message)
        {
            Line = line;
        }

        /// <summary>Zero-based, which is what Roslyn positions use.</summary>
        internal int Line { get; }
    }

    /// <summary>
    /// A small JSON reader: objects, arrays and strings, with everything else skipped over.
    /// </summary>
    /// <remarks>
    /// Written out rather than referenced. An analyzer runs inside the compiler's process, where
    /// bringing <c>System.Text.Json</c> along means shipping its whole closure and winning a version
    /// fight with whatever the host already loaded; a content document needs a page of code.
    /// <para>
    /// Accepts comments and trailing commas because <c>Fortuitous.Json</c> does. A document that
    /// loads at runtime must not fail here.
    /// </para>
    /// </remarks>
    internal sealed class JsonReader
    {
        // The same limit System.Text.Json applies. Recursion without one is a stack overflow, and
        // this process is the consumer's compiler.
        private const int MaximumDepth = 64;

        private readonly string _text;
        private int _position;
        private int _depth;

        private JsonReader(string text)
        {
            _text = text;
        }

        /// <summary>
        /// Reads a document into dictionaries, lists and strings. Numbers, booleans and null all
        /// read as null: no constant is ever made from one.
        /// </summary>
        internal static object? Read(string text)
        {
            var reader = new JsonReader(text);
            var value = reader.ReadValue();
            reader.SkipTrivia();

            if (reader._position < text.Length)
            {
                throw reader.Error("unexpected text after the end of the document");
            }

            return value;
        }

        private object? ReadValue()
        {
            SkipTrivia();

            switch (Peek())
            {
                case '{': return Nested(ReadObject);
                case '[': return Nested(ReadArray);
                case '"': return ReadString();
                default: return SkipLiteral();
            }
        }

        private object Nested(Func<object> read)
        {
            if (++_depth > MaximumDepth)
            {
                throw Error($"nested more than {MaximumDepth} levels deep");
            }

            _position++;
            var value = read();
            _depth--;
            return value;
        }

        private object ReadObject()
        {
            var properties = new Dictionary<string, object?>(StringComparer.Ordinal);

            while (!TryClose('}'))
            {
                if (Peek() != '"')
                {
                    throw Error("expected a property name in double quotes");
                }

                var name = ReadString();
                SkipTrivia();
                Expect(':');
                properties[name] = ReadValue();
                Separate('}');
            }

            return properties;
        }

        private object ReadArray()
        {
            var items = new List<object?>();

            while (!TryClose(']'))
            {
                items.Add(ReadValue());
                Separate(']');
            }

            return items;
        }

        private bool TryClose(char close)
        {
            SkipTrivia();

            if (Peek() != close)
            {
                return false;
            }

            _position++;
            return true;
        }

        private void Separate(char close)
        {
            SkipTrivia();

            if (Peek() != close)
            {
                Expect(',');
            }
        }

        private void Expect(char expected)
        {
            if (Peek() != expected)
            {
                throw Error($"expected '{expected}'");
            }

            _position++;
        }

        private string ReadString()
        {
            var text = new StringBuilder();
            _position++;

            while (true)
            {
                var c = Next();

                if (c == '"')
                {
                    return text.ToString();
                }

                if (c < ' ')
                {
                    _position--;
                    throw Error("a string is not closed on its own line");
                }

                text.Append(c == '\\' ? ReadEscape() : c);
            }
        }

        private char ReadEscape()
        {
            var c = Next();

            switch (c)
            {
                case '"':
                case '\\':
                case '/': return c;
                case 'b': return '\b';
                case 'f': return '\f';
                case 'n': return '\n';
                case 'r': return '\r';
                case 't': return '\t';
                case 'u':
                    if (_position + 4 <= _text.Length
                        && ushort.TryParse(
                            _text.Substring(_position, 4),
                            NumberStyles.AllowHexSpecifier,
                            CultureInfo.InvariantCulture,
                            out var code))
                    {
                        _position += 4;
                        return (char)code;
                    }

                    break;
            }

            throw Error("unrecognised escape sequence");
        }

        private object? SkipLiteral()
        {
            var start = _position;

            while (_position < _text.Length
                && (char.IsLetterOrDigit(_text[_position]) || "+-.".IndexOf(_text[_position]) >= 0))
            {
                _position++;
            }

            if (_position == start)
            {
                throw Error("expected a value");
            }

            var literal = _text.Substring(start, _position - start);

            if (literal != "true" && literal != "false" && literal != "null"
                && literal[0] != '-' && !(literal[0] >= '0' && literal[0] <= '9'))
            {
                _position = start;
                throw Error($"'{literal}' is not a JSON value");
            }

            return null;
        }

        private void SkipTrivia()
        {
            while (_position < _text.Length)
            {
                var c = _text[_position];

                if (c == ' ' || c == '\t' || c == '\r' || c == '\n' || c == '\uFEFF')
                {
                    _position++;
                }
                else if (Starts("//"))
                {
                    var end = _text.IndexOf('\n', _position);
                    _position = end < 0 ? _text.Length : end;
                }
                else if (Starts("/*"))
                {
                    var end = _text.IndexOf("*/", _position + 2, StringComparison.Ordinal);

                    if (end < 0)
                    {
                        throw Error("a comment is not closed");
                    }

                    _position = end + 2;
                }
                else
                {
                    return;
                }
            }
        }

        private bool Starts(string marker) =>
            string.CompareOrdinal(_text, _position, marker, 0, marker.Length) == 0;

        private char Peek() => _position < _text.Length ? _text[_position] : throw Error("the document ends early");

        private char Next()
        {
            var c = Peek();
            _position++;
            return c;
        }

        private JsonSyntaxException Error(string message)
        {
            var line = 0;

            for (var i = 0; i < _position && i < _text.Length; i++)
            {
                if (_text[i] == '\n')
                {
                    line++;
                }
            }

            return new JsonSyntaxException(message, line);
        }
    }
}
