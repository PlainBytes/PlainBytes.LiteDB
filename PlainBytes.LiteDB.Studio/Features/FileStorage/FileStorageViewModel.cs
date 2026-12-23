using System.Globalization;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio.Features.FileStorage;

/// <summary>
/// A tab with the files of one file storage, titled with its files collection. It closes with its
/// database. Its toolbar uploads files, one after another, and downloads the selected one; the
/// copying runs off the UI thread and shows its progress in words. Closing the tab during a
/// transfer asks first, and stopping it cleans up what it left. The selected file previews in a
/// side pane. The toolbar also edits the selected file's metadata, as a double-click or F2 on its
/// row does, and deletes the selected files with their chunks, after asking; both are disabled on
/// a read-only database. A new transfer, edit or delete clears the error line of the last one.
/// Disposing it, as closing the tab does, releases the preview's image.
/// </summary>
public sealed partial class FileStorageViewModel : ObservableObject, IDocument, IDatabaseDocument, ICloseGuard, IDisposable
{
    private static readonly string[] SizeUnits = ["KB", "MB", "GB", "TB", "PB"];

    private readonly ITransferPicker _picker;
    private readonly IFileStorageDialogs _dialogs;
    private readonly IStudioShell? _shell;

    /// <summary>The running upload or download, from the picker to the reload; null when idle.</summary>
    private Transfer? _transfer;

    /// <summary>Marks the file whose progress shows, so late reports of an earlier one are dropped.</summary>
    private object? _tracked;

    /// <summary>Picks files and asks with the platform's dialogs.</summary>
    public FileStorageViewModel(DatabaseService database, FileStorageName name)
        : this(database, name, new StorageTransferPicker(), new WindowFileStorageDialogs(), null)
    {
    }

    /// <param name="database">The open database.</param>
    /// <param name="name">The storage's collections.</param>
    /// <param name="picker">Picks the files to upload and where to save a download.</param>
    /// <param name="dialogs">Asks before a replace and before stopping a transfer.</param>
    /// <param name="shell">
    /// The shell. When it is an <see cref="IDatabaseWorkspace"/>, the sidebar is read again after a
    /// storage's first upload, so its collections show.
    /// </param>
    public FileStorageViewModel(
        DatabaseService database,
        FileStorageName name,
        ITransferPicker picker,
        IFileStorageDialogs dialogs,
        IStudioShell? shell)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(picker);
        ArgumentNullException.ThrowIfNull(dialogs);

        Database = database;
        Store = new FileStorageStore(database, name);
        _picker = picker;
        _dialogs = dialogs;
        _shell = shell;
        Preview = new FilePreviewViewModel(Store.ReadHeadAsync);
        Toolbar = new FileStorageToolbar(UploadFilesCommand, DownloadFileCommand, EditMetadataCommand, DeleteFilesCommand);
        Results.ToolbarContent = Toolbar;
        Results.IsReadOnly = IsReadOnly;
        Results.EmptyText = IsReadOnly ? "The database is open read-only, so none can be uploaded." : "Upload a file to store it here.";
        Results.PropertyChanged += OnResultsChanged;
        Results.EditRequested += OnEditRequested;
    }

    /// <summary>The columns of the file list, in order.</summary>
    public static IReadOnlyList<string> Columns { get; } = ["_id", "filename", "mimeType", "length", "chunks", "uploadDate", "metadata"];

    /// <summary>The loading state in words.</summary>
    public static string LoadingText => "Loading the files";

    public DatabaseService Database { get; }

    public FileStorageStore Store { get; }

    public FileStorageName Name => Store.Name;

    public string Title => Name.Files;

    /// <summary>The file list, one document per file with the <see cref="Columns"/>.</summary>
    public DocumentResultsViewModel Results { get; } = new();

    /// <summary>The files shown, in id order.</summary>
    public IReadOnlyList<LiteFileInfo<BsonValue>> Files { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoaded))]
    public partial bool IsLoading { get; private set; }

    /// <summary>Why the files could not be loaded, in words, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(IsLoaded))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>Whether the file list shows: not loading and no error.</summary>
    public bool IsLoaded => !IsLoading && Error is null;

    /// <summary>The selected file's preview, in the side pane.</summary>
    public FilePreviewViewModel Preview { get; }

    /// <summary>The tab's buttons, shown in the <see cref="Results"/> toolbar.</summary>
    public FileStorageToolbar Toolbar { get; }

    /// <summary>Whether the database is open read-only, so nothing can be uploaded, edited or deleted.</summary>
    public bool IsReadOnly => Database.Options.ReadOnly;

    /// <summary>The one selected file, which Download file saves, or null.</summary>
    public LiteFileInfo<BsonValue>? SelectedFile =>
        Results.SelectedIndexes is [var index] && index < Files.Count ? Files[index] : null;

    /// <summary>
    /// Whether an upload or download runs, from picking the files until the list has reloaded.
    /// The tab asks before it closes meanwhile.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UploadFilesCommand), nameof(DownloadFileCommand))]
    public partial bool IsTransferring { get; private set; }

    /// <summary>The file being copied and how far it has got, or null between files and when idle.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressText), nameof(HasProgress), nameof(HasStatus))]
    public partial TransferStatus? Progress { get; private set; }

    /// <summary>The progress in words, such as "Uploading report.pdf: 12.4 MB of 80.0 MB (15%)", or null.</summary>
    public string? ProgressText => Progress?.Text;

    public bool HasProgress => Progress is not null;

    /// <summary>Why the last transfer failed, in words, one line per file, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTransferError), nameof(HasStatus))]
    public partial string? TransferError { get; private set; }

    public bool HasTransferError => TransferError is not null;

    /// <summary>Why the last delete failed, in words, one line per file, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChangeError), nameof(HasStatus))]
    public partial string? ChangeError { get; private set; }

    public bool HasChangeError => ChangeError is not null;

    /// <summary>Whether the status line under the list shows: a transfer's progress or an error.</summary>
    public bool HasStatus => HasProgress || HasTransferError || HasChangeError;

    /// <summary>
    /// During a transfer, asks whether to stop it and close. Stopping waits until the transfer has
    /// stopped between two blocks and removed what it wrote, such as a partial upload or download.
    /// </summary>
    public async Task<bool> CanCloseAsync()
    {
        if (_transfer is not { } transfer)
        {
            return true;
        }

        var noun = transfer.IsUpload ? "upload" : "download";
        var stop = await _dialogs.ConfirmAsync(new ConfirmRequest(
            $"Stop the {noun}",
            $"Stop the {noun} and close?",
            "Stop and close",
            transfer.IsUpload ? "Keep uploading" : "Keep downloading"));
        if (!stop)
        {
            return false;
        }

        // The transfer may have finished while the question showed.
        if (ReferenceEquals(_transfer, transfer))
        {
            transfer.IsClosing = true;
            transfer.Stop.Cancel();
        }

        await transfer.Done.Task;
        return true;
    }

    /// <summary>Releases the preview's image and stops following the file list. The shell calls it when the tab closes.</summary>
    public void Dispose()
    {
        Results.PropertyChanged -= OnResultsChanged;
        Results.EditRequested -= OnEditRequested;
        Preview.Dispose();
    }

    /// <summary>
    /// Lists the files on the database's worker, off the UI thread, and shows them. The first load
    /// also reads the database's collation, so later changes don't wait for it behind a transfer.
    /// A failure shows in <see cref="Error"/>; it is not thrown.
    /// </summary>
    public async Task LoadAsync()
    {
        IsLoading = true;
        Error = null;
        try
        {
            var files = await Store.ListAsync();
            Files = files;
            Results.Show(files.Select(file => (BsonValue)ToDocument(file)), Columns, Caption(files));
        }
        catch (Exception ex)
        {
            Files = [];
            Results.Clear();
            Error = $"The files of {Name.Files} could not be loaded. {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Asks for files and uploads them one after another, each as the id of its name. A name that
    /// is already stored asks first whether to replace it; declining skips that file. A storage's
    /// first upload reads the sidebar again, and the list reloads at the end. What fails shows in
    /// <see cref="TransferError"/>; it is not thrown.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanUploadFiles))]
    private async Task UploadFilesAsync()
    {
        var transfer = Begin(isUpload: true);
        var errors = new List<string>();
        try
        {
            var files = await _picker.PickUploadsAsync();
            var wasEmpty = Files.Count == 0;
            var tried = false;
            foreach (var file in files)
            {
                if (transfer.Stop.IsCancellationRequested)
                {
                    break;
                }

                tried |= await UploadAsync(file, transfer.Stop.Token, errors);
            }

            // A stop that closes the tab skips the sidebar and the list: the tab is going away.
            if (tried && !transfer.IsClosing)
            {
                if (wasEmpty && _shell is IDatabaseWorkspace workspace)
                {
                    await workspace.RefreshDatabaseAsync(Database);
                }

                await ReloadAsync();
            }
        }
        catch (Exception ex)
        {
            errors.Add($"The files could not be uploaded. {ex.Message}");
        }
        finally
        {
            End(transfer, errors);
        }
    }

    private bool CanUploadFiles() => !IsReadOnly && !IsTransferring;

    /// <summary>
    /// Asks where to save the selected file and downloads it there. Every open database and the
    /// files the engine keeps next to them are refused before anything is written. A download that fails or
    /// is stopped deletes the partial file. The list reloads at the end. What fails shows in
    /// <see cref="TransferError"/>; it is not thrown.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanDownloadFile))]
    private async Task DownloadFileAsync()
    {
        if (SelectedFile is not { } file)
        {
            return;
        }

        var transfer = Begin(isUpload: false);
        var errors = new List<string>();
        try
        {
            if (await _picker.PickDownloadAsync(file.Filename) is not { } target)
            {
                return;
            }

            // Writing an open database, or a file the engine keeps next to it, would damage it.
            if (target.LocalPath is { } path && FilePaths.IsDatabaseFile(path, [Database.Options.Filename, .. DatabaseService.OpenFilenames]))
            {
                errors.Add($"{file.Filename} could not be downloaded. {FilePaths.DatabaseFileMessage}");
                return;
            }

            try
            {
                await DownloadAsync(file, target, transfer.Stop.Token);
            }
            catch (OperationCanceledException) when (transfer.Stop.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                errors.Add($"{file.Filename} could not be downloaded. {ex.Message}");
            }

            if (!transfer.IsClosing)
            {
                await ReloadAsync(file.Id);
            }
        }
        catch (Exception ex)
        {
            errors.Add($"{file.Filename} could not be downloaded. {ex.Message}");
        }
        finally
        {
            End(transfer, errors);
        }
    }

    private bool CanDownloadFile() => !IsTransferring && SelectedFile is not null;

    /// <summary>
    /// Opens the edit metadata dialog for <paramref name="file"/>, or for the selected file when it
    /// is null. The dialog saves, and refuses invalid JSON and a file being uploaded in words; once
    /// it has saved, the file's row shows the new metadata.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanEditMetadata))]
    private async Task EditMetadataAsync(LiteFileInfo<BsonValue>? file)
    {
        file ??= SelectedFile;
        if (file is null || IsReadOnly)
        {
            return;
        }

        TransferError = null;
        ChangeError = null;

        var editor = new MetadataEditorViewModel(file.Filename, file.Metadata, metadata => Store.SetMetadataAsync(file.Id, metadata));
        await _dialogs.ShowMetadataEditorAsync(editor);
        if (editor.Saved is not { } saved)
        {
            return;
        }

        // The list may have reloaded while the dialog showed, so the row is found by its id.
        var index = IndexOf(file.Id);
        if (index < 0)
        {
            return;
        }

        Files[index].Metadata = saved;
        Results.Replace(index, ToDocument(Files[index]));
    }

    private bool CanEditMetadata(LiteFileInfo<BsonValue>? file) => !IsReadOnly && (file ?? SelectedFile) is not null;

    /// <summary>
    /// Asks, then deletes the selected files with their chunks, one after another, and removes
    /// their rows. A file that could not be deleted, such as one being uploaded, keeps its row and
    /// says why in <see cref="ChangeError"/>; it is not thrown.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanDeleteFiles))]
    private async Task DeleteFilesAsync()
    {
        var files = Results.SelectedIndexes.Where(index => index < Files.Count).Select(index => Files[index]).ToList();
        if (files.Count == 0 || IsReadOnly)
        {
            return;
        }

        TransferError = null;
        ChangeError = null;
        if (!await _dialogs.ConfirmAsync(DeleteRequest(files)))
        {
            return;
        }

        var errors = new List<string>();
        foreach (var file in files)
        {
            try
            {
                // False means it was already gone, so its row goes too.
                await Store.DeleteAsync(file.Id);
                RemoveRow(file.Id);
            }
            catch (Exception ex)
            {
                errors.Add($"{file.Filename} could not be deleted. {ex.Message}");
            }
        }

        ChangeError = errors.Count == 0 ? null : string.Join(Environment.NewLine, errors);
    }

    private bool CanDeleteFiles() => !IsReadOnly && Results.SelectedIndexes.Count > 0;

    /// <summary>The question before Delete files deletes <paramref name="files"/>.</summary>
    public ConfirmRequest DeleteRequest(IReadOnlyList<LiteFileInfo<BsonValue>> files)
    {
        ArgumentNullException.ThrowIfNull(files);

        return files.Count == 1
            ? new ConfirmRequest(
                "Delete file",
                $"Delete {files[0].Filename} and its chunks from {Name.Files}? This cannot be undone.",
                "Delete file",
                "Keep the file")
            : new ConfirmRequest(
                "Delete files",
                string.Create(CultureInfo.InvariantCulture, $"Delete {files.Count:N0} files and their chunks from {Name.Files}? This cannot be undone."),
                "Delete files",
                "Keep the files");
    }

    private void OnEditRequested(object? sender, DocumentEditRequestedEventArgs e)
    {
        if (e.Row.Index >= Files.Count)
        {
            return;
        }

        var file = Files[e.Row.Index];
        if (EditMetadataCommand.CanExecute(file))
        {
            // The command catches what the dialog and the store throw, so nothing is lost here.
            _ = EditMetadataCommand.ExecuteAsync(file);
        }
    }

    private int IndexOf(BsonValue id) => Files.ToList().FindIndex(file => file.Id == id);

    /// <summary>Removes the file's row, if it is still shown, and updates the count and size.</summary>
    private void RemoveRow(BsonValue id)
    {
        var index = IndexOf(id);
        if (index < 0)
        {
            return;
        }

        var files = Files.ToList();
        files.RemoveAt(index);
        Files = files;
        Results.Remove(index);
        Results.Caption = Caption(files);
    }

    /// <summary>
    /// Uploads one file, after asking whether to replace a file with its name. Returns false if it
    /// was skipped, and true once it was tried, even if it then failed or stopped.
    /// </summary>
    private async Task<bool> UploadAsync(ITransferFile file, CancellationToken stop, List<string> errors)
    {
        var name = file.Name;
        try
        {
            var replace = await Store.ExistsAsync(name);
            if (replace && !await _dialogs.ConfirmAsync(ReplaceRequest(name)))
            {
                return false;
            }

            if (stop.IsCancellationRequested)
            {
                return false;
            }

            await using var source = await file.OpenReadAsync();
            var progress = Track("Uploading", name, source.CanSeek ? source.Length - source.Position : -1);
            await Store.UploadAsync(name, name, source, replace: replace, progress: progress, stop: stop);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            errors.Add($"{name} could not be uploaded. {ex.Message}");
        }
        finally
        {
            Untrack();
        }

        return true;
    }

    /// <summary>The question before an upload replaces a stored file.</summary>
    public ConfirmRequest ReplaceRequest(string name) => new(
        "Replace file",
        $"{Name.Files} already has a file named {name}. Replace it? The original is deleted when the upload starts, so stopping the upload loses it too.",
        "Replace",
        "Keep the original");

    private async Task DownloadAsync(LiteFileInfo<BsonValue> file, ITransferFile target, CancellationToken stop)
    {
        // A target that did not open was never written, so it may be the user's untouched original.
        var opened = false;
        var done = false;
        try
        {
            await using (var stream = await target.OpenWriteAsync())
            {
                opened = true;
                var progress = Track("Downloading", file.Filename, file.Length);
                await Store.DownloadAsync(file.Id, stream, progress, stop);
            }

            done = true;
        }
        finally
        {
            Untrack();
            if (opened && !done)
            {
                await DeletePartialAsync(target);
            }
        }
    }

    private static async Task DeletePartialAsync(ITransferFile target)
    {
        try
        {
            await target.DeleteAsync();
        }
        catch (Exception)
        {
            // The download's own error is the one to show; a partial file left behind is all this costs.
        }
    }

    private Transfer Begin(bool isUpload)
    {
        var transfer = new Transfer(isUpload);
        _transfer = transfer;
        TransferError = null;
        ChangeError = null;
        IsTransferring = true;
        return transfer;
    }

    private void End(Transfer transfer, List<string> errors)
    {
        Untrack();
        _transfer = null;
        TransferError = errors.Count == 0 ? null : string.Join(Environment.NewLine, errors);
        IsTransferring = false;
        transfer.Stop.Dispose();
        transfer.Done.TrySetResult();
    }

    /// <summary>
    /// Shows the progress of one file. Created on the UI thread, so the store's reports from its
    /// worker arrive here, coalesced; a report that arrives after the file has finished is dropped.
    /// </summary>
    private CoalescingProgress<TransferProgress> Track(string verb, string fileName, long total)
    {
        var tracked = new object();
        _tracked = tracked;
        Progress = new TransferStatus(verb, fileName, new TransferProgress(0, total));
        return new CoalescingProgress<TransferProgress>(progress =>
        {
            if (ReferenceEquals(_tracked, tracked))
            {
                Progress = new TransferStatus(verb, fileName, progress);
            }
        });
    }

    private void Untrack()
    {
        _tracked = null;
        Progress = null;
    }

    /// <summary>Loads the list again and selects the file with the id again, if it is still there.</summary>
    private async Task ReloadAsync(BsonValue? select = null)
    {
        await LoadAsync();
        if (select is not null)
        {
            var index = IndexOf(select);
            if (index >= 0)
            {
                Results.Select([index]);
            }
        }
    }

    private void OnResultsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DocumentResultsViewModel.SelectedIndexes))
        {
            OnPropertyChanged(nameof(SelectedFile));
            DownloadFileCommand.NotifyCanExecuteChanged();
            EditMetadataCommand.NotifyCanExecuteChanged();
            DeleteFilesCommand.NotifyCanExecuteChanged();

            // The preview catches its own errors and drops a read the selection has moved past.
            _ = Preview.ShowAsync(SelectedFile);
        }
    }

    /// <summary>The file as a row of the file list.</summary>
    public static BsonDocument ToDocument(LiteFileInfo<BsonValue> file)
    {
        ArgumentNullException.ThrowIfNull(file);

        return new BsonDocument
        {
            ["_id"] = file.Id,
            ["filename"] = file.Filename,
            ["mimeType"] = file.MimeType,
            ["length"] = file.Length,
            ["chunks"] = file.Chunks,
            ["uploadDate"] = file.UploadDate,
            ["metadata"] = file.Metadata ?? new BsonDocument(),
        };
    }

    /// <summary>The file count and total size, such as "3 files · 12.4 MB", or "No files".</summary>
    public static string Caption(IReadOnlyCollection<LiteFileInfo<BsonValue>> files)
    {
        ArgumentNullException.ThrowIfNull(files);

        if (files.Count == 0)
        {
            return "No files";
        }

        var count = files.Count == 1 ? "1 file" : string.Create(CultureInfo.InvariantCulture, $"{files.Count:N0} files");
        return $"{count} · {FormatSize(files.Sum(file => file.Length))}";
    }

    /// <summary>A size in bytes in words, such as "512 B" or "12.4 MB", in units of 1,024.</summary>
    public static string FormatSize(long bytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);

        if (bytes < 1024)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes} B");
        }

        // The unit is chosen after rounding, so 1,048,575 bytes shows as 1.0 MB, not 1024.0 KB.
        var size = bytes / 1024.0;
        var unit = 0;
        while (Math.Round(size, 1, MidpointRounding.AwayFromZero) >= 1024 && unit < SizeUnits.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        var rounded = Math.Round(size, 1, MidpointRounding.AwayFromZero);
        return string.Create(CultureInfo.InvariantCulture, $"{rounded:0.0} {SizeUnits[unit]}");
    }

    /// <summary>One upload or download: how to stop it, and when it has finished.</summary>
    private sealed class Transfer(bool isUpload)
    {
        public bool IsUpload { get; } = isUpload;

        /// <summary>Whether the close guard stopped it, so the tab is about to close.</summary>
        public bool IsClosing { get; set; }

        public CancellationTokenSource Stop { get; } = new();

        public TaskCompletionSource Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
