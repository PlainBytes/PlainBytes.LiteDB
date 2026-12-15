using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.ImportExport;

/// <summary>The dialogs the import and export feature shows. Headless tests answer them with a fake.</summary>
public interface IImportExportDialogs
{
    /// <summary>Shows the export dialog and completes when it closes. The dialog runs the export itself.</summary>
    Task ExportAsync(ExportViewModel dialog);

    /// <summary>
    /// Shows the import dialog, reads its collections with <see cref="ImportViewModel.LoadAsync"/>,
    /// and completes when it closes. The dialog runs the preview and the import itself.
    /// </summary>
    Task ImportAsync(ImportViewModel dialog);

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

    public async Task ImportAsync(ImportViewModel dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        var shown = ShowAsync(new ImportDialog { DataContext = dialog });
        await dialog.LoadAsync();
        await shown;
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
/// without a parameter, such as <c>$file</c> and <c>$query</c>, don't get it. Tools > "Export
/// query…" exports the result of a SELECT typed in the dialog, on the database of the selected
/// node, and <see cref="ExportQueryAsync"/> opens the same dialog from other features. "Import
/// file…" on a database or collection node, and in Tools, imports a JSON or CSV file into a new
/// collection, or into the collection it was opened on, and refreshes the sidebar after. It is
/// disabled on a read-only database, preview included.
/// </summary>
public sealed class ImportExportFeature : IStudioFeature
{
    public const string ExportCollectionHeader = "Export collection…";
    public const string ToolsMenu = "Tools";
    public const string ExportQueryHeader = "Export query…";
    public const string TransferGroup = "transfer";
    public const string ImportHeader = "Import file…";

    /// <summary>Shown when the database is closed before the query export starts.</summary>
    public const string DatabaseClosedMessage = "The database is closed, so the query can't be exported.";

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
        registrar.AddSidebarContext(IsImportTarget, ImportHeader, ImportFileAsync, CanImport);
        registrar.AddMenu(ToolsMenu, ImportHeader, ImportFileAsync, group: TransferGroup, canExecute: CanImport);
        registrar.AddMenu(ToolsMenu, ExportQueryHeader, ExportQueryMenuAsync, group: TransferGroup, canExecute: static context => context.Node is { Database.IsOpen: true });
    }

    /// <summary>
    /// Shows the export dialog for a query on <paramref name="database"/>, starting with
    /// <paramref name="sql"/>, such as the SQL editor's statement. The query runs through the
    /// engine's <c>$query</c>, so the whole result is exported, with no row limit. A closed database
    /// shows why in the shell.
    /// </summary>
    /// <param name="dialogs">The dialogs to show, or null for windows over the active window.</param>
    /// <param name="picker">Picks the file, or null for the platform's dialogs.</param>
    public static Task ExportQueryAsync(
        StudioContext context,
        DatabaseService database,
        string? sql,
        IImportExportDialogs? dialogs = null,
        ITransferFilePicker? picker = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(database);

        if (!database.IsOpen)
        {
            context.Shell.ShowError(DatabaseClosedMessage);
            return Task.CompletedTask;
        }

        dialogs ??= WindowImportExportDialogs.Instance;
        return dialogs.ExportAsync(ExportViewModel.ForQuery(database, sql, picker ?? new StorageTransferFilePicker(), dialogs.ConfirmAsync));
    }

    /// <summary>Whether the node is a collection, or a system collection that reads without a parameter.</summary>
    public static bool IsExportable(SidebarNode node) =>
        node is { Kind: SidebarNodeKind.Collection or SidebarNodeKind.SystemCollection, Collection: { } name }
        && !SqlLanguage.ParameterCollections.Contains(name, StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether the node is a database or a user collection, which an import can write to.</summary>
    public static bool IsImportTarget(SidebarNode node) => node.Kind is SidebarNodeKind.Database or SidebarNodeKind.Collection;

    /// <summary>Whether the context's node belongs to an open database that can be written.</summary>
    public static bool CanImport(StudioContext context) =>
        context?.Node is { Database: { IsOpen: true, Options.ReadOnly: false } };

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

    /// <summary>On a collection node the import goes into that collection; otherwise into a new one.</summary>
    private Task ImportFileAsync(StudioContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CanImport(context))
        {
            return Task.CompletedTask;
        }

        var node = context.Node!;
        var database = node.Database;
        Func<Task>? refresh = context.Shell is IDatabaseWorkspace workspace ? () => workspace.RefreshDatabaseAsync(database) : null;
        var target = node.Kind == SidebarNodeKind.Collection ? node.Collection : null;
        return _dialogs.ImportAsync(new ImportViewModel(database, _picker, target, refresh));
    }

    /// <summary>The query starts empty, as a new query from the menu does.</summary>
    private Task ExportQueryMenuAsync(StudioContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context.Node is { } node ? ExportQueryAsync(context, node.Database, string.Empty, _dialogs, _picker) : Task.CompletedTask;
    }
}
