using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;

namespace PlainBytes.LiteDB.Studio.Features.ImportExport;

/// <summary>The dialogs the import and export feature shows. Headless tests answer them with a fake.</summary>
public interface IImportExportDialogs
{
    /// <summary>Shows the export dialog and completes when it closes. The dialog runs the export itself.</summary>
    Task ExportAsync(ExportViewModel dialog);

    /// <summary>Asks a yes-or-no question. Returns true if the user chose <see cref="ConfirmRequest.Confirm"/>.</summary>
    Task<bool> ConfirmAsync(ConfirmRequest request);
}

/// <summary>A yes-or-no question, with the words of its two buttons.</summary>
/// <param name="Title">The window title, such as "Replace file".</param>
/// <param name="Message">The question, in a sentence or two.</param>
/// <param name="Confirm">The button that agrees, verb first, such as "Replace".</param>
/// <param name="Cancel">The button that declines, such as "Keep the file".</param>
public sealed record ConfirmRequest(string Title, string Message, string Confirm, string Cancel);

/// <summary>Shows the dialogs as modal windows over the active window, such as the export dialog, or else the main window.</summary>
public sealed class WindowImportExportDialogs : IImportExportDialogs
{
    public static WindowImportExportDialogs Instance { get; } = new();

    public Task ExportAsync(ExportViewModel dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        return ShowAsync(new ExportDialog { DataContext = dialog });
    }

    public async Task<bool> ConfirmAsync(ConfirmRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var dialog = new ConfirmReplaceDialog { DataContext = request };
        await ShowAsync(dialog);
        return dialog.Confirmed;
    }

    private static async Task ShowAsync(Window dialog)
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime
            && (lifetime.Windows.LastOrDefault(window => window.IsActive && window != dialog) ?? lifetime.MainWindow) is { } owner)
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

/// <summary>
/// Import and export through JSON and CSV files. "Export collection…" on a collection or system
/// collection node exports it through the export dialog. The system collections that read nothing
/// without a parameter, such as <c>$file</c> and <c>$query</c>, don't get it.
/// </summary>
public sealed class ImportExportFeature : IStudioFeature
{
    public const string ExportCollectionHeader = "Export collection…";

    private readonly IImportExportDialogs _dialogs;
    private readonly ITransferFilePicker _picker;

    /// <summary>Shows the dialogs over the main window and picks files with the platform's dialogs.</summary>
    public ImportExportFeature()
        : this(WindowImportExportDialogs.Instance, new StorageTransferFilePicker())
    {
    }

    /// <param name="dialogs">The dialogs it shows. Tests pass a fake.</param>
    /// <param name="picker">Picks the files. Tests pass a fake.</param>
    public ImportExportFeature(IImportExportDialogs dialogs, ITransferFilePicker picker)
    {
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(picker);

        _dialogs = dialogs;
        _picker = picker;
    }

    public void Register(IStudioRegistrar registrar)
    {
        ArgumentNullException.ThrowIfNull(registrar);

        registrar.AddSidebarContext(IsExportable, ExportCollectionHeader, ExportCollectionAsync, CanExport);
    }

    /// <summary>Whether the node is a collection, or a system collection that reads without a parameter.</summary>
    public static bool IsExportable(SidebarNode node) =>
        node is { Kind: SidebarNodeKind.Collection or SidebarNodeKind.SystemCollection, Collection: { } name }
        && !SqlLanguage.ParameterCollections.Contains(name, StringComparer.OrdinalIgnoreCase);

    private static bool CanExport(StudioContext context) => context?.Node is { Database.IsOpen: true } node && IsExportable(node);

    private Task ExportCollectionAsync(StudioContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CanExport(context))
        {
            return Task.CompletedTask;
        }

        var node = context.Node!;
        var name = node.Collection!;
        return _dialogs.ExportAsync(new ExportViewModel(node.Database, ExportSource.FromCollection(name), name, _picker, _dialogs.ConfirmAsync));
    }
}
