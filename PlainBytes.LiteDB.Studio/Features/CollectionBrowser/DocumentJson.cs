using System.Diagnostics.CodeAnalysis;

namespace PlainBytes.LiteDB.Studio.Features.CollectionBrowser;

/// <summary>
/// Documents as the JSON the editor shows: <see cref="Format"/> writes one indented, and
/// <see cref="TryParse"/> reads back exactly one, refusing anything else with a message.
/// </summary>
public static class DocumentJson
{
    public const string EmptyMessage = "Enter a document as JSON, such as { \"name\": \"Ada\" }.";
    public const string ScalarMessage = "This is a single value, not a document. Put it in a document, such as { \"value\": 1 }.";
    public const string ArrayMessage = "This is an array, not a document. Enter one document at a time.";
    public const string TrailingMessage = "There is more text after the document. Enter one document at a time.";
    public const string InvalidPrefix = "This is not valid JSON. ";

    /// <summary>The document as indented JSON, in the extended JSON that <see cref="TryParse"/> reads back.</summary>
    public static string Format(BsonDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        return JsonSerializer.Serialize(document, indent: true);
    }

    /// <summary>
    /// Reads exactly one document. Empty text, a scalar, an array, text after the document and
    /// JSON that doesn't parse are each refused with their own <paramref name="error"/>.
    /// </summary>
    public static bool TryParse(string? text, [NotNullWhen(true)] out BsonDocument? document, [NotNullWhen(false)] out string? error)
    {
        document = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            error = EmptyMessage;
            return false;
        }

        BsonValue value;
        long position;
        try
        {
            using var source = new StringReader(text);
            var reader = new JsonReader(source);
            value = reader.Deserialize();
            position = reader.Position;
        }
        catch (Exception ex) when (ex is LiteException or FormatException or OverflowException or InvalidCastException)
        {
            error = InvalidPrefix + ex.Message;
            return false;
        }

        // The reader has read one character past the value: everything from there on must be blank.
        var next = (int)Math.Min(Math.Max(position - 1, 0), text.Length);
        if (!string.IsNullOrWhiteSpace(text[next..]))
        {
            error = TrailingMessage;
            return false;
        }

        if (value.IsArray)
        {
            error = ArrayMessage;
            return false;
        }

        if (!value.IsDocument)
        {
            error = ScalarMessage;
            return false;
        }

        document = value.AsDocument;
        error = null;
        return true;
    }
}
