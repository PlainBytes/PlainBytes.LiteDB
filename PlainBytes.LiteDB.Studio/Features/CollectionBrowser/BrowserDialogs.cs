using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace PlainBytes.LiteDB.Studio.Features.CollectionBrowser;

/// <summary>A question to confirm, such as before a delete.</summary>
/// <param name="Title">The dialog title.</param>
/// <param name="Message">The question, in words.</param>
/// <param name="ActionText">The confirm button, starting with a verb, such as "Delete documents".</param>
public sealed record ConfirmRequest(string Title, string Message, string ActionText);

/// <summary>The dialogs the collection browser and the collection commands show. Tests replace them with a fake.</summary>
public interface IBrowserDialogs
{
    /// <summary>Shows the JSON editor and completes when it closes; <see cref="JsonEditorViewModel.IsSaved"/> tells whether it saved.</summary>
    Task EditJsonAsync(JsonEditorViewModel editor);

    /// <summary>Asks the question and returns whether the user confirmed it.</summary>
    Task<bool> ConfirmAsync(ConfirmRequest request);

    /// <summary>Shows the name dialog and completes when it closes; <see cref="NameDialogViewModel.IsSaved"/> tells whether it saved.</summary>
    Task EditNameAsync(NameDialogViewModel dialog);

    /// <summary>Shows the create index dialog and completes when it closes; <see cref="CreateIndexViewModel.IsSaved"/> tells whether it saved.</summary>
    Task CreateIndexAsync(CreateIndexViewModel dialog);
}

/// <summary>Shows the dialogs as windows over the main window.</summary>
public sealed class WindowBrowserDialogs : IBrowserDialogs
{
    public static WindowBrowserDialogs Instance { get; } = new();

    public Task EditJsonAsync(JsonEditorViewModel editor)
    {
        ArgumentNullException.ThrowIfNull(editor);

        return ShowAsync(new JsonEditorDialog { DataContext = editor });
    }

    public async Task<bool> ConfirmAsync(ConfirmRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var dialog = new ConfirmDialog { DataContext = request };
        await ShowAsync(dialog);
        return dialog.Confirmed;
    }

    public Task EditNameAsync(NameDialogViewModel dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        return ShowAsync(new NameDialog { DataContext = dialog });
    }

    public Task CreateIndexAsync(CreateIndexViewModel dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        return ShowAsync(new CreateIndexDialog { DataContext = dialog });
    }

    private static async Task ShowAsync(Window dialog)
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } owner })
        {
            await dialog.ShowDialog(owner);
            return;
        }

        var closed = new TaskCompletionSource();
        dialog.Closed += (_, _) => closed.TrySetResult();
        dialog.Show();
        await closed.Task;
    }
}
