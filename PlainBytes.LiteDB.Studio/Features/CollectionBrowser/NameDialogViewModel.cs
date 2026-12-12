using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PlainBytes.LiteDB.Studio.Features.CollectionBrowser;

/// <summary>
/// The dialog that asks for a collection name, to create or rename a collection. Save checks the
/// name against the engine's rules with <see cref="Check"/>, then hands it to the owner's save
/// function. The dialog stays open with the reason in <see cref="Error"/> when the name is refused
/// or the save fails, and closes when it succeeds or on Cancel.
/// </summary>
public sealed partial class NameDialogViewModel : ObservableObject
{
    /// <summary>The message for a blank name.</summary>
    public const string EmptyMessage = "Type a name for the collection.";

    /// <summary>The message for a name that starts with something other than a letter or _.</summary>
    public const string FirstCharMessage = "A collection name starts with a letter or _. Names that start with $ are kept for system collections.";

    /// <summary>The message for a name with a character the engine refuses.</summary>
    public const string CharsMessage = "A collection name holds only letters, digits, _ and $, with no spaces.";

    private readonly Func<string, Task<string?>> _save;

    /// <param name="title">The dialog title, such as "Rename collection people".</param>
    /// <param name="actionText">The save button, starting with a verb, such as "Rename collection".</param>
    /// <param name="name">The name to start from.</param>
    /// <param name="save">
    /// Writes the change, on the UI thread, with a name that passed <see cref="Check"/>. Returns null
    /// when it is written, or why it was refused in words. An exception it throws shows as the reason too.
    /// </param>
    public NameDialogViewModel(string title, string actionText, string name, Func<string, Task<string?>> save)
    {
        ArgumentException.ThrowIfNullOrEmpty(title);
        ArgumentException.ThrowIfNullOrEmpty(actionText);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(save);

        Title = title;
        ActionText = actionText;
        Name = name;
        _save = save;
    }

    public string Title { get; }

    public string ActionText { get; }

    /// <summary>The name as typed.</summary>
    [ObservableProperty]
    public partial string? Name { get; set; }

    /// <summary>Why the last save was refused, in words, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>True while the save runs; the dialog stays open until it ends.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(CancelCommand))]
    public partial bool IsBusy { get; private set; }

    /// <summary>Whether the change was saved.</summary>
    public bool IsSaved { get; private set; }

    /// <summary>Asks the dialog to close, after a save or on Cancel.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>
    /// Why the engine would refuse the collection name, in words, or null when it follows the rules:
    /// a letter or _ first, then letters, digits, _ and $. Whether it fits the file's header is left
    /// to the engine.
    /// </summary>
    public static string? Check(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return EmptyMessage;
        }

        if (!char.IsLetter(name[0]) && name[0] != '_')
        {
            return name[0] is '$' || char.IsLetterOrDigit(name[0]) ? FirstCharMessage : CharsMessage;
        }

        return name.All(c => char.IsLetterOrDigit(c) || c is '_' or '$') ? null : CharsMessage;
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task SaveAsync()
    {
        // Spaces around the name are refused, not trimmed, so the name saved is the name typed.
        var name = Name;
        if (Check(name) is { } refusal)
        {
            Error = refusal;
            return;
        }

        string? error;
        IsBusy = true;
        try
        {
            error = await _save(name!);
        }
        catch (Exception ex)
        {
            error = $"The collection could not be saved. {ex.Message}";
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
