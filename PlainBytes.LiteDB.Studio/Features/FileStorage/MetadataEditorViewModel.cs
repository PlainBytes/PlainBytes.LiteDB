using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PlainBytes.LiteDB.Studio.Features.FileStorage;

/// <summary>
/// The edit metadata dialog: a file's metadata as JSON text. Save refuses text that isn't JSON or
/// isn't a document, in words, and keeps the dialog open; otherwise it saves through the store and
/// closes, with <see cref="Saved"/> holding the new metadata. A save the store refuses, such as
/// while the file is being uploaded, shows in words too and keeps the dialog open.
/// </summary>
public sealed partial class MetadataEditorViewModel : ObservableObject
{
    /// <summary>The window title and the button that opens it.</summary>
    public const string Title = "Edit metadata";

    private readonly Func<BsonDocument, Task<bool>> _save;

    /// <param name="fileName">The file's name, shown over the editor.</param>
    /// <param name="metadata">The metadata to start from.</param>
    /// <param name="save">Saves the metadata. Returns false if the file is no longer stored.</param>
    public MetadataEditorViewModel(string fileName, BsonDocument? metadata, Func<BsonDocument, Task<bool>> save)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(save);

        FileName = fileName;
        _save = save;
        Text = JsonSerializer.Serialize(metadata ?? new BsonDocument(), indent: true);
    }

    /// <summary>Asks the view to close. <see cref="Saved"/> says whether it saved.</summary>
    public event EventHandler? CloseRequested;

    public string FileName { get; }

    /// <summary>The words over the editor, such as "The metadata of report.pdf, as a JSON document."</summary>
    public string Heading => $"The metadata of {FileName}, as a JSON document.";

    /// <summary>The metadata as JSON, indented to start with.</summary>
    [ObservableProperty]
    public partial string Text { get; set; }

    /// <summary>Why the metadata was not saved, in words, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>The saved metadata, or null while it is not saved and when the dialog was cancelled.</summary>
    public BsonDocument? Saved { get; private set; }

    /// <summary>Why text that is not one document is refused.</summary>
    public const string NotDocumentMessage = "The metadata must be a JSON document in braces, such as { \"author\": \"Ann\" }.";

    /// <summary>Why text after the document is refused.</summary>
    public const string TrailingMessage = "There is more text after the metadata document. Remove it, or move it inside the braces.";

    /// <summary>
    /// Reads <paramref name="text"/> as exactly one metadata document, or says why it isn't one:
    /// empty text, JSON that doesn't parse, a value that isn't a document, and text after the
    /// document other than white space are each refused.
    /// </summary>
    public static (BsonDocument? Metadata, string? Error) Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (null, NotDocumentMessage);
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
            return (null, $"The metadata is not valid JSON. {ex.Message}");
        }

        // The reader has read one character past the value: everything from there on must be blank.
        var next = (int)Math.Min(Math.Max(position - 1, 0), text.Length);
        if (!string.IsNullOrWhiteSpace(text[next..]))
        {
            return (null, TrailingMessage);
        }

        return value.IsDocument ? (value.AsDocument, null) : (null, NotDocumentMessage);
    }

    /// <summary>Checks the text and saves it. Runs one save at a time.</summary>
    [RelayCommand]
    private async Task SaveAsync()
    {
        var (metadata, error) = Parse(Text);
        if (metadata is null)
        {
            Error = error;
            return;
        }

        Error = null;
        try
        {
            if (!await _save(metadata))
            {
                Error = $"{FileName} is no longer stored, so its metadata was not saved.";
                return;
            }
        }
        catch (Exception ex)
        {
            Error = $"The metadata of {FileName} could not be saved. {ex.Message}";
            return;
        }

        Saved = metadata;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel()
    {
        Saved = null;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }
}
