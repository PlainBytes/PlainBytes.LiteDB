using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;

/// <summary>The dialogs the database admin feature shows. Tests replace them with a fake.</summary>
public interface IDatabaseAdminDialogs
{
    /// <summary>
    /// Shows the rebuild dialog and completes when it closes. The dialog runs the rebuild itself,
    /// so it must be modal: while the database is closed for the rebuild, nothing else may open its file.
    /// </summary>
    Task RebuildAsync(RebuildViewModel dialog);
}

/// <summary>Shows the dialogs as modal windows over the main window.</summary>
public sealed class WindowDatabaseAdminDialogs : IDatabaseAdminDialogs
{
    public static WindowDatabaseAdminDialogs Instance { get; } = new();

    public async Task RebuildAsync(RebuildViewModel dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        var window = new RebuildDialog { DataContext = dialog };
        var shown = ShowAsync(window);
        await dialog.LoadAsync();
        await shown;
    }

    private static async Task ShowAsync(Window dialog)
    {
        // Modal over the main window, so its menus and dialogs can't open the file during the rebuild.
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
