using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PlainBytes.LiteDB.Studio.Features.CollectionBrowser;

/// <summary>
/// The JSON editor dialog for one document. Save reads the text with
/// <see cref="DocumentJson.TryParse"/> and hands the document to the owner's save function. The
/// dialog stays open with the reason in <see cref="Error"/> when the text is not one document or
/// the save fails, and closes when it succeeds or on Cancel.
/// </summary>
public sealed partial class JsonEditorViewModel : ObservableObject
{
    private readonly Func<BsonDocument, Task<string?>> _save;

    /// <param name="title">The dialog title, such as "Insert document into people".</param>
    /// <param name="actionText">The save button, starting with a verb, such as "Insert document".</param>
    /// <param name="text">The JSON to start from.</param>
    /// <param name="save">
    /// Writes the document, on the UI thread. Returns null when it is written, or why it was refused
    /// in words. An exception it throws shows as the reason too.
    /// </param>
    /// <param name="hint">A line over the editor, or null.</param>
    public JsonEditorViewModel(string title, string actionText, string text, Func<BsonDocument, Task<string?>> save, string? hint = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(title);
        ArgumentException.ThrowIfNullOrEmpty(actionText);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(save);

        Title = title;
        ActionText = actionText;
        Text = text;
        Hint = hint;
        _save = save;
    }

    public string Title { get; }

    public string ActionText { get; }

    public string? Hint { get; }

    public bool HasHint => Hint is not null;

    /// <summary>The JSON as typed.</summary>
    [ObservableProperty]
    public partial string? Text { get; set; }

    /// <summary>Why the last save was refused, in words, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>True while the save runs; the dialog stays open until it ends.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(CancelCommand))]
    public partial bool IsBusy { get; private set; }

    /// <summary>Whether the document was saved.</summary>
    public bool IsSaved { get; private set; }

    /// <summary>Asks the dialog to close, after a save or on Cancel.</summary>
    public event EventHandler? CloseRequested;

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task SaveAsync()
    {
        if (!DocumentJson.TryParse(Text, out var document, out var error))
        {
            Error = error;
            return;
        }

        IsBusy = true;
        try
        {
            error = await _save(document);
        }
        catch (Exception ex)
        {
            error = $"The document could not be saved. {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }

        Error = error;
        if (error is null)
        {
            IsSaved = true;
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Cancel() => CloseRequested?.Invoke(this, EventArgs.Empty);

    private bool IsIdle() => !IsBusy;
}
