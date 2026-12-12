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

/// <summary>
/// Shows the dialogs as modal windows over the main window. A busy rebuild dialog refuses to
/// close, and an owner doesn't close while a window it owns refuses, so the main window, and with
/// it the app, can't quit part-way through a rebuild.
/// </summary>
public sealed class WindowDatabaseAdminDialogs : IDatabaseAdminDialogs
{
    /// <summary>Why a dialog did not show: there is no main window to show it over.</summary>
    public const string NoOwnerMessage = "The rebuild can't start because the main window is not open.";

    private readonly Func<Window?> _owner;

    /// <summary>Shows the dialogs over the application's main window.</summary>
    public WindowDatabaseAdminDialogs()
        : this(static () => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow)
    {
    }

    /// <param name="owner">Finds the window the dialogs are modal over, or null if there is none.</param>
    public WindowDatabaseAdminDialogs(Func<Window?> owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        _owner = owner;
    }

    public static WindowDatabaseAdminDialogs Instance { get; } = new();

    /// <exception cref="InvalidOperationException">There is no visible main window to be modal over. Nothing is shown.</exception>
    public async Task RebuildAsync(RebuildViewModel dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        // Never shown without an owner: a modeless dialog would leave the main window free to
        // open the file or quit while the rebuild has it closed.
        if (_owner() is not { IsVisible: true } owner)
        {
            throw new InvalidOperationException(NoOwnerMessage);
        }

        var shown = new RebuildDialog { DataContext = dialog }.ShowDialog(owner);
        await dialog.LoadAsync();
        await shown;
    }
}
