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

    /// <summary>
    /// The fields of the statement's collection: after <c>$.</c> or <c>@.</c>, or their nested
    /// fields after <c>$.a.</c> or <c>@.a.</c>.
    /// </summary>
    Fields,
}

/// <summary>Where the completion would open: the word it replaces and what it offers.</summary>
/// <param name="Start">The offset where the word being typed starts.</param>
/// <param name="Prefix">The word being typed, up to the caret, maybe empty.</param>
/// <param name="Place">What the completion offers.</param>
/// <param name="Collection">
/// The collection the caret's clause refers to: the statement's <c>FROM</c> collection, otherwise
/// the first one it names. Null when it names none.
/// </param>
/// <param name="Parent">For <see cref="SqlCompletionPlace.Fields"/>, the field whose nested fields come next, or null for the top level.</param>
public readonly record struct SqlCompletionContext(
    int Start,
    string Prefix,
    SqlCompletionPlace Place,
    string? Collection = null,
    string? Parent = null);

/// <summary>
/// Where the SQL editor's completion opens and what it offers there, from the caret's statement
/// as <see cref="SqlTokenizer"/> reads it: nothing inside strings and comments, nothing after
/// <c>@</c> or after a <c>.</c> that ends no field path, the fields after <c>$.</c> and
/// <c>@.</c>, the collections where a statement names one, and otherwise the keywords and
/// functions.
/// </summary>
public static class SqlCompletion
{
    /// <summary>Whether a character starts a word, as LiteDB reads words.</summary>
    public static bool IsWordStart(char c) => char.IsLetter(c) || c is '_' or '$';

    /// <summary>Whether a character continues a word, as LiteDB reads words.</summary>
    public static bool IsWordPart(char c) => char.IsLetterOrDigit(c) || c is '_' or '$';

    /// <summary>How far past the caret the caret's statement is read, at most, to find its collection.</summary>
    public const int LookAhead = 64 * 1024;

    /// <summary>
    /// Where the completion opens for a caret at <paramref name="caret"/>, or null where it must
    /// not open. Reads the text from its start, which strings and comments need, and past the
    /// caret up to the end of the caret's statement or <see cref="LookAhead"/> characters,
    /// whichever comes first.
    /// </summary>
    public static SqlCompletionContext? At(string text, int caret)
    {
        ArgumentNullException.ThrowIfNull(text);

        caret = Math.Clamp(caret, 0, text.Length);
        var tokens = TokensTo(text, caret);
        if (IsInStringOrComment(text, caret, tokens))
        {
            return null;
        }

        var start = WordStart(text, caret);
        var prefix = text[start..caret];

        // The statement's tokens, and those of it before the word being typed.
        var first = tokens.FindLastIndex(token => token.Kind == SqlTokenKind.SemiColon && token.End <= start) + 1;
        var statement = tokens.Skip(first).Where(token => token.Kind is not (SqlTokenKind.SemiColon or SqlTokenKind.EndOfText)).ToList();
        var head = statement.TakeWhile(token => token.End <= start).ToList();
        var collection = CollectionOf(statement);

        if (start > 0 && text[start - 1] == '.')
        {
            // After a dot only a field path goes on, and only on a statement with a collection.
            return collection is not null && FieldPath(head, start) is { } path
                ? new SqlCompletionContext(start, prefix, SqlCompletionPlace.Fields, collection, path.Parent)
                : null;
        }

        // After @ comes a parameter.
        if (start > 0 && text[start - 1] == '@')
        {
            return null;
        }

        var state = new CollectionState();
        foreach (var token in head)
        {
            state.Step(token);
        }

        return state.NamesNext
            ? new SqlCompletionContext(start, prefix, SqlCompletionPlace.Collections)
            : new SqlCompletionContext(start, prefix, SqlCompletionPlace.Words, collection);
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
    /// The tokens up to the end of the caret's statement: its <c>;</c>, the end of the text, or
    /// the first token that starts more than <see cref="LookAhead"/> past the caret.
    /// </summary>
    private static List<SqlToken> TokensTo(string text, int caret)
    {
        var tokens = new List<SqlToken>();
        foreach (var token in SqlTokenizer.Read(text))
        {
            if (token.Kind != SqlTokenKind.EndOfText && token.Start > caret + LookAhead)
            {
                break;
            }

            tokens.Add(token);
            if (token.Kind == SqlTokenKind.SemiColon && token.Start >= caret)
            {
                break;
            }
        }

        return tokens;
    }

    /// <summary>
    /// The collection a statement's clauses refer to: the one after <c>FROM</c>, so that a
    /// <c>SELECT … INTO</c> takes its source, otherwise the first one it names.
    /// </summary>
    private static string? CollectionOf(IReadOnlyList<SqlToken> statement)
    {
        var state = new CollectionState();
        string? first = null;
        for (var i = 0; i < statement.Count - 1; i++)
        {
            state.Step(statement[i]);
            if (state.NamesNext && statement[i + 1] is { Kind: SqlTokenKind.Word } name)
            {
                if (Is(statement[i], "FROM"))
                {
                    return name.Value;
                }

                first ??= name.Value;
            }
        }

        return first;
    }

    /// <summary>
    /// The field path that the dot just before <paramref name="start"/> ends, written without
    /// spaces: <c>$.</c> or <c>@.</c> for the top level, <c>$.a.</c> or <c>$.['a b'].</c> for the
    /// fields nested in <c>a</c>. Null for any other dot, such as <c>a.b</c>.
    /// </summary>
    private static PathEnd? FieldPath(List<SqlToken> head, int start)
    {
        var i = head.Count - 1;
        if (i < 0 || !IsOther(head[i], ".") || head[i].End != start)
        {
            return null;
        }

        if (i >= 1 && IsRoot(head[i - 1]) && head[i - 1].End == head[i].Start)
        {
            return new PathEnd(null);
        }

        // $.a. or $.['a b'].
        string? parent = null;
        var j = i - 1;
        if (j >= 0 && head[j].Kind == SqlTokenKind.Word && head[j].End == head[i].Start)
        {
            parent = head[j].Value;
            j--;
        }
        else if (j >= 2 && IsOther(head[j], "]") && head[j - 1].Kind == SqlTokenKind.String && IsOther(head[j - 2], "["))
        {
            parent = head[j - 1].Value;
            j -= 3;
        }

        return parent is not null && j >= 1 && IsOther(head[j], ".") && IsRoot(head[j - 1]) && head[j - 1].End == head[j].Start
            ? new PathEnd(parent)
            : null;
    }

    /// <summary>Where a field path ends in a dot: at the top level, or in the fields of <paramref name="Parent"/>.</summary>
    private readonly record struct PathEnd(string? Parent);

    private static bool IsRoot(SqlToken token) => IsOther(token, "$") || IsOther(token, "@");

    private static bool IsOther(SqlToken token, string value) =>
        token.Kind == SqlTokenKind.Other && token.Value == value;

    /// <summary>
    /// Reads a statement token by token and tells whether the next token names a collection: the
    /// last one is <c>FROM</c>, <c>INTO</c>, <c>DELETE</c>, <c>COLLECTION</c>, an <c>UPDATE</c>
    /// that doesn't follow <c>FOR</c>, or the first <c>ON</c> after <c>INDEX</c>.
    /// </summary>
    private struct CollectionState
    {
        private SqlToken? _last;
        private SqlToken? _previous;
        private bool _index;
        private bool _onAfterIndex;

        public void Step(SqlToken token)
        {
            if (token.Kind == SqlTokenKind.SemiColon)
            {
                this = default;
                return;
            }

            if (Is(token, "INDEX"))
            {
                _index = true;
            }
            else if (Is(token, "ON"))
            {
                // Only the ON of INDEX … ON names a collection; the INDEX is used up by it.
                _onAfterIndex = _index;
                _index = false;
            }

            _previous = _last;
            _last = token;
        }

        public readonly bool NamesNext =>
            _last is { Kind: SqlTokenKind.Word } word
            && word.Value.ToUpperInvariant() switch
            {
                "FROM" or "INTO" or "DELETE" or "COLLECTION" => true,
                "UPDATE" => _previous is not { } before || !Is(before, "FOR"),
                "ON" => _onAfterIndex,
                _ => false,
            };
    }

    private static bool Is(SqlToken token, string word) =>
        token.Kind == SqlTokenKind.Word && string.Equals(token.Value, word, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a string ends with its quote. An escaped quote at the very end reads as closed.</summary>
    private static bool IsClosed(string text, SqlToken token) =>
        token.End - token.Start >= 2 && text[token.End - 1] == text[token.Start];
}
