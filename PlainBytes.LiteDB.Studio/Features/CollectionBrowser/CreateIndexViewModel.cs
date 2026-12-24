using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.CollectionBrowser;

/// <summary>
/// The dialog that creates an index: a name, an expression and a unique flag. Save checks the name
/// against the engine's rules with <see cref="CheckName"/> and parses the expression, then hands
/// them to the owner's save function. The dialog stays open with the reason in <see cref="Error"/>
/// when either is refused or the save fails, and closes when it succeeds or on Cancel.
/// </summary>
public sealed partial class CreateIndexViewModel : ObservableObject
{
    /// <summary>The longest index name the engine takes.</summary>
    public const int MaxNameLength = 32;

    /// <summary>The message for a blank name.</summary>
    public const string EmptyNameMessage = "Type a name for the index.";

    /// <summary>The message for a name longer than <see cref="MaxNameLength"/>.</summary>
    public const string LongNameMessage = "An index name is at most 32 characters.";

    /// <summary>The message for a name that starts with something other than a letter or _.</summary>
    public const string FirstCharMessage = "An index name starts with a letter or _. Names can't start with $.";

    /// <summary>The message for a name with a character the engine refuses.</summary>
    public const string CharsMessage = "An index name holds only letters, digits, _ and $, with no spaces.";

    /// <summary>The message for a blank expression.</summary>
    public const string EmptyExpressionMessage = "Type an expression to index, such as $.name.";

    private readonly Func<string, BsonExpression, bool, Task<string?>> _save;

    /// <param name="collection">The collection the index is for; the title names it.</param>
    /// <param name="save">
    /// Creates the index, on the UI thread, with a name that passed <see cref="CheckName"/>, the
    /// parsed expression and the unique flag. Returns null when it is created, or why it was refused
    /// in words. An exception it throws shows as the reason too.
    /// </param>
    public CreateIndexViewModel(string collection, Func<string, BsonExpression, bool, Task<string?>> save)
    {
        ArgumentException.ThrowIfNullOrEmpty(collection);
        ArgumentNullException.ThrowIfNull(save);

        Title = $"Create index on {collection}";
        _save = save;
    }

    public string Title { get; }

    public string ActionText => "Create index";

    /// <summary>The index name as typed.</summary>
    [ObservableProperty]
    public partial string? Name { get; set; }

    /// <summary>The expression to index as typed, such as <c>$.name</c>.</summary>
    [ObservableProperty]
    public partial string? Expression { get; set; }

    /// <summary>Whether the index refuses two documents with the same value.</summary>
    [ObservableProperty]
    public partial bool IsUnique { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Error), nameof(NameError), nameof(ExpressionError), nameof(GeneralError))]
    private partial FormError? Problem { get; set; }

    /// <summary>Why the last save was refused, in words, or null.</summary>
    public string? Error => Problem?.Message;

    public string? NameError => Problem.At(nameof(Name));

    public string? ExpressionError => Problem.At(nameof(Expression));

    /// <summary>The error when it is about the whole form, or null.</summary>
    public string? GeneralError => Problem.At(null);

    /// <summary>True while the save runs; the dialog stays open until it ends.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(CancelCommand))]
    public partial bool IsBusy { get; private set; }

    /// <summary>Whether the index was created.</summary>
    public bool IsSaved { get; private set; }

    /// <summary>Asks the dialog to close, after a save or on Cancel.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>
    /// Why the engine would refuse the index name, in words, or null when it follows the rules: at
    /// most 32 characters, a letter or _ first, then letters, digits, _ and $.
    /// </summary>
    public static string? CheckName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return EmptyNameMessage;
        }

        if (name.Length > MaxNameLength)
        {
            return LongNameMessage;
        }

        if (!char.IsLetter(name[0]) && name[0] != '_')
        {
            return name[0] is '$' || char.IsDigit(name[0]) ? FirstCharMessage : CharsMessage;
        }

        return name.All(c => char.IsLetterOrDigit(c) || c is '_' or '$') ? null : CharsMessage;
    }

    /// <summary>The message for an expression that doesn't parse, with the parser's reason.</summary>
    public static string InvalidExpressionMessage(string reason) => $"The expression is not valid. {reason}";

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task SaveAsync()
    {
        var name = Name;
        if (CheckName(name) is { } refusal)
        {
            Problem = new FormError(refusal, nameof(Name));
            return;
        }

        if (string.IsNullOrWhiteSpace(Expression))
        {
            Problem = new FormError(EmptyExpressionMessage, nameof(Expression));
            return;
        }

        BsonExpression expression;
        try
        {
            expression = BsonExpression.Create(Expression);
        }
        catch (Exception ex)
        {
            Problem = new FormError(InvalidExpressionMessage(ex.Message), nameof(Expression));
            return;
        }

        string? error;
        IsBusy = true;
        try
        {
            error = await _save(name!, expression, IsUnique);
        }
        catch (Exception ex)
        {
            error = $"The index {name} could not be created. {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }

        Problem = error is null ? null : new FormError(error);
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
