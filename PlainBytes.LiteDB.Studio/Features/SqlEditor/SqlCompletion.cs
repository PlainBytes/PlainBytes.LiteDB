namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>What the completion offers at a place in the text.</summary>
public enum SqlCompletionPlace
{
    /// <summary>The keywords and functions of <see cref="SqlLanguage"/>.</summary>
    Words,

    /// <summary>
    /// The collections: after <c>FROM</c>, <c>INTO</c>, <c>UPDATE</c>, <c>DELETE</c>,
    /// <c>COLLECTION</c> and the <c>ON</c> of <c>INDEX … ON</c>.
    /// </summary>
    Collections,
}

/// <summary>Where the completion would open: the word it replaces and what it offers.</summary>
/// <param name="Start">The offset where the word being typed starts.</param>
/// <param name="Prefix">The word being typed, up to the caret, maybe empty.</param>
/// <param name="Place">What the completion offers.</param>
public readonly record struct SqlCompletionContext(int Start, string Prefix, SqlCompletionPlace Place);

/// <summary>
/// Where the SQL editor's completion opens and what it offers there, from the text up to the
/// caret as <see cref="SqlTokenizer"/> reads it: nothing inside strings and comments, nothing
/// after <c>@</c> or <c>.</c>, the collections where a statement names one, and otherwise the
/// keywords and functions.
/// </summary>
public static class SqlCompletion
{
    /// <summary>Whether a character starts a word, as LiteDB reads words.</summary>
    public static bool IsWordStart(char c) => char.IsLetter(c) || c is '_' or '$';

    /// <summary>Whether a character continues a word, as LiteDB reads words.</summary>
    public static bool IsWordPart(char c) => char.IsLetterOrDigit(c) || c is '_' or '$';

    /// <summary>
    /// Where the completion opens for a caret at <paramref name="caret"/>, or null where it must
    /// not open. Reads only the text before the caret.
    /// </summary>
    public static SqlCompletionContext? At(string text, int caret)
    {
        ArgumentNullException.ThrowIfNull(text);

        var before = text[..Math.Clamp(caret, 0, text.Length)];
        var tokens = SqlTokenizer.Read(before).ToList();
        if (IsInStringOrComment(before, before.Length, tokens))
        {
            return null;
        }

        var start = WordStart(before, before.Length);
        // After @ comes a parameter and after . a field, neither a keyword nor a collection.
        if (start > 0 && before[start - 1] is '@' or '.')
        {
            return null;
        }

        var place = NamesCollection(tokens.TakeWhile(token => token.End <= start && token.Kind != SqlTokenKind.EndOfText))
            ? SqlCompletionPlace.Collections
            : SqlCompletionPlace.Words;
        return new SqlCompletionContext(start, before[start..], place);
    }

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

        return IsInStringOrComment(text, offset, SqlTokenizer.Read(text));
    }

    /// <summary>As <see cref="IsInStringOrComment(string, int)"/>, with the text's tokens already read.</summary>
    private static bool IsInStringOrComment(string text, int offset, IEnumerable<SqlToken> tokens)
    {
        var previousEnd = 0;
        foreach (var token in tokens)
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

    /// <summary>
    /// Whether the statement that the tokens end in names a collection next: its last token is
    /// <c>FROM</c>, <c>INTO</c>, <c>DELETE</c>, <c>COLLECTION</c>, an <c>UPDATE</c> that doesn't
    /// follow <c>FOR</c>, or the first <c>ON</c> after <c>INDEX</c>.
    /// </summary>
    private static bool NamesCollection(IEnumerable<SqlToken> tokens)
    {
        SqlToken? last = null;
        SqlToken? previous = null;
        var index = false;
        var onAfterIndex = false;
        foreach (var token in tokens)
        {
            if (token.Kind == SqlTokenKind.SemiColon)
            {
                (last, previous, index, onAfterIndex) = (null, null, false, false);
                continue;
            }

            if (Is(token, "INDEX"))
            {
                index = true;
            }
            else if (Is(token, "ON"))
            {
                // Only the ON of INDEX … ON names a collection; the INDEX is used up by it.
                onAfterIndex = index;
                index = false;
            }

            previous = last;
            last = token;
        }

        if (last is not { Kind: SqlTokenKind.Word } word)
        {
            return false;
        }

        return word.Value.ToUpperInvariant() switch
        {
            "FROM" or "INTO" or "DELETE" or "COLLECTION" => true,
            "UPDATE" => previous is not { } before || !Is(before, "FOR"),
            "ON" => onAfterIndex,
            _ => false,
        };
    }

    private static bool Is(SqlToken token, string word) =>
        token.Kind == SqlTokenKind.Word && string.Equals(token.Value, word, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a string ends with its quote. An escaped quote at the very end reads as closed.</summary>
    private static bool IsClosed(string text, SqlToken token) =>
        token.End - token.Start >= 2 && text[token.End - 1] == text[token.Start];
}
