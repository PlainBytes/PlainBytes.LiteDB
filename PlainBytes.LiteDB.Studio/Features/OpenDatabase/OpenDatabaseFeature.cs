using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.OpenDatabase;

/// <summary>
/// File &gt; Open database… and File &gt; New database…: the dialog with every connection option
/// and the recent files. The items are enabled when there is an <see cref="IDatabaseOpener"/> to
/// open the chosen file with.
/// </summary>
public sealed class OpenDatabaseFeature : IStudioFeature
{
    public const string Menu = "File";
    public const string Group = "open";
    public const string OpenHeader = "Open database…";
    public const string NewHeader = "New database…";

    private readonly RecentFilesStore _recentFiles;
    private readonly Func<OpenDatabaseViewModel, Task> _showDialog;
    private readonly Func<StudioContext, IDatabaseOpener?> _openerFor;

    /// <summary>Shows the dialog over the main window, opens with the shell and keeps the recent files in the app data folder.</summary>
    public OpenDatabaseFeature()
        : this(new RecentFilesStore(), ShowDialogAsync, static context => context.Shell as IDatabaseOpener)
    {
    }

    /// <param name="recentFiles">Where the recent files are kept.</param>
    /// <param name="showDialog">Shows the dialog and completes when it closes.</param>
    /// <param name="openerFor">Finds what opens the chosen file, or null if nothing can.</param>
    public OpenDatabaseFeature(
        RecentFilesStore recentFiles,
        Func<OpenDatabaseViewModel, Task> showDialog,
        Func<StudioContext, IDatabaseOpener?> openerFor)
    {
        ArgumentNullException.ThrowIfNull(recentFiles);
        ArgumentNullException.ThrowIfNull(showDialog);
        ArgumentNullException.ThrowIfNull(openerFor);

        _recentFiles = recentFiles;
        _showDialog = showDialog;
        _openerFor = openerFor;
    }

    /// <summary>Command on macOS, Control elsewhere.</summary>
    public static KeyModifiers CommandModifier => OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;

    public void Register(IStudioRegistrar registrar)
    {
        ArgumentNullException.ThrowIfNull(registrar);

        registrar.AddMenu(
            Menu,
            OpenHeader,
            context => ShowAsync(context, OpenDatabaseMode.OpenExisting),
            new KeyGesture(Key.O, CommandModifier),
            Group,
            CanOpen);
        registrar.AddMenu(
            Menu,
            NewHeader,
            context => ShowAsync(context, OpenDatabaseMode.CreateNew),
            new KeyGesture(Key.N, CommandModifier),
            Group,
            CanOpen);
    }

    private bool CanOpen(StudioContext context) => _openerFor(context) is not null;

    private async Task ShowAsync(StudioContext context, OpenDatabaseMode mode)
    {
        if (_openerFor(context) is not { } opener)
        {
            return;
        }

        await _showDialog(new OpenDatabaseViewModel(opener, _recentFiles, mode));
    }

    private static async Task ShowDialogAsync(OpenDatabaseViewModel viewModel)
    {
        var dialog = new OpenDatabaseDialog { DataContext = viewModel };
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
