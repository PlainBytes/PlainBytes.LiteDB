using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio.Features.FileStorage;

/// <summary>Shows the file storage dialogs. Headless tests answer them with a fake.</summary>
public interface IFileStorageDialogs
{
    /// <summary>
    /// Shows the open file storage dialog and completes when it closes.
    /// <see cref="OpenFileStorageViewModel.Result"/> then holds the storage to open, if any.
    /// </summary>
    Task ShowOpenAsync(OpenFileStorageViewModel viewModel);

    /// <summary>Asks a yes-or-no question. Returns true if the user chose <see cref="ConfirmRequest.Confirm"/>.</summary>
    Task<bool> ConfirmAsync(ConfirmRequest request);

    /// <summary>
    /// Shows the edit metadata dialog and completes when it closes.
    /// <see cref="MetadataEditorViewModel.Saved"/> then holds the saved metadata, if any.
    /// </summary>
    Task ShowMetadataEditorAsync(MetadataEditorViewModel viewModel);
}

/// <summary>A yes-or-no question, with the words of its two buttons.</summary>
/// <param name="Title">The window title, such as "Replace file".</param>
/// <param name="Message">The question, in a sentence or two.</param>
/// <param name="Confirm">The button that agrees, verb first, such as "Replace".</param>
/// <param name="Cancel">The button that declines, such as "Keep the original".</param>
public sealed record ConfirmRequest(string Title, string Message, string Confirm, string Cancel);

/// <summary>Shows the file storage dialogs as windows over the main window.</summary>
public sealed class WindowFileStorageDialogs : IFileStorageDialogs
{
    public async Task ShowOpenAsync(OpenFileStorageViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        await ShowAsync(new OpenFileStorageDialog { DataContext = viewModel });
    }

    public async Task<bool> ConfirmAsync(ConfirmRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var dialog = new ConfirmDialog { DataContext = request };
        await ShowAsync(dialog);
        return dialog.Confirmed;
    }

    public async Task ShowMetadataEditorAsync(MetadataEditorViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        await ShowAsync(new MetadataEditorDialog { DataContext = viewModel });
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

/// <summary>
/// Opens a file storage in a tab: from a <c>*_files</c> or <c>*_chunks</c> collection, which opens
/// that prefix's storage, or from a database, through a dialog that lists the storages found and
/// takes any prefix. Neither is a default action: double-clicking a collection stays with the
/// collection browser. A storage already open activates its tab.
/// </summary>
public sealed class FileStorageFeature : IStudioFeature
{
    public const string OpenHeader = "Open file storage";

    public const string OpenDialogHeader = "Open file storage…";

    /// <summary>Shown when the database closes while the dialog is open.</summary>
    public const string DatabaseClosedMessage = "The database was closed, so its file storage did not open.";

    private readonly IFileStorageDialogs _dialogs;
    private readonly ITransferPicker _picker;

    public FileStorageFeature()
        : this(new WindowFileStorageDialogs())
    {
    }

    public FileStorageFeature(IFileStorageDialogs dialogs)
        : this(dialogs, new StorageTransferPicker())
    {
    }

    public FileStorageFeature(IFileStorageDialogs dialogs, ITransferPicker picker)
    {
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(picker);

        _dialogs = dialogs;
        _picker = picker;
    }

    public void Register(IStudioRegistrar registrar)
    {
        ArgumentNullException.ThrowIfNull(registrar);

        registrar.AddSidebarContext(IsStorageCollection, OpenHeader, OpenCollectionAsync);
        registrar.AddSidebarContext(node => node.Kind == SidebarNodeKind.Database, OpenDialogHeader, OpenFromDialogAsync);
    }

    /// <summary>
    /// Activates the tab of this storage of the database if one is open; otherwise opens one and
    /// loads it. Prefixes compare ignoring case, as the engine compares collection names. A new
    /// tab picks its files with <paramref name="picker"/> and asks with <paramref name="dialogs"/>,
    /// or with the platform's dialogs when they are null.
    /// </summary>
    /// <returns>The tab, or null if the shell refused to open it.</returns>
    public static async Task<FileStorageViewModel?> OpenAsync(
        IStudioShell shell,
        DatabaseService database,
        FileStorageName name,
        ITransferPicker? picker = null,
        IFileStorageDialogs? dialogs = null)
    {
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(name);

        if (shell.Documents.OfType<FileStorageViewModel>().FirstOrDefault(document => IsSame(document, database, name)) is { } open)
        {
            shell.OpenDocument(open);
            return open;
        }

        var tab = new FileStorageViewModel(database, name, picker ?? new StorageTransferPicker(), dialogs ?? new WindowFileStorageDialogs(), shell);
        shell.OpenDocument(tab);
        if (!shell.Documents.Contains(tab))
        {
            // The shell refused, for example while the database closes, and has shown why.
            return null;
        }

        await tab.LoadAsync();
        return tab;
    }

    private static bool IsStorageCollection(SidebarNode node) =>
        node.Kind == SidebarNodeKind.Collection && node.Collection is { } name && FileStorageName.FromCollection(name) is not null;

    private static bool IsSame(FileStorageViewModel document, DatabaseService database, FileStorageName name) =>
        ReferenceEquals(document.Database, database)
        && string.Equals(document.Name.Prefix, name.Prefix, StringComparison.OrdinalIgnoreCase);

    private Task OpenCollectionAsync(StudioContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Node is not { Kind: SidebarNodeKind.Collection, Collection: { } collection } node
            || FileStorageName.FromCollection(collection) is not { } name)
        {
            return Task.CompletedTask;
        }

        return OpenAsync(context.Shell, node.Database, name, _picker, _dialogs);
    }

    private async Task OpenFromDialogAsync(StudioContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Node is not { Kind: SidebarNodeKind.Database } node)
        {
            return;
        }

        var viewModel = new OpenFileStorageViewModel(node.Database);

        // Not awaited: the dialog shows while the storages load, and the load shows its own errors.
        _ = viewModel.LoadAsync();
        await _dialogs.ShowOpenAsync(viewModel);

        if (viewModel.Result is not { } name)
        {
            return;
        }

        if (!node.Database.IsOpen)
        {
            context.Shell.ShowError(DatabaseClosedMessage);
            return;
        }

        await OpenAsync(context.Shell, node.Database, name, _picker, _dialogs);
    }
}
