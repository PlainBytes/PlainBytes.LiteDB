using PlainBytes.LiteDB.Studio.Features.SqlEditor;

namespace PlainBytes.LiteDB.Studio.Services;

/// <summary>Why <see cref="ReadOnlySql.Check"/> refuses a query, in the order it checks.</summary>
public enum ReadOnlySqlRefusal
{
    /// <summary>The query is one SELECT that only reads.</summary>
    None,

    /// <summary>The SQL is not exactly one SELECT statement, or it can't be read.</summary>
    NotOneSelect,

    /// <summary>The SELECT names <c>$query</c>, which runs any command, writes included.</summary>
    NestedQuery,

    /// <summary>The SELECT has an INTO that may be the keyword of SELECT … INTO, which writes.</summary>
    Into,
}

/// <summary>What <see cref="ReadOnlySql.Check"/> found.</summary>
/// <param name="Refusal">Why the query is refused, or <see cref="ReadOnlySqlRefusal.None"/>.</param>
/// <param name="Select">
/// The one SELECT statement without its trailing <c>;</c>, or null when there is not exactly one.
/// </param>
public sealed record ReadOnlySqlResult(ReadOnlySqlRefusal Refusal, string? Select);

/// <summary>
/// Decides whether SQL is a single SELECT that only reads. It is read with the SQL editor's
/// tokenizer, which reads as the engine does. Anything unclear is refused.
/// </summary>
public static class ReadOnlySql
{
    /// <summary>
    /// Checks, in this order, that the SQL is exactly one SELECT statement, that it names no
    /// <c>$query</c> in any case, and that it has no word INTO, except as the last name of a path
    /// written without spaces: INTO right after a <c>.</c>, which itself comes right after a word,
    /// <c>$</c> or <c>@</c>, as in <c>$.into</c>, <c>@.into</c>, <c>x.into</c> or <c>$.a.into</c>.
    /// Where else the engine reads INTO as a name and where as the SELECT … INTO keyword, which
    /// writes, depends on too many parser details to follow safely, so every other INTO is
    /// refused. A field named into can still be read as <c>$.into</c>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="sql"/> is null.</exception>
    public static ReadOnlySqlResult Check(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);

        try
        {
            return Read(sql);
        }
        catch (Exception)
        {
            // What can't be read is not run.
            return new ReadOnlySqlResult(ReadOnlySqlRefusal.NotOneSelect, null);
        }
    }

    private static ReadOnlySqlResult Read(string sql)
    {
        var script = SqlScript.Split(sql);
        if (script.Statements is not [{ Command: SqlCommand.Select } statement])
        {
            return new ReadOnlySqlResult(ReadOnlySqlRefusal.NotOneSelect, null);
        }

        var nested = false;
        var into = false;
        var end = 0;
        SqlToken? before = null;
        SqlToken? previous = null;
        foreach (var token in SqlTokenizer.Read(statement.Text))
        {
            switch (token.Kind)
            {
                case SqlTokenKind.EndOfText:
                    return Result(statement.Text[..end], nested, into);
                case SqlTokenKind.SemiColon:
                    continue;
                case SqlTokenKind.Word when IsWord(token, "$query"):
                    nested = true;
                    break;
                case SqlTokenKind.Word when IsWord(token, "INTO") && !EndsPath(before, previous, token):
                    into = true;
                    break;
                case SqlTokenKind.Word or SqlTokenKind.String or SqlTokenKind.Other:
                    break;
                default:
                    // A kind this check does not know may hide a write.
                    return new ReadOnlySqlResult(ReadOnlySqlRefusal.NotOneSelect, null);
            }

            before = previous;
            previous = token;
            end = token.End;
        }

        // The tokenizer always ends with EndOfText.
        return new ReadOnlySqlResult(ReadOnlySqlRefusal.NotOneSelect, null);
    }

    private static ReadOnlySqlResult Result(string select, bool nested, bool into)
    {
        var refusal = nested ? ReadOnlySqlRefusal.NestedQuery
            : into ? ReadOnlySqlRefusal.Into
            : ReadOnlySqlRefusal.None;
        return new ReadOnlySqlResult(refusal, select);
    }

    private static bool IsWord(SqlToken token, string word) =>
        token.Kind == SqlTokenKind.Word && string.Equals(token.Value, word, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether <paramref name="word"/> is the last name of a path such as <c>$.into</c>: right
    /// after a <c>.</c> that is right after a word, <c>$</c> or <c>@</c>, with nothing between.
    /// </summary>
    private static bool EndsPath(SqlToken? before, SqlToken? previous, SqlToken word) =>
        previous is { Kind: SqlTokenKind.Other, Value: "." } dot
        && dot.End == word.Start
        && before is { } owner
        && owner.End == dot.Start
        && (owner.Kind == SqlTokenKind.Word || owner is { Kind: SqlTokenKind.Other, Value: "$" or "@" });
}
