namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// Where an error from running one statement sits in the whole script, to mark it in the editor.
/// </summary>
/// <param name="Offset">The offset in the script.</param>
/// <param name="Length">The length in the script. Zero at the end of a statement that stops too soon.</param>
/// <param name="IsWholeStatement">Whether the error has no position, so it covers the whole statement.</param>
public readonly record struct SqlErrorLocation(int Offset, int Length, bool IsWholeStatement)
{
    /// <summary>
    /// Maps an error from running <paramref name="statement"/>'s <see cref="SqlStatement.Text"/>
    /// to the script. Only an unexpected token has a position, and LiteDB reports it off by
    /// one for most tokens (see <see cref="SqlTokenizer"/>), so the statement is read again to
    /// find the token LiteDB names. Any other error, or a position no token matches, covers the
    /// whole statement.
    /// </summary>
    public static SqlErrorLocation From(SqlStatement statement, Exception error)
    {
        ArgumentNullException.ThrowIfNull(statement);
        ArgumentNullException.ThrowIfNull(error);

        return error is LiteException { ErrorCode: LiteException.UNEXPECTED_TOKEN } unexpected
            && UnexpectedToken(statement.Text, unexpected) is { } token
                ? new SqlErrorLocation(statement.Start + token.Start, token.End - token.Start, IsWholeStatement: false)
                : new SqlErrorLocation(statement.Start, statement.Length, IsWholeStatement: true);
    }

    /// <summary>
    /// The token in <paramref name="text"/> that an unexpected-token error from reading it is
    /// about, or null when none is. LiteDB reports the position off by one for most tokens, so
    /// the text is read again with <see cref="SqlTokenizer"/>. Also used for the parameters' JSON,
    /// which LiteDB reads with the same tokenizer.
    /// </summary>
    internal static SqlToken? UnexpectedToken(string text, LiteException unexpected)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(unexpected);

        var candidates = SqlTokenizer.Read(text).Where(token => token.Reported == unexpected.Position).ToList();
        if (candidates.Count == 0)
        {
            return null;
        }

        // Two tokens can report the same position, such as a word and the bracket just after it:
        // LiteDB's own message names the token. A token no candidate has came from another
        // tokenizer, such as the SQL inside $query('...'), so its position means nothing here.
        // Only a custom message, such as "Expected valid operand", names no token.
        var named = candidates.FindIndex(candidate => Names(unexpected, candidate));
        if (named < 0 && unexpected.Message.StartsWith(StandardMessage, StringComparison.Ordinal))
        {
            return null;
        }

        return candidates[Math.Max(named, 0)];
    }

    private const string StandardMessage = "Unexpected token `";

    /// <summary>Whether the message is LiteDB's own for this token.</summary>
    private static bool Names(LiteException error, SqlToken token)
    {
        var value = token.Kind == SqlTokenKind.EndOfText ? "[EOF]" : token.Value;
        return error.Message.StartsWith($"{StandardMessage}{value}` in position {error.Position}.", StringComparison.Ordinal);
    }
}
