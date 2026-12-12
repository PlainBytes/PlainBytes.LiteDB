using System.Globalization;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// The parameters a run binds, read from the JSON typed under the editor. An array, such as
/// <c>[1, "x"]</c>, binds <c>@0</c>, <c>@1</c>; an object, such as <c>{"name": "x"}</c>, binds
/// <c>@name</c>; empty text binds none. LiteDB's own <see cref="JsonReader"/> reads the JSON, so
/// it takes what LiteDB takes, such as <c>{"$date": "…"}</c>. Text that does not read says where,
/// in words.
/// </summary>
public sealed class SqlParameters
{
    /// <summary>What the parameters must be, after "Parameters must be".</summary>
    public const string ShapeText = "Parameters must be a JSON array, such as [1, \"x\"], or a JSON object, such as {\"name\": \"x\"}";

    private const string InvalidText = "Parameters are not valid JSON";

    /// <summary>No parameters, as empty text gives.</summary>
    public static readonly SqlParameters None = new(null, null);

    private SqlParameters(BsonDocument? values, string? error)
    {
        Values = values;
        Error = error;
    }

    /// <summary>
    /// The values by name, as <see cref="ILiteDatabase.Execute(string, BsonDocument)"/> takes them:
    /// an array's items under <c>"0"</c>, <c>"1"</c> and on. Null for none or an error.
    /// </summary>
    public BsonDocument? Values { get; }

    /// <summary>Why the text does not read as parameters, with its line and column, or null.</summary>
    public string? Error { get; }

    public bool IsValid => Error is null;

    /// <summary>Reads the parameters from the text. Nothing is thrown: a failure is in <see cref="Error"/>.</summary>
    public static SqlParameters Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return None;
        }

        var reader = new JsonReader(new StringReader(text));
        BsonValue value;
        try
        {
            value = reader.Deserialize();
        }
        catch (LiteException ex) when (ex.ErrorCode == LiteException.UNEXPECTED_TOKEN)
        {
            return Failed(UnexpectedText(text, ex));
        }
        catch (Exception ex)
        {
            return Failed($"{InvalidText}: {ex.Message}");
        }

        if (!value.IsArray && !value.IsDocument)
        {
            return Failed($"{ShapeText}.");
        }

        // The reader stops after the closing bracket or brace, with the next character read ahead.
        var rest = (int)Math.Clamp(reader.Position - 1, 0, text.Length);
        var trailing = FirstNonWhiteSpace(text, rest);
        if (trailing < text.Length)
        {
            var close = value.IsArray ? "]" : "}";
            return Failed($"{InvalidText}: unexpected text after the closing {close}, at {Where(text, trailing)}.");
        }

        if (value.IsDocument)
        {
            return new SqlParameters(value.AsDocument, null);
        }

        var values = new BsonDocument();
        var items = value.AsArray;
        for (var index = 0; index < items.Count; index++)
        {
            values[index.ToString(CultureInfo.InvariantCulture)] = items[index];
        }

        return new SqlParameters(values, null);
    }

    private static SqlParameters Failed(string error) => new(null, error);

    /// <summary>
    /// The error of an unexpected token, at the token LiteDB names. LiteDB reports most positions
    /// off by one (see <see cref="SqlTokenizer"/>), so the text is read again to find the token.
    /// </summary>
    private static string UnexpectedText(string text, LiteException error)
    {
        var candidates = SqlTokenizer.Read(text).Where(token => token.Reported == error.Position).ToList();
        if (candidates.Count == 0)
        {
            var offset = (int)Math.Clamp(error.Position, 0, text.Length);
            return $"{InvalidText}: unexpected text at {Where(text, offset)}.";
        }

        var token = candidates[Math.Max(candidates.FindIndex(candidate => Names(error, candidate)), 0)];
        return token.Kind == SqlTokenKind.EndOfText
            ? $"{InvalidText}: the text ends too soon, at {Where(text, token.Start)}."
            : $"{InvalidText}: unexpected {Quote(text[token.Start..token.End])} at {Where(text, token.Start)}.";
    }

    private static bool Names(LiteException error, SqlToken token)
    {
        var value = token.Kind == SqlTokenKind.EndOfText ? "[EOF]" : token.Value;
        return error.Message.StartsWith($"Unexpected token `{value}`", StringComparison.Ordinal);
    }

    /// <summary>The token as typed, in backticks, cut short when long.</summary>
    private static string Quote(string token) => token.Length <= 20 ? $"`{token}`" : $"`{token[..20]}…`";

    private static int FirstNonWhiteSpace(string text, int from)
    {
        var index = from;
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }

        return index;
    }

    /// <summary>The offset as a line and a column, both counted from 1, such as "line 2, column 5".</summary>
    internal static string Where(string text, int offset)
    {
        offset = Math.Clamp(offset, 0, text.Length);
        var line = 1;
        var lineStart = 0;
        for (var index = 0; index < offset; index++)
        {
            if (text[index] == '\n')
            {
                line++;
                lineStart = index + 1;
            }
        }

        var column = offset - lineStart + 1;
        return string.Create(CultureInfo.InvariantCulture, $"line {line}, column {column}");
    }
}
