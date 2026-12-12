using System.Globalization;

namespace PlainBytes.LiteDB.Studio.Controls.DocumentResults;

/// <summary>What a cell holds, which decides how it is drawn.</summary>
public enum DocumentCellKind
{
    /// <summary>The document has no such key. Drawn empty.</summary>
    Missing,

    /// <summary>A BSON null. Drawn as <c>null</c>, muted.</summary>
    Null,
    Text,
    Boolean,

    /// <summary>A number, drawn in mono type.</summary>
    Number,

    /// <summary>An ObjectId or a Guid, drawn in mono type.</summary>
    Id,
    Date,
    Binary,

    /// <summary>A nested document or an array, as compact JSON.</summary>
    Nested,

    /// <summary>The BSON MinValue, drawn as muted words.</summary>
    MinValue,

    /// <summary>The BSON MaxValue, drawn as muted words.</summary>
    MaxValue,
}

/// <summary>One formatted cell of the results grid.</summary>
/// <param name="Text">The text to show, on one line.</param>
/// <param name="Kind">What the cell holds.</param>
public sealed record DocumentCell(string Text, DocumentCellKind Kind)
{
    /// <summary>The longest text a cell shows before it is cut with an ellipsis.</summary>
    public const int MaxLength = 500;

    private const int BinaryPreviewBytes = 8;

    /// <summary>The cell of a key the document doesn't have.</summary>
    public static DocumentCell Missing { get; } = new(string.Empty, DocumentCellKind.Missing);

    /// <summary>The cell of a BSON null.</summary>
    public static DocumentCell Null { get; } = new("null", DocumentCellKind.Null);

    /// <summary>The cell of the BSON MinValue.</summary>
    public static DocumentCell MinValue { get; } = new("min value", DocumentCellKind.MinValue);

    /// <summary>The cell of the BSON MaxValue.</summary>
    public static DocumentCell MaxValue { get; } = new("max value", DocumentCellKind.MaxValue);

    /// <summary>Whether the cell is drawn in mono type: numbers, ObjectIds, Guids and dates.</summary>
    public bool IsMono => Kind is DocumentCellKind.Number or DocumentCellKind.Id or DocumentCellKind.Date;

    /// <summary>Whether the cell is drawn muted: null, MinValue and MaxValue.</summary>
    public bool IsMuted => Kind is DocumentCellKind.Null or DocumentCellKind.MinValue or DocumentCellKind.MaxValue;

    /// <summary>Formats a value for a cell. A null reference is a missing key, unlike a BSON null.</summary>
    public static DocumentCell From(BsonValue? value)
    {
        if (value is null)
        {
            return Missing;
        }

        return value.Type switch
        {
            BsonType.Null => Null,
            BsonType.MinValue => MinValue,
            BsonType.MaxValue => MaxValue,
            BsonType.String => new(Shorten(OneLine(value.AsString)), DocumentCellKind.Text),
            BsonType.Boolean => new(value.AsBoolean ? "true" : "false", DocumentCellKind.Boolean),
            BsonType.Int32 => new(value.AsInt32.ToString(CultureInfo.InvariantCulture), DocumentCellKind.Number),
            BsonType.Int64 => new(value.AsInt64.ToString(CultureInfo.InvariantCulture), DocumentCellKind.Number),
            BsonType.Double => new(value.AsDouble.ToString("R", CultureInfo.InvariantCulture), DocumentCellKind.Number),
            BsonType.Decimal => new(value.AsDecimal.ToString(CultureInfo.InvariantCulture), DocumentCellKind.Number),
            BsonType.ObjectId => new(value.AsObjectId.ToString(), DocumentCellKind.Id),
            BsonType.Guid => new(value.AsGuid.ToString("D"), DocumentCellKind.Id),
            BsonType.DateTime => new(FormatDate(value.AsDateTime), DocumentCellKind.Date),
            BsonType.Binary => new(FormatBinary(value.AsBinary), DocumentCellKind.Binary),
            BsonType.Document or BsonType.Array => new(Shorten(JsonSerializer.Serialize(value)), DocumentCellKind.Nested),
            _ => new(JsonSerializer.Serialize(value), DocumentCellKind.Text),
        };
    }

    /// <summary>ISO 8601 in UTC, to the millisecond, such as <c>2026-12-12T09:30:00.000Z</c>.</summary>
    private static string FormatDate(DateTime date)
    {
        if (date.Kind == DateTimeKind.Local)
        {
            date = date.ToUniversalTime();
        }

        var text = date.ToString("yyyy-MM-dd'T'HH:mm:ss.fff", CultureInfo.InvariantCulture);
        return date.Kind == DateTimeKind.Utc ? text + "Z" : text;
    }

    /// <summary>The size and the first bytes in hex, such as <c>16 bytes: 0a1b2c3d4e5f6071…</c>.</summary>
    private static string FormatBinary(byte[] bytes)
    {
        var size = bytes.Length == 1 ? "1 byte" : $"{bytes.Length.ToString(CultureInfo.InvariantCulture)} bytes";
        if (bytes.Length == 0)
        {
            return size;
        }

        var hex = Convert.ToHexStringLower(bytes, 0, Math.Min(bytes.Length, BinaryPreviewBytes));
        return bytes.Length > BinaryPreviewBytes ? $"{size}: {hex}…" : $"{size}: {hex}";
    }

    private static string OneLine(string text) =>
        text.Contains('\n') || text.Contains('\r') ? text.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ') : text;

    private static string Shorten(string text) => text.Length > MaxLength ? string.Concat(text.AsSpan(0, MaxLength), "…") : text;
}
