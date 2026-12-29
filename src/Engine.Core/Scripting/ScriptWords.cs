using System.Collections.Immutable;
using System.Text;

namespace Engine.Core.Scripting;

/// <summary>What a piece of a script's text is, for showing it in colors.</summary>
public enum ScriptWordKind
{
    /// <summary>Parentheses.</summary>
    Bracket,
    Comment,
    Text,
    Number,

    /// <summary>Part of the language, such as <c>if</c> or <c>sleep_until</c>.</summary>
    Form,

    /// <summary>A kind of script, or a type.</summary>
    Type,

    /// <summary>Any other word: a function, a global, or the name of something in the level.</summary>
    Word,
}

/// <param name="Start">Where in its line it begins.</param>
public readonly record struct ScriptWord(int Start, int Length, ScriptWordKind Kind);

/// <summary>
/// Splits a script's text into words for an editor to show. Unlike the parser it takes
/// any text, however broken, since a script with a mistake in it has to be shown as well.
/// </summary>
public static class ScriptWords
{
    private const string UntilForm = "(sleep_until";

    private static readonly ImmutableHashSet<string> Types =
    [
        "startup", "dormant", "continuous", "static",
        "void", "boolean", "short", "long", "real", "string", "object", "object_list",
    ];

    /// <summary>The words of each line, in order. The spaces between them are left out.</summary>
    public static ImmutableArray<ImmutableArray<ScriptWord>> Split(string source)
    {
        var lines = ImmutableArray.CreateBuilder<ImmutableArray<ScriptWord>>();
        bool isInComment = false;
        foreach (string line in source.Split('\n'))
        {
            lines.Add(SplitLine(line, ref isInComment));
        }

        return lines.ToImmutable();
    }

    /// <summary>What the first <c>sleep_until</c> at or after a line waits for, on one line. Null if there is none.</summary>
    /// <param name="line">Counted from 1.</param>
    public static string? FindCondition(string source, int line)
    {
        int start = 0;
        for (int i = 1; i < line; i++)
        {
            start = source.IndexOf('\n', start) + 1;
            if (start == 0)
            {
                return null;
            }
        }

        start = source.IndexOf(UntilForm, start, StringComparison.Ordinal);
        if (start < 0)
        {
            return null;
        }

        string rest = source[(start + UntilForm.Length)..];
        string[] lines = rest.Split('\n');
        ImmutableArray<ImmutableArray<ScriptWord>> words = Split(rest);
        var text = new StringBuilder();
        int depth = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            foreach (ScriptWord word in words[i].Where(word => word.Kind != ScriptWordKind.Comment))
            {
                string piece = lines[i].Substring(word.Start, word.Length);
                depth += piece == "(" ? 1 : piece == ")" ? -1 : 0;
                if (text.Length > 0 && piece != ")" && text[^1] != '(')
                {
                    text.Append(' ');
                }

                text.Append(piece);
                if (depth <= 0)
                {
                    return text.ToString();
                }
            }
        }

        return null;
    }

    private static ImmutableArray<ScriptWord> SplitLine(string line, ref bool isInComment)
    {
        var words = ImmutableArray.CreateBuilder<ScriptWord>();
        int at = 0;
        while (at < line.Length)
        {
            int start = at;
            if (isInComment)
            {
                int end = line.IndexOf("*;", at, StringComparison.Ordinal);
                isInComment = end < 0;
                at = end < 0 ? line.Length : end + 2;
                words.Add(new ScriptWord(start, at - start, ScriptWordKind.Comment));
            }
            else if (char.IsWhiteSpace(line[at]))
            {
                at++;
            }
            else if (line[at] == ';')
            {
                if (at + 1 < line.Length && line[at + 1] == '*')
                {
                    int end = line.IndexOf("*;", at + 2, StringComparison.Ordinal);
                    isInComment = end < 0;
                    at = end < 0 ? line.Length : end + 2;
                }
                else
                {
                    at = line.Length;
                }

                words.Add(new ScriptWord(start, at - start, ScriptWordKind.Comment));
            }
            else if (line[at] is '(' or ')')
            {
                at++;
                words.Add(new ScriptWord(start, 1, ScriptWordKind.Bracket));
            }
            else if (line[at] == '"')
            {
                for (at++; at < line.Length && line[at] != '"'; at++)
                {
                    if (line[at] == '\\')
                    {
                        at++;
                    }
                }

                at = Math.Min(at + 1, line.Length);
                words.Add(new ScriptWord(start, at - start, ScriptWordKind.Text));
            }
            else
            {
                while (at < line.Length && !char.IsWhiteSpace(line[at]) && line[at] is not ('(' or ')' or '"' or ';'))
                {
                    at++;
                }

                words.Add(new ScriptWord(start, at - start, FindKind(line[start..at])));
            }
        }

        return words.ToImmutable();
    }

    private static ScriptWordKind FindKind(string word)
    {
        string digits = word.TrimStart('-', '+', '.');
        return digits.Length > 0 && char.IsAsciiDigit(digits[0]) || word is "true" or "false" or "none" ? ScriptWordKind.Number
            : ScriptLanguage.IsReserved(word) ? ScriptWordKind.Form
            : Types.Contains(word) ? ScriptWordKind.Type
            : ScriptWordKind.Word;
    }
}
