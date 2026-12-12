using System.Text;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>The statement a LiteDB SQL command starts with, from its first word.</summary>
public enum SqlCommand
{
    /// <summary>The first word is not a command, or there is no word first.</summary>
    Unknown,
    Select,
    Explain,
    Insert,
    Update,
    Delete,
    Create,
    Drop,
    Rename,
    Begin,
    Commit,
    Rollback,
    Checkpoint,
    Rebuild,
    Pragma,
}

/// <summary>
/// One statement of a script: from its first token up to and including its <c>;</c>, or up to its
/// last token when it has no <c>;</c>. Comments and whitespace before the first token belong to
/// no statement.
/// </summary>
/// <param name="Start">The offset of the first token in the script.</param>
/// <param name="Length">The length in the script, with the <c>;</c> if there is one.</param>
/// <param name="Text">The statement's text, to run as it is: engine positions count from its start.</param>
/// <param name="Command">The command, from the first word.</param>
public sealed record SqlStatement(int Start, int Length, string Text, SqlCommand Command)
{
    /// <summary>The offset just after the statement.</summary>
    public int End => Start + Length;
}

/// <summary>
/// A SQL script split into statements. <see cref="ILiteDatabase.Execute(string, BsonDocument)"/>
/// runs only the first statement of a string, so the Studio splits scripts itself, reading
/// strings, escapes and <c>--</c> comments as LiteDB does.
/// </summary>
public sealed class SqlScript
{
    private SqlScript(string text, IReadOnlyList<SqlStatement> statements)
    {
        Text = text;
        Statements = statements;
    }

    /// <summary>The whole script.</summary>
    public string Text { get; }

    /// <summary>The statements, in order. Empty statements, such as a lone <c>;</c>, are left out.</summary>
    public IReadOnlyList<SqlStatement> Statements { get; }

    /// <summary>Splits <paramref name="text"/> at each <c>;</c> outside strings and comments.</summary>
    public static SqlScript Split(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var statements = new List<SqlStatement>();
        SqlToken? first = null;
        var end = 0;
        foreach (var token in SqlTokenizer.Read(text))
        {
            if (token.Kind == SqlTokenKind.EndOfText)
            {
                break;
            }

            if (token.Kind == SqlTokenKind.SemiColon)
            {
                if (first is { } start)
                {
                    statements.Add(Statement(text, start, token.End));
                }

                first = null;
                continue;
            }

            first ??= token;
            end = token.End;
        }

        if (first is { } last)
        {
            statements.Add(Statement(text, last, end));
        }

        return new SqlScript(text, statements);
    }

    /// <summary>
    /// The statement the caret is in: the first one that ends at or after it, so a caret just
    /// after a <c>;</c> is still in that statement and a caret between statements is in the next
    /// one. After the last statement it is the last one. Null when there are no statements.
    /// </summary>
    public SqlStatement? StatementAt(int caret)
    {
        foreach (var statement in Statements)
        {
            if (caret <= statement.End)
            {
                return statement;
            }
        }

        return Statements.Count > 0 ? Statements[^1] : null;
    }

    private static SqlStatement Statement(string text, SqlToken first, int end) =>
        new(first.Start, end - first.Start, text[first.Start..end], CommandOf(first));

    private static SqlCommand CommandOf(SqlToken first) =>
        first.Kind != SqlTokenKind.Word
            ? SqlCommand.Unknown
            : first.Value.ToUpperInvariant() switch
            {
                "SELECT" => SqlCommand.Select,
                "EXPLAIN" => SqlCommand.Explain,
                "INSERT" => SqlCommand.Insert,
                "UPDATE" => SqlCommand.Update,
                "DELETE" => SqlCommand.Delete,
                "CREATE" => SqlCommand.Create,
                "DROP" => SqlCommand.Drop,
                "RENAME" => SqlCommand.Rename,
                "BEGIN" => SqlCommand.Begin,
                "COMMIT" => SqlCommand.Commit,
                "ROLLBACK" => SqlCommand.Rollback,
                "CHECKPOINT" => SqlCommand.Checkpoint,
                "REBUILD" => SqlCommand.Rebuild,
                "PRAGMA" => SqlCommand.Pragma,
                _ => SqlCommand.Unknown,
            };
}

internal enum SqlTokenKind
{
    Word,
    String,
    SemiColon,
    Other,
    EndOfText,
}

/// <param name="Kind">What the token is, as far as the Studio needs to know.</param>
/// <param name="Start">The offset of its first character.</param>
/// <param name="End">The offset just after its last character.</param>
/// <param name="Value">Its value as LiteDB reads it: a string without quotes and escapes, an empty string at the end.</param>
/// <param name="Reported">The position a LiteException reports for it.</param>
internal readonly record struct SqlToken(SqlTokenKind Kind, int Start, int End, string Value, long Reported);

/// <summary>
/// Reads text into tokens as LiteDB's internal tokenizer does, with the position LiteDB reports
/// for each. LiteDB counts one more than the characters read so far, then takes away the
/// token's value length, so the reported position depends on the token:
/// <list type="bullet">
/// <item>a word, a number or a lone <c>$</c>, <c>!</c>, <c>&gt;</c>, <c>&lt;</c> or <c>-</c>: its offset plus one;</item>
/// <item>other punctuation, <c>!=</c>, <c>&gt;=</c> and <c>&lt;=</c>: its offset;</item>
/// <item>a string: its end plus one, less its value's length;</item>
/// <item>the end of the text: the text's length plus one.</item>
/// </list>
/// </summary>
internal static class SqlTokenizer
{
    public static IEnumerable<SqlToken> Read(string text)
    {
        var reader = new Reader(text);
        while (true)
        {
            var token = reader.Next();
            yield return token;
            if (token.Kind == SqlTokenKind.EndOfText)
            {
                yield break;
            }
        }
    }

    private static bool IsWordChar(char c, bool first) =>
        first ? char.IsLetter(c) || c is '_' or '$' : char.IsLetterOrDigit(c) || c is '_' or '$';

    private sealed class Reader(string text)
    {
        private int _index;

        private bool Eof => _index >= text.Length;

        /// <summary>The current character, or <c>\0</c> at the end, as LiteDB holds it.</summary>
        private char Char => Eof ? '\0' : text[_index];

        /// <summary>LiteDB's tokenizer position: one more than the characters read, at most the length plus one.</summary>
        private long Position => _index + 1;

        public SqlToken Next()
        {
            while (!Eof && char.IsWhiteSpace(Char))
            {
                _index++;
            }

            if (Eof)
            {
                return new SqlToken(SqlTokenKind.EndOfText, text.Length, text.Length, string.Empty, Position);
            }

            var start = _index;
            var c = Char;
            switch (c)
            {
                case ';':
                    return Single(SqlTokenKind.SemiColon);
                // LiteDB reads past each of these, & included, before the next token.
                case '{' or '}' or '[' or ']' or '(' or ')' or ',' or ':' or '@' or '#' or '~' or '.' or '&'
                    or '=' or '+' or '*' or '/' or '\\' or '%':
                    return Single(SqlTokenKind.Other);
                case '$':
                    Advance();
                    return IsWordChar(Char, true)
                        ? Created(SqlTokenKind.Word, start, "$" + ReadWord())
                        : Created(SqlTokenKind.Other, start, "$");
                case '!' or '>' or '<':
                    Advance();
                    if (Char == '=')
                    {
                        // Created before the = is read.
                        var token = Created(SqlTokenKind.Other, start, c + "=");
                        Advance();
                        return token with { End = _index };
                    }

                    return Created(SqlTokenKind.Other, start, c.ToString());
                case '-':
                    Advance();
                    if (Char == '-')
                    {
                        while (!Eof && Char != '\n')
                        {
                            Advance();
                        }

                        if (Char == '\n')
                        {
                            Advance();
                        }

                        return Next();
                    }

                    return Created(SqlTokenKind.Other, start, "-");
                case '"' or '\'':
                    return Created(SqlTokenKind.String, start, ReadString(c));
                case >= '0' and <= '9':
                    return Created(SqlTokenKind.Other, start, ReadNumber());
                default:
                    if (IsWordChar(c, true))
                    {
                        return Created(SqlTokenKind.Word, start, ReadWord());
                    }

                    // LiteDB reads past an unknown character and names the next one.
                    Advance();
                    return Created(SqlTokenKind.Other, start, Char.ToString());
            }
        }

        private void Advance()
        {
            if (!Eof)
            {
                _index++;
            }
        }

        /// <summary>A one-character token, created before LiteDB reads past it.</summary>
        private SqlToken Single(SqlTokenKind kind)
        {
            var token = new SqlToken(kind, _index, _index + 1, Char.ToString(), Position - 1);
            Advance();
            return token;
        }

        /// <summary>A token created where the reader is now, as LiteDB creates most tokens.</summary>
        private SqlToken Created(SqlTokenKind kind, int start, string value) =>
            new(kind, start, _index, value, Position - value.Length);

        private string ReadWord()
        {
            var word = new StringBuilder();
            word.Append(Char);
            Advance();
            while (!Eof && IsWordChar(Char, false))
            {
                word.Append(Char);
                Advance();
            }

            return word.ToString();
        }

        private string ReadNumber()
        {
            var number = new StringBuilder();
            number.Append(Char);
            var canDot = true;
            var canE = true;
            var canSign = false;
            Advance();
            while (!Eof && (char.IsDigit(Char) || Char is '+' or '-' or '.' or 'e' or 'E'))
            {
                if (Char == '.')
                {
                    if (!canDot)
                    {
                        break;
                    }

                    canDot = false;
                }
                else if (Char is 'e' or 'E')
                {
                    if (!canE)
                    {
                        break;
                    }

                    canE = false;
                    canSign = true;
                }
                else if (Char is '-' or '+')
                {
                    if (!canSign)
                    {
                        break;
                    }

                    canSign = false;
                }

                number.Append(Char);
                Advance();
            }

            return number.ToString();
        }

        /// <summary>A string without its quotes. A backslash escapes the next character; an unknown escape gives nothing.</summary>
        private string ReadString(char quote)
        {
            var value = new StringBuilder();
            Advance();
            while (!Eof && Char != quote)
            {
                if (Char == '\\')
                {
                    Advance();
                    if (Char == quote)
                    {
                        value.Append(quote);
                    }

                    switch (Char)
                    {
                        case '\\': value.Append('\\'); break;
                        case '/': value.Append('/'); break;
                        case 'b': value.Append('\b'); break;
                        case 'f': value.Append('\f'); break;
                        case 'n': value.Append('\n'); break;
                        case 'r': value.Append('\r'); break;
                        case 't': value.Append('\t'); break;
                        case 'u':
                            var code = 0;
                            for (var i = 0; i < 4; i++)
                            {
                                Advance();
                                code = (code * 16) + HexValue(Char);
                            }

                            value.Append((char)code);
                            break;
                    }
                }
                else
                {
                    value.Append(Char);
                }

                Advance();
            }

            Advance();
            return value.ToString();
        }

        private static int HexValue(char c) => c switch
        {
            >= '0' and <= '9' => c - '0',
            >= 'A' and <= 'F' => c - 'A' + 10,
            >= 'a' and <= 'f' => c - 'a' + 10,
            _ => 0,
        };
    }
}
