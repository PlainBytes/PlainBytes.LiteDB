using Avalonia.Media;
using AvaloniaEdit.CodeCompletion;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>What a completion offers.</summary>
public enum SqlCompletionKind
{
    Keyword,
    Function,
}

/// <summary>A word the SQL editor's completion list offers, which replaces the word being typed.</summary>
/// <param name="text">The word, as it is written into the editor.</param>
/// <param name="kind">What the word is, shown beside it.</param>
public sealed class SqlCompletionData(string text, SqlCompletionKind kind) : ICompletionData
{
    /// <summary>What the word is.</summary>
    public SqlCompletionKind Kind { get; } = kind;

    public IImage? Image => null;

    public string Text { get; } = text;

    public object Content => Text;

    public object Description => Kind switch
    {
        SqlCompletionKind.Function => "Function",
        _ => "Keyword",
    };

    public double Priority => 0;

    public void Complete(TextArea textArea, ISegment completionSegment, EventArgs insertionRequestEventArgs) =>
        textArea.Document.Replace(completionSegment, Text);
}

/// <summary>
/// What the SQL editor's completion offers where: the words of <see cref="SqlLanguage"/> by their
/// prefix, and nothing inside strings and comments as <see cref="SqlTokenizer"/> reads them.
/// </summary>
public static class SqlCompletion
{
    /// <summary>The keywords, then the functions, that start with the prefix in any case, each once.</summary>
    public static IReadOnlyList<SqlCompletionData> For(string prefix)
    {
        ArgumentNullException.ThrowIfNull(prefix);

        return SqlLanguage.Keywords.Select(word => new SqlCompletionData(word, SqlCompletionKind.Keyword))
            .Concat(SqlLanguage.Functions.Select(word => new SqlCompletionData(word, SqlCompletionKind.Function)))
            .Where(item => item.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .DistinctBy(item => item.Text, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Whether a character starts a word, as LiteDB reads words.</summary>
    public static bool IsWordStart(char c) => char.IsLetter(c) || c is '_' or '$';

    /// <summary>Whether a character continues a word, as LiteDB reads words.</summary>
    public static bool IsWordPart(char c) => char.IsLetterOrDigit(c) || c is '_' or '$';

    /// <summary>The offset where the word that ends at <paramref name="offset"/> starts, or the offset itself when none does.</summary>
    public static int WordStart(string text, int offset)
    {
        ArgumentNullException.ThrowIfNull(text);

        var start = Math.Clamp(offset, 0, text.Length);
        while (start > 0 && IsWordPart(text[start - 1]))
        {
            start--;
        }

        return start;
    }

    /// <summary>
    /// Whether a caret at <paramref name="offset"/> sits inside a string or a <c>--</c> comment.
    /// A caret just after a string's closing quote is outside it; in a string that never closes it
    /// is inside up to the end of the text.
    /// </summary>
    public static bool IsInStringOrComment(string text, int offset)
    {
        ArgumentNullException.ThrowIfNull(text);

        var previousEnd = 0;
        foreach (var token in SqlTokenizer.Read(text))
        {
            // Between tokens there are only whitespace and comments, so a -- there before the
            // caret with no line break after it is a comment the caret is in.
            if (offset >= previousEnd && offset <= token.Start)
            {
                var gap = text.AsSpan(previousEnd, offset - previousEnd);
                var dashes = gap.LastIndexOf("--", StringComparison.Ordinal);
                return dashes >= 0 && gap[dashes..].IndexOf('\n') < 0;
            }

            if (token.Kind == SqlTokenKind.EndOfText)
            {
                return false;
            }

            if (token.Kind == SqlTokenKind.String && offset > token.Start && offset <= token.End)
            {
                return offset < token.End || !IsClosed(text, token);
            }

            previousEnd = token.End;
        }

        return false;
    }

    /// <summary>Whether a string ends with its quote. An escaped quote at the very end reads as closed.</summary>
    private static bool IsClosed(string text, SqlToken token) =>
        token.End - token.Start >= 2 && text[token.End - 1] == text[token.Start];
}
