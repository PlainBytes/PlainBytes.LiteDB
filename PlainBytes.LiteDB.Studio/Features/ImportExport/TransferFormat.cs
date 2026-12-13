namespace PlainBytes.LiteDB.Studio.Features.ImportExport;

/// <summary>
/// The file formats the Studio imports and exports, each through the engine's <c>$file</c>
/// collection. The engine's <c>$file_json</c> and <c>$file_csv</c> are not registered as SQL names:
/// <c>$file</c> picks one by its <c>format</c> option.
/// </summary>
public enum TransferFormat
{
    /// <summary>A JSON array of documents. Keeps every BSON type.</summary>
    Json,

    /// <summary>
    /// Comma-separated values with a header row. Flat values only, and
    /// every value reads back as a string; see <see cref="TransferSql"/> for the engine's limits.
    /// </summary>
    Csv,
}

/// <summary>The engine names and file extensions of the <see cref="TransferFormat"/>s.</summary>
public static class TransferFormats
{
    /// <summary>The value of the <c>format</c> option of the engine's <c>$file</c> collection.</summary>
    public static string EngineName(this TransferFormat format) => format switch
    {
        TransferFormat.Json => "json",
        TransferFormat.Csv => "csv",
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
    };

    /// <summary>The usual file extension, with its dot.</summary>
    public static string Extension(this TransferFormat format) => format switch
    {
        TransferFormat.Json => ".json",
        TransferFormat.Csv => ".csv",
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
    };
}
