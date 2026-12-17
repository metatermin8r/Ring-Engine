using System.Globalization;
using System.Text;

namespace Engine.Core.Scripting;

public sealed record ScriptError(int Line, string Message)
{
    public override string ToString() => $"line {Line}: {Message}";
}

/// <summary>Carries one error from deep inside the compiler to the form being compiled.</summary>
internal sealed class ScriptErrorException(int line, string message) : Exception(message)
{
    public ScriptError Error { get; } = new(line, message);
}

internal enum SyntaxKind
{
    List,
    Symbol,
    Integer,
    Real,
    String,
}

/// <summary>A piece of source text: either a parenthesised list or a single word.</summary>
internal sealed record Syntax(SyntaxKind Kind, int Line, string Text, List<Syntax> Items)
{
    public int Integer { get; init; }

    public float Real { get; init; }
}

/// <summary>Turns source text into nested lists. Knows nothing about what they mean.</summary>
internal sealed class ScriptParser
{
    private readonly string _source;
    private int _position;
    private int _line = 1;

    private ScriptParser(string source) => _source = source;

    public static List<Syntax> Parse(string source)
    {
        var parser = new ScriptParser(source);
        var items = new List<Syntax>();
        while (parser.SkipToNext())
        {
            items.Add(parser.ParseItem(0));
        }

        return items;
    }

    private Syntax ParseItem(int depth)
    {
        int line = _line;
        char c = _source[_position];
        if (c == ')')
        {
            throw new ScriptErrorException(line, "There is a ')' with no matching '('.");
        }

        if (c == '"')
        {
            return ParseString();
        }

        if (c != '(')
        {
            return ParseWord();
        }

        if (depth == ScriptLimits.SourceNesting)
        {
            throw new ScriptErrorException(line, $"Parentheses are nested more than {ScriptLimits.SourceNesting} deep.");
        }

        _position++;
        var items = new List<Syntax>();
        while (true)
        {
            if (!SkipToNext())
            {
                throw new ScriptErrorException(line, "This '(' is never closed.");
            }

            if (_source[_position] == ')')
            {
                _position++;
                return new Syntax(SyntaxKind.List, line, "", items);
            }

            items.Add(ParseItem(depth + 1));
        }
    }

    private Syntax ParseString()
    {
        int line = _line;
        var text = new StringBuilder();
        for (_position++; _position < _source.Length && _source[_position] != '\n'; _position++)
        {
            char c = _source[_position];
            if (c == '"')
            {
                _position++;
                return new Syntax(SyntaxKind.String, line, text.ToString(), []);
            }

            if (c == '\\' && _position + 1 < _source.Length)
            {
                c = _source[++_position] switch
                {
                    'n' => '\n',
                    '"' => '"',
                    '\\' => '\\',
                    _ => throw new ScriptErrorException(line, "Unknown escape in string. Use \\n, \\\" or \\\\."),
                };
            }

            text.Append(c);
        }

        throw new ScriptErrorException(line, "This string is never closed.");
    }

    private Syntax ParseWord()
    {
        int start = _position;
        while (_position < _source.Length
            && !char.IsWhiteSpace(_source[_position])
            && _source[_position] is not ('(' or ')' or '"' or ';'))
        {
            _position++;
        }

        string text = _source[start.._position];
        string digits = text.TrimStart('-', '+', '.');
        if (digits.Length == 0 || !char.IsAsciiDigit(digits[0]))
        {
            return new Syntax(SyntaxKind.Symbol, _line, text, []);
        }

        if (int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int integer))
        {
            return new Syntax(SyntaxKind.Integer, _line, text, []) { Integer = integer };
        }

        const NumberStyles RealStyle = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        if (text.Contains('.')
            && float.TryParse(text, RealStyle, CultureInfo.InvariantCulture, out float real)
            && float.IsFinite(real))
        {
            return new Syntax(SyntaxKind.Real, _line, text, []) { Real = real };
        }

        throw new ScriptErrorException(_line, $"'{text}' is not a valid number.");
    }

    /// <summary>Skips spaces and comments. Returns false at the end of the source.</summary>
    private bool SkipToNext()
    {
        while (_position < _source.Length)
        {
            char c = _source[_position];
            if (c == '\n')
            {
                _line++;
                _position++;
            }
            else if (char.IsWhiteSpace(c))
            {
                _position++;
            }
            else if (c == ';' && _position + 1 < _source.Length && _source[_position + 1] == '*')
            {
                SkipBlockComment();
            }
            else if (c == ';')
            {
                while (_position < _source.Length && _source[_position] != '\n')
                {
                    _position++;
                }
            }
            else
            {
                return true;
            }
        }

        return false;
    }

    private void SkipBlockComment()
    {
        int start = _line;
        for (_position += 2; _position + 1 < _source.Length; _position++)
        {
            if (_source[_position] == '*' && _source[_position + 1] == ';')
            {
                _position += 2;
                return;
            }

            if (_source[_position] == '\n')
            {
                _line++;
            }
        }

        throw new ScriptErrorException(start, "This ';*' comment is never closed with '*;'.");
    }
}
