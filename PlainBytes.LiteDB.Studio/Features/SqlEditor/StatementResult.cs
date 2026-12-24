using System.Globalization;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>What running one statement gave.</summary>
public enum StatementResultKind
{
    /// <summary>Documents, shown in a grid.</summary>
    Documents,

    /// <summary>Values that are not all documents, such as the result of a PRAGMA or a CHECKPOINT.</summary>
    Scalar,

    /// <summary>How many documents a write changed: INSERT, UPDATE, DELETE and SELECT INTO.</summary>
    Affected,

    /// <summary>The statement failed. A run stops at its first failure.</summary>
    Error,
}

/// <summary>
/// The result of one statement of a run: its documents, its values, how many documents it changed,
/// or why it failed. The values are read on the worker and kept, at most <see cref="SqlRunner.Limit"/> of them.
/// </summary>
public sealed class StatementResult
{
    private StatementResult(int number, SqlStatement statement, StatementResultKind kind)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(number);
        ArgumentNullException.ThrowIfNull(statement);

        Number = number;
        Statement = statement;
        Kind = kind;
    }

    /// <summary>The statement's number in its run, from 1.</summary>
    public int Number { get; }

    public SqlStatement Statement { get; }

    public StatementResultKind Kind { get; }

    /// <summary>The documents or values read, in order. Empty for an affected count and an error.</summary>
    public IReadOnlyList<BsonValue> Values { get; private init; } = [];

    /// <summary>Whether the statement returned more than <see cref="Values"/> holds.</summary>
    public bool IsCapped { get; private init; }

    /// <summary>How many documents a write changed, or null.</summary>
    public int? AffectedCount { get; private init; }

    /// <summary>Why the statement failed, in words, or null.</summary>
    public string? Error { get; private init; }

    /// <summary>Where the error sits in the script the statement came from, or null.</summary>
    public SqlErrorLocation? ErrorLocation { get; private init; }

    public bool IsError => Kind == StatementResultKind.Error;

    /// <summary>The command in upper case, such as <c>SELECT</c> or <c>SELECT INTO</c>.</summary>
    public string CommandText => Statement.Command switch
    {
        SqlCommand.Unknown => "Unknown",
        SqlCommand.Select when Kind == StatementResultKind.Affected => "SELECT INTO",
        var command => command.ToString().ToUpperInvariant(),
    };

    /// <summary>
    /// The result in a few words, such as "12 documents", "First 1,000 documents", "1 value",
    /// "3 documents affected" or "Failed".
    /// </summary>
    public string Summary => Kind switch
    {
        StatementResultKind.Documents when IsCapped => Caption!,
        StatementResultKind.Documents => Count(Values.Count, "document", "No documents"),
        StatementResultKind.Scalar => Count(Values.Count, "value", "No values"),
        StatementResultKind.Affected => AffectedText!,
        _ => "Failed",
    };

    /// <summary>What a screen reader calls the row, such as "2, SELECT, 12 documents" or "3, INSERT, Failed".</summary>
    public string AccessibleName => $"{Number}, {CommandText}, {Summary}";

    /// <summary>The caption of capped documents, "First 1,000 documents", or null.</summary>
    public string? Caption => IsCapped ? $"First {Format(Values.Count)} documents" : null;

    /// <summary>The affected count in words, such as "1 document affected", or null.</summary>
    public string? AffectedText => AffectedCount is { } count ? $"{Count(count, "document", "No documents")} affected" : null;

    /// <summary>Documents or scalar values. Any value that is not a document makes them scalar.</summary>
    public static StatementResult FromValues(int number, SqlStatement statement, IReadOnlyList<BsonValue> values, bool isCapped)
    {
        ArgumentNullException.ThrowIfNull(values);

        var kind = values.All(value => value.IsDocument) ? StatementResultKind.Documents : StatementResultKind.Scalar;
        return new StatementResult(number, statement, kind) { Values = values, IsCapped = isCapped };
    }

    public static StatementResult FromAffected(int number, SqlStatement statement, int count) =>
        new(number, statement, StatementResultKind.Affected) { AffectedCount = count };

    /// <summary>
    /// A failure: the message names the statement, then the reason when there is one, then the
    /// error's message. The location comes from <see cref="SqlErrorLocation.From"/>.
    /// </summary>
    /// <param name="number">The statement's number in its run, from 1.</param>
    /// <param name="statement">The statement that failed.</param>
    /// <param name="error">What it threw.</param>
    /// <param name="reason">What the failure means in the Studio, as a sentence without its full stop, or null.</param>
    public static StatementResult FromError(int number, SqlStatement statement, Exception error, string? reason = null)
    {
        ArgumentNullException.ThrowIfNull(error);

        return new StatementResult(number, statement, StatementResultKind.Error)
        {
            Error = reason is null ? $"Statement {number} failed. {error.Message}" : $"Statement {number} failed. {reason}. {error.Message}",
            ErrorLocation = SqlErrorLocation.From(statement, error),
        };
    }

    private static string Count(int count, string noun, string none) => count switch
    {
        0 => none,
        1 => $"1 {noun}",
        _ => $"{Format(count)} {noun}s",
    };

    private static string Format(int count) => count.ToString("N0", CultureInfo.InvariantCulture);
}
