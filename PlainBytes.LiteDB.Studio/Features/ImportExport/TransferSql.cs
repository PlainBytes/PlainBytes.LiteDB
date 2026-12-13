using System.Globalization;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using Json = System.Text.Json.JsonSerializer;

namespace PlainBytes.LiteDB.Studio.Features.ImportExport;

/// <summary>What an export reads: a whole collection, or the documents of one SELECT.</summary>
public abstract record ExportSource
{
    private ExportSource()
    {
    }

    /// <summary>Every document of a collection.</summary>
    public static ExportSource FromCollection(string name) => new Collection(SqlLanguage.Collection(name));

    /// <summary>
    /// The documents of one SELECT statement, which runs through the engine's experimental
    /// <c>$query</c>, so it has no row limit. A <c>;</c> at its end is dropped.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The SQL is not exactly one SELECT, it is a SELECT … INTO, which writes, or it names
    /// <c>$query</c>, which runs any command, writes included.
    /// </exception>
    public static ExportSource FromQuery(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);

        var script = SqlScript.Split(sql);
        if (script.Statements is not [{ Command: SqlCommand.Select } statement])
        {
            throw new ArgumentException("An export query must be one SELECT statement.", nameof(sql));
        }

        var tokens = SqlTokenizer.Read(statement.Text).ToList();
        if (tokens.Any(token => IsWord(token, "$query")))
        {
            throw new ArgumentException("An export query can't use $query, which can run any command.", nameof(sql));
        }

        for (var index = 1; index < tokens.Count; index++)
        {
            if (IsWord(tokens[index], "INTO") && EndsExpression(tokens, index - 1))
            {
                throw new ArgumentException(
                    "An export query can't use SELECT … INTO. A field named into can't be told apart from the keyword here: write it as $.into, or put AS before it when it is an alias.",
                    nameof(sql));
            }
        }

        var end = tokens.LastOrDefault(token => token.Kind is not (SqlTokenKind.EndOfText or SqlTokenKind.SemiColon)).End;
        return new Query(statement.Text[..end]);
    }

    private static bool IsWord(SqlToken token, string word) =>
        token.Kind == SqlTokenKind.Word && string.Equals(token.Value, word, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether the token can end a SELECT field, so an INTO after it is read as the keyword, as
    /// LiteDB reads it. After SELECT, AS, a dot, a comma, an opening bracket or an operator, INTO is
    /// a field or alias name. When unsure, it counts as the keyword, so the query is refused.
    /// </summary>
    private static bool EndsExpression(List<SqlToken> tokens, int index)
    {
        var token = tokens[index];
        if (index == 0 || IsWord(token, "AS"))
        {
            return false;
        }

        return token.Kind != SqlTokenKind.Other
            || token.Value is ")" or "]" or "}" or "*" or "$"
            || char.IsDigit(token.Value[0]);
    }

    /// <summary>A collection, by a name SQL can write.</summary>
    public sealed record Collection(string Name) : ExportSource;

    /// <summary>One SELECT, without a <c>;</c>.</summary>
    public sealed record Query(string Sql) : ExportSource;
}

/// <summary>
/// The SQL of imports and exports. Both go through the engine's <c>$file</c> collection, which
/// hands the file to its JSON or CSV reader and writer by the <c>format</c> option. The options
/// are a JSON literal written with <see cref="System.Text.Json.JsonSerializer"/>, as SQL takes no
/// parameters there.
/// <para>The engine's limits, pinned by EngineFileFormatTests:</para>
/// <list type="bullet">
/// <item>With <c>overwritten</c> it writes over a file without truncating it, so the Studio writes
/// to a new file and moves it into place.</item>
/// <item>An empty result writes no file at all.</item>
/// <item>JSON keeps every BSON type; doubles keep at most 9 decimals, and NaN and infinities become null.</item>
/// <item>CSV takes its header from the first document: fields only later documents have are dropped,
/// and header names are written unquoted.</item>
/// <item>CSV writes strings JSON-escaped, so quotes, backslashes and line breaks in them do not read
/// back as they were. Nested documents, arrays, nulls and missing fields are written as <c>null</c>.</item>
/// <item>CSV reads every value back as a string.</item>
/// <item>An export query can read any file the user can read, through <c>$file({filename: …})</c> as
/// its source, and a FIFO or a device there blocks the export until it ends.</item>
/// <item>The CSV writer ends without a line break, and the reader drops a last row with no line
/// break after it, so the Studio adds one on export and before import.</item>
/// </list>
/// </summary>
public static class TransferSql
{
    /// <summary>
    /// <c>SELECT $ INTO $file({…}) FROM collection</c>, or <c>FROM $query("…")</c> for a query.
    /// The file must not exist: the engine refuses to write over it.
    /// </summary>
    public static string Export(ExportSource source, string filename, TransferOptions options)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(options);

        var from = source switch
        {
            ExportSource.Collection collection => collection.Name,
            ExportSource.Query query => $"$query({Json.Serialize(query.Sql)})",
            _ => throw new ArgumentOutOfRangeException(nameof(source)),
        };

        var settings = Settings(filename, options);
        if (options.Format == TransferFormat.Json)
        {
            settings["pretty"] = options.Pretty;
        }
        else
        {
            settings["header"] = options.Header;
        }

        return $"SELECT $ INTO {File(settings)} FROM {from}";
    }

    /// <summary>
    /// <c>SELECT $ INTO collection:OBJECTID FROM $file({…})</c>. Documents without an _id get an
    /// ObjectId; the collection is created if it does not exist.
    /// </summary>
    /// <exception cref="ArgumentException">The name is not a user collection SQL can write.</exception>
    public static string Import(string collection, string filename, TransferOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var name = SqlLanguage.Collection(collection);
        if (name.StartsWith('$'))
        {
            throw new ArgumentException($"Can't import into the system collection '{name}'.", nameof(collection));
        }

        return $"SELECT $ INTO {name}:OBJECTID FROM {File(ImportSettings(filename, options))}";
    }

    /// <summary>
    /// <c>SELECT $ FROM $file({…}) LIMIT n</c>: the first documents an import of the file would
    /// insert, read with the same options.
    /// </summary>
    public static string Preview(string filename, TransferOptions options, int limit)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        return string.Create(CultureInfo.InvariantCulture, $"SELECT $ FROM {File(ImportSettings(filename, options))} LIMIT {limit}");
    }

    private static Dictionary<string, object> ImportSettings(string filename, TransferOptions options)
    {
        var settings = Settings(filename, options);
        if (options.Format == TransferFormat.Csv && options.Fields is { } fields)
        {
            settings["header"] = fields;
        }

        return settings;
    }

    private static Dictionary<string, object> Settings(string filename, TransferOptions options)
    {
        ArgumentException.ThrowIfNullOrEmpty(filename);

        var settings = new Dictionary<string, object>
        {
            ["filename"] = filename,
            ["format"] = options.Format.EngineName(),
            ["encoding"] = options.Encoding,
        };

        if (options.Format == TransferFormat.Csv)
        {
            settings["delimiter"] = options.Delimiter.ToString();
        }

        return settings;
    }

    private static string File(Dictionary<string, object> settings) =>
        $"$file({Json.Serialize(settings)})";
}
