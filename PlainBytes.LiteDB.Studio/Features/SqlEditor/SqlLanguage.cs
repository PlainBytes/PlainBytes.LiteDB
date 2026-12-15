namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// The words of LiteDB SQL, as data: the highlighting colours them and a completion list can
/// offer them. Words are upper case; LiteDB reads them in any case.
/// </summary>
public static class SqlLanguage
{
    /// <summary>The statements LiteDB runs, by their leading words.</summary>
    public static IReadOnlyList<string> Commands { get; } =
    [
        "SELECT",
        "EXPLAIN",
        "INSERT INTO",
        "UPDATE",
        "DELETE",
        "CREATE INDEX",
        "CREATE UNIQUE INDEX",
        "DROP INDEX",
        "DROP COLLECTION",
        "RENAME COLLECTION",
        "BEGIN",
        "BEGIN TRANSACTION",
        "COMMIT",
        "ROLLBACK",
        "CHECKPOINT",
        "REBUILD",
        "PRAGMA",
    ];

    /// <summary>The reserved words of statements and expressions, including the literals.</summary>
    public static IReadOnlyList<string> Keywords { get; } =
    [
        "SELECT", "EXPLAIN", "INCLUDE", "FROM", "INTO", "WHERE", "GROUP", "BY", "HAVING", "ORDER",
        "ASC", "DESC", "LIMIT", "OFFSET", "FOR", "UPDATE", "INSERT", "VALUES", "DELETE", "SET",
        "CREATE", "UNIQUE", "INDEX", "ON", "DROP", "COLLECTION", "RENAME", "TO", "BEGIN", "TRANS",
        "TRANSACTION", "COMMIT", "ROLLBACK", "CHECKPOINT", "REBUILD", "PRAGMA",
        "AND", "OR", "LIKE", "BETWEEN", "IN", "ALL", "ANY", "AS",
        "TRUE", "FALSE", "NULL",
    ];

    /// <summary>The functions of LiteDB expressions.</summary>
    public static IReadOnlyList<string> Functions { get; } =
    [
        "ABS", "ARRAY", "AVG", "BINARY", "BOOL", "BOOLEAN", "COALESCE", "CONCAT", "COUNT", "DATE",
        "DATEADD", "DATEDIFF", "DATETIME", "DATETIME_UTC", "DATE_UTC", "DAY", "DECIMAL", "DISTINCT",
        "DOUBLE", "EXCEPT", "EXTEND", "FILTER", "FIRST", "FORMAT", "GUID", "HOUR", "IIF", "INDEXOF",
        "INT", "IS_ARRAY", "IS_BINARY", "IS_BOOL", "IS_BOOLEAN", "IS_DATE", "IS_DATETIME", "IS_DECIMAL",
        "IS_DOCUMENT", "IS_DOUBLE", "IS_GUID", "IS_INT", "IS_LONG", "IS_MATCH", "IS_MAXVALUE",
        "IS_MINVALUE", "IS_NULL", "IS_NUMBER", "IS_OBJECTID", "IS_STRING", "ITEMS", "JOIN", "JSON",
        "KEYS", "LAST", "LENGTH", "LONG", "LOWER", "LPAD", "LTRIM", "MAP", "MATCH", "MAX", "MAXVALUE",
        "MIN", "MINUTE", "MINVALUE", "MONTH", "NOW", "NOW_UTC", "OBJECTID", "OID_CREATIONTIME", "POW",
        "RANDOM", "REPLACE", "ROUND", "RPAD", "RTRIM", "SECOND", "SORT", "SPLIT", "STRING", "SUBSTRING",
        "SUM", "TODAY", "TOP", "TO_LOCAL", "TO_UTC", "TRIM", "UNION", "UPPER", "YEAR",
    ];

    /// <summary>
    /// Whether a character starts a word, as LiteDB's tokenizer reads words: a letter, <c>_</c>
    /// or <c>$</c>. The one word rule of the editor: the tokenizer, the completion and the names
    /// all use it.
    /// </summary>
    public static bool IsWordStart(char c) => char.IsLetter(c) || c is '_' or '$';

    /// <summary>
    /// <see cref="IsWordPart"/> as a regular expression character class, for the highlighting,
    /// whose rules are regular expressions: <c>\p{L}</c> holds the letters <see cref="char.IsLetter(char)"/>
    /// takes and <c>\p{Nd}</c> the digits <see cref="char.IsDigit(char)"/> takes.
    /// </summary>
    public const string WordPartClass = "[" + WordPartChars + "]";

    /// <summary>The characters <see cref="WordPartClass"/> holds, without its brackets, to add others to.</summary>
    public const string WordPartChars = @"\p{L}\p{Nd}_$";

    /// <summary>Whether a character continues a word, as LiteDB's tokenizer reads words: a letter, a digit, <c>_</c> or <c>$</c>.</summary>
    public static bool IsWordPart(char c) => char.IsLetterOrDigit(c) || c is '_' or '$';

    /// <summary>
    /// Whether LiteDB reads <paramref name="name"/> as one word: <see cref="IsWordStart"/>, then
    /// <see cref="IsWordPart"/>. Collection names are always words.
    /// </summary>
    public static bool IsWord(string name)
    {
        if (string.IsNullOrEmpty(name) || !IsWordStart(name[0]))
        {
            return false;
        }

        for (var i = 1; i < name.Length; i++)
        {
            if (!IsWordPart(name[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The collection name as LiteDB SQL reads it after <c>FROM</c> or <c>INTO</c>. LiteDB has no
    /// quoted or bracketed form for a collection, and it only creates collections whose names are
    /// words, so the name is written as it is, even when it is also a keyword.
    /// </summary>
    /// <exception cref="ArgumentException">The name is not a word, so SQL can't name it.</exception>
    public static string Collection(string name)
    {
        if (!IsWord(name))
        {
            throw new ArgumentException($"The collection name '{name}' can't be written in LiteDB SQL.", nameof(name));
        }

        return name;
    }

    /// <summary>
    /// The $system collections that read nothing without a parameter, such as
    /// <c>$file('data.json')</c> or <c>$query('SELECT ...')</c>.
    /// </summary>
    public static IReadOnlyList<string> ParameterCollections { get; } = ["$file", "$query"];

    private static readonly Dictionary<string, string> ParameterExamples = new(StringComparer.OrdinalIgnoreCase)
    {
        ["$file"] = "'data.json'",
        ["$query"] = "'SELECT $ FROM collection'",
    };

    /// <summary>Whether the collection is a $system collection that needs a parameter to read.</summary>
    public static bool NeedsParameter(string collection) =>
        ParameterCollections.Contains(collection, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The query that opens on a collection: its first 100 documents. On a $system collection that
    /// needs a parameter it is an example, commented out so that running it as it is does nothing.
    /// </summary>
    public static string SelectFirst(string collection) =>
        NeedsParameter(collection)
            ? $"-- {Collection(collection)} needs a parameter: fill it in and remove the --\n"
              + $"-- SELECT $ FROM {collection}({ParameterExamples[collection]});"
            : $"SELECT $ FROM {Collection(collection)} LIMIT 100;";
}
