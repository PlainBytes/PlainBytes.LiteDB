using System.Text;

namespace PlainBytes.LiteDB.Studio.Features.ImportExport;

/// <summary>How a file is read or written: its format, text encoding and format settings.</summary>
public sealed record TransferOptions
{
    /// <summary>The encoding used when none is chosen.</summary>
    public const string DefaultEncoding = "utf-8";

    /// <summary>The CSV delimiter used when none is chosen.</summary>
    public const char DefaultDelimiter = ',';

    public TransferOptions(TransferFormat format)
    {
        if (!Enum.IsDefined(format))
        {
            throw new ArgumentOutOfRangeException(nameof(format), format, null);
        }

        Format = format;
    }

    /// <summary>
    /// The names of the encodings the engine can read and write: the ones built into .NET, which
    /// <see cref="System.Text.Encoding.GetEncoding(string)"/> knows without an extra provider.
    /// </summary>
    public static IReadOnlyList<string> Encodings { get; } =
        [.. System.Text.Encoding.GetEncodings().Select(info => info.Name).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];

    public TransferFormat Format { get; }

    /// <summary>The text encoding by name, one of <see cref="Encodings"/>.</summary>
    public string Encoding
    {
        get;
        init
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            try
            {
                _ = System.Text.Encoding.GetEncoding(value);
            }
            catch (ArgumentException ex)
            {
                throw new ArgumentException($"The encoding '{value}' is not built into .NET.", nameof(value), ex);
            }

            field = value;
        }
    } = DefaultEncoding;

    /// <summary>For CSV, the character between values. Not a quote or a line break.</summary>
    public char Delimiter
    {
        get;
        init
        {
            if (value is '"' or '\r' or '\n' or '\0')
            {
                throw new ArgumentException("A CSV delimiter can't be a quote or a line break.", nameof(value));
            }

            field = value;
        }
    } = DefaultDelimiter;

    /// <summary>
    /// For a CSV export, whether the first line names the fields. On by default; an import reads
    /// the first line as the field names, so a file without one imports its first row as names,
    /// unless the import names the fields with <see cref="Fields"/>.
    /// </summary>
    public bool Header { get; init; } = true;

    /// <summary>
    /// For a CSV import, the field names of a file whose first line is not a header, in column
    /// order, such as one exported without <see cref="Header"/>; the first line is then read as
    /// data, and columns past the last name are dropped. Null reads the names from the first line.
    /// Names compare ignoring case, as document fields do, so each must differ from the others.
    /// </summary>
    public IReadOnlyList<string>? Fields
    {
        get;
        init
        {
            if (value is not null && (value.Count == 0 || value.Any(string.IsNullOrWhiteSpace)))
            {
                throw new ArgumentException("Name every field, or read the names from the first line.", nameof(value));
            }

            if (value?.GroupBy(name => name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(names => names.Count() > 1) is { } twice)
            {
                throw new ArgumentException($"The field name {twice.Key} is there more than once. Give each column its own name.", nameof(value));
            }

            field = value;
        }
    }

    /// <summary>For a JSON export, whether to indent the documents.</summary>
    public bool Pretty { get; init; }

    /// <summary>The <see cref="Encoding"/> as a .NET encoding, the one the engine uses.</summary>
    public Encoding TextEncoding => System.Text.Encoding.GetEncoding(Encoding);
}
