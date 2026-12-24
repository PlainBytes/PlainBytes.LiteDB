using System.Security.Cryptography;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.FileStorage;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.FileStorage;

public sealed class FileStorageTransferTests : IDisposable
{
    private const int MiB = 1024 * 1024;

    private readonly TempFolder _folder = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly FakePicker _picker = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task Uploaded_files_download_byte_identical()
    {
        var (shell, window) = Show();
        try
        {
            var tab = await OpenTabAsync(shell, _folder.File("files.db"));
            var database = tab.Database;
            var report = new MemoryFile("report.pdf", RandomBytes((3 * MiB) + 12_345, seed: 1));
            var notes = new MemoryFile("notes.txt", "hello"u8.ToArray());
            var texts = RecordProgress(tab);
            shell.Workspace.Find(new SidebarNode(SidebarNodeKind.Collection, database, "_files")).Should().BeNull();

            _picker.Uploads.Enqueue([report, notes]);
            await tab.Toolbar.UploadCommand.ExecuteAsync(null);

            tab.TransferError.Should().BeNull();
            tab.IsTransferring.Should().BeFalse();
            tab.Progress.Should().BeNull();
            tab.Files.Select(file => file.Id.AsString).Should().Equal("notes.txt", "report.pdf");
            tab.Results.CountText.Should().Be("2 files · 3.0 MB");
            texts.Should().Contain("Uploading report.pdf: 0 B of 3.0 MB (0%)")
                .And.Contain("Uploading report.pdf: 3.0 MB of 3.0 MB (100%)")
                .And.Contain("Uploading notes.txt: 5 B of 5 B (100%)");
            texts.FindIndex(text => text.Contains("notes.txt", StringComparison.Ordinal))
                .Should().BeGreaterThan(texts.FindLastIndex(text => text.Contains("report.pdf", StringComparison.Ordinal)), "the files upload one after another");

            // The storage's first upload read the sidebar again, so its collections show.
            shell.Workspace.Find(new SidebarNode(SidebarNodeKind.Collection, database, "_files")).Should().NotBeNull();
            shell.Workspace.Find(new SidebarNode(SidebarNodeKind.Collection, database, "_chunks")).Should().NotBeNull();

            tab.Toolbar.DownloadCommand.CanExecute(null).Should().BeFalse("nothing is selected");
            tab.Results.Select([1]);
            tab.SelectedFile!.Id.AsString.Should().Be("report.pdf");
            tab.Toolbar.DownloadCommand.CanExecute(null).Should().BeTrue();
            var saved = new MemoryFile("saved.pdf");
            _picker.Download = name =>
            {
                name.Should().Be("report.pdf");
                return saved;
            };

            await tab.Toolbar.DownloadCommand.ExecuteAsync(null);

            tab.TransferError.Should().BeNull();
            texts.Should().Contain("Downloading report.pdf: 3.0 MB of 3.0 MB (100%)");
            SHA256.HashData(saved.Written!).Should().Equal(SHA256.HashData(report.Content));
            saved.Deleted.Should().BeFalse();
            tab.SelectedFile!.Id.AsString.Should().Be("report.pdf", "the list reloaded and kept the selection");

            // The buttons show in the results toolbar.
            var buttons = window.GetVisualDescendants().OfType<Button>().ToList();
            buttons.Should().Contain(button => Equals(button.Content, FileStorageToolbar.UploadHeader) && button.IsEffectivelyVisible && button.IsEffectivelyEnabled);
            buttons.Should().Contain(button => Equals(button.Content, FileStorageToolbar.DownloadHeader) && button.IsEffectivelyVisible);
            FileStorageToolbar.UploadHeader.Should().Be("Upload files");
            FileStorageToolbar.DownloadHeader.Should().Be("Download file");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_large_upload_shows_progress_and_leaves_the_UI_thread_free()
    {
        var (shell, window) = Show();
        using var source = new GatedStream(RandomBytes(32 * MiB, seed: 2), gateAt: 16 * MiB);
        try
        {
            var tab = await OpenTabAsync(shell, _folder.File("files.db"));
            var texts = RecordProgress(tab);
            _picker.Uploads.Enqueue([new MemoryFile("big.bin", source)]);

            var upload = tab.Toolbar.UploadCommand.ExecuteAsync(null);
            await UiWait.UntilAsync(() => tab.ProgressText == "Uploading big.bin: 16.0 MB of 32.0 MB (50%)");

            // Mid-transfer, work posted to the UI thread runs before the upload ends.
            var ranMidTransfer = await Dispatcher.UIThread.InvokeAsync(() => !upload.IsCompleted);
            ranMidTransfer.Should().BeTrue();
            upload.IsCompleted.Should().BeFalse();
            tab.IsTransferring.Should().BeTrue();
            texts.Distinct().Should().HaveCountGreaterThanOrEqualTo(2);
            tab.Toolbar.UploadCommand.CanExecute(null).Should().BeFalse();

            // The progress shows in words under the list, with its numbers in mono, beside a
            // spinner and without a progress bar.
            var view = window.GetVisualDescendants().OfType<FileStorageView>().Single();
            var progress = view.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "ProgressText");
            progress.IsEffectivelyVisible.Should().BeTrue();
            var runs = progress.Inlines!.OfType<Run>().ToList();
            string.Concat(runs.Select(run => run.Text)).Should().Be("Uploading big.bin: 16.0 MB of 32.0 MB (50%)");
            runs.Where(run => run.Classes.Contains("mono")).Select(run => run.Text).Should().Equal("16.0 MB", "32.0 MB", "50%");
            var mono = window.FindResource("FontMono");
            runs.Where(run => run.Classes.Contains("mono")).Should().OnlyContain(run => Equals(run.FontFamily, mono));
            runs.Should().Contain(run => !run.Classes.Contains("mono") && !Equals(run.FontFamily, mono));
            view.GetVisualDescendants().OfType<ProgressBar>().Should().BeEmpty();
            await Waits.SpinnerAsync(view, "Uploading big.bin: 16.0 MB of 32.0 MB (50%)");

            source.Open();
            await upload;

            tab.TransferError.Should().BeNull();
            texts.Should().Contain("Uploading big.bin: 32.0 MB of 32.0 MB (100%)");
            tab.Files.Should().ContainSingle().Which.Length.Should().Be(32 * MiB);
            progress.IsEffectivelyVisible.Should().BeFalse();
            Waits.Spinners(view).Should().BeEmpty();
        }
        finally
        {
            source.Open();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Closing_during_an_upload_asks_then_stops_it_and_cleans_up()
    {
        var (shell, window) = Show();
        using var source = new GatedStream(RandomBytes(8 * MiB, seed: 3), gateAt: 3 * MiB);
        try
        {
            var tab = await OpenTabAsync(shell, _folder.File("files.db"));
            tab.Should().BeAssignableTo<ICloseGuard>();
            (await tab.CanCloseAsync()).Should().BeTrue("nothing runs, so it closes without asking");
            _dialogs.Requests.Should().BeEmpty();

            _picker.Uploads.Enqueue([new MemoryFile("big.bin", source), new MemoryFile("next.bin", [1, 2, 3])]);
            var upload = tab.Toolbar.UploadCommand.ExecuteAsync(null);
            await UiWait.UntilAsync(() => source.IsWaiting);

            // "No" keeps the tab and the upload.
            _dialogs.Answer = _ => false;
            (await shell.CloseDocumentAsync(tab)).Should().BeFalse();
            shell.Documents.Should().Contain(tab);
            _dialogs.Requests.Should().ContainSingle().Which.Message.Should().Be("Stop the upload and close?");
            tab.IsTransferring.Should().BeTrue();

            // "Yes" stops between blocks, removes the partial upload and skips the next file.
            _dialogs.Answer = _ => true;
            var closing = shell.CloseDocumentAsync(tab);
            await UiWait.UntilAsync(() => _dialogs.Requests.Count == 2);
            closing.IsCompleted.Should().BeFalse("it waits until the upload has stopped");
            source.Open();

            (await closing).Should().BeTrue();
            await upload;
            shell.Documents.Should().NotContain(tab);
            tab.IsTransferring.Should().BeFalse();
            tab.TransferError.Should().BeNull("a stop is not an error");

            // The tab is closing, so neither the list nor the sidebar was read again.
            shell.Workspace.Find(new SidebarNode(SidebarNodeKind.Collection, tab.Database, "_files")).Should().BeNull();

            var (files, chunks) = await tab.Database.Worker.RunAsync(database =>
                (database.GetCollection("_files").Count(), database.GetCollection("_chunks").Count()));
            files.Should().Be(0);
            chunks.Should().Be(0);
        }
        finally
        {
            source.Open();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Uploading_a_stored_name_asks_first_and_no_keeps_the_original()
    {
        var (shell, window) = Show();
        try
        {
            var tab = await OpenTabAsync(shell, _folder.File("files.db"));
            _picker.Uploads.Enqueue([new MemoryFile("a.txt", "original"u8.ToArray())]);
            await tab.Toolbar.UploadCommand.ExecuteAsync(null);
            _dialogs.Requests.Should().BeEmpty("a new name uploads without asking");

            _dialogs.Answer = _ => false;
            _picker.Uploads.Enqueue([new MemoryFile("a.txt", "replacement"u8.ToArray()), new MemoryFile("b.txt", "b"u8.ToArray())]);
            await tab.Toolbar.UploadCommand.ExecuteAsync(null);

            var request = _dialogs.Requests.Should().ContainSingle().Subject;
            request.Should().Be(tab.ReplaceRequest("a.txt"));
            request.Title.Should().Be("Replace file");
            request.Message.Should().Contain("a.txt").And.Contain("stopping the upload loses it");
            request.Confirm.Should().Be("Replace");
            (await tab.Store.ReadHeadAsync("a.txt", 100)).Should().Equal("original"u8.ToArray());
            tab.Files.Select(file => file.Id.AsString).Should().Equal("a.txt", "b.txt");
            tab.TransferError.Should().BeNull();

            _dialogs.Answer = _ => true;
            _picker.Uploads.Enqueue([new MemoryFile("a.txt", "replacement"u8.ToArray())]);
            await tab.Toolbar.UploadCommand.ExecuteAsync(null);

            _dialogs.Requests.Should().HaveCount(2);
            (await tab.Store.ReadHeadAsync("a.txt", 100)).Should().Equal("replacement"u8.ToArray());
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_read_only_database_disables_upload_but_not_download()
    {
        var file = _folder.File("files.db");
        using (var database = new LiteDatabase(file))
        {
            database.GetStorage<string>().Upload("a.txt", "a.txt", new MemoryStream("hello"u8.ToArray()));
        }

        var (shell, window) = Show();
        try
        {
            var tab = await OpenTabAsync(shell, file, readOnly: true);
            tab.IsReadOnly.Should().BeTrue();
            tab.Toolbar.UploadCommand.CanExecute(null).Should().BeFalse();

            tab.Results.Select([0]);
            tab.Toolbar.DownloadCommand.CanExecute(null).Should().BeTrue();
            Dispatcher.UIThread.RunJobs();
            var buttons = window.GetVisualDescendants().OfType<Button>().ToList();
            buttons.Single(button => Equals(button.Content, FileStorageToolbar.UploadHeader)).IsEffectivelyEnabled.Should().BeFalse();
            buttons.Single(button => Equals(button.Content, FileStorageToolbar.DownloadHeader)).IsEffectivelyEnabled.Should().BeTrue();

            var saved = new MemoryFile("a.txt");
            _picker.Download = _ => saved;
            await tab.Toolbar.DownloadCommand.ExecuteAsync(null);
            saved.Written.Should().Equal("hello"u8.ToArray());
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Transfer_errors_show_in_words_and_a_failed_download_is_deleted()
    {
        var (shell, window) = Show();
        try
        {
            var tab = await OpenTabAsync(shell, _folder.File("files.db"));
            _picker.Uploads.Enqueue([new MemoryFile("broken.bin", new IOException("The disk is unreadable.")), new MemoryFile("ok.txt", [1])]);
            await tab.Toolbar.UploadCommand.ExecuteAsync(null);

            tab.TransferError.Should().Be("broken.bin could not be uploaded. The disk is unreadable.");
            tab.Files.Select(file => file.Id.AsString).Should().Equal("ok.txt");
            Dispatcher.UIThread.RunJobs();
            var view = window.GetVisualDescendants().OfType<FileStorageView>().Single();
            view.GetVisualDescendants().OfType<TextBlock>()
                .Should().Contain(text => text.Text == tab.TransferError && text.IsEffectivelyVisible && text.Classes.Contains("error"));

            tab.Results.Select([0]);
            var target = new MemoryFile("ok.txt") { WriteError = new IOException("The disk is full.") };
            _picker.Download = _ => target;
            await tab.Toolbar.DownloadCommand.ExecuteAsync(null);

            tab.TransferError.Should().Be("ok.txt could not be downloaded. The disk is full.");
            target.Deleted.Should().BeTrue();

            // A target that could not be opened was never written, so it is not deleted: it may be the user's original.
            var original = new MemoryFile("ok.txt") { OpenWriteError = new UnauthorizedAccessException("Access to the file is denied.") };
            _picker.Download = _ => original;
            await tab.Toolbar.DownloadCommand.ExecuteAsync(null);

            tab.TransferError.Should().Be("ok.txt could not be downloaded. Access to the file is denied.");
            original.Deleted.Should().BeFalse();
            original.Written.Should().BeNull();

            // The next transfer clears the error.
            _picker.Download = _ => new MemoryFile("ok.txt");
            await tab.Toolbar.DownloadCommand.ExecuteAsync(null);
            tab.TransferError.Should().BeNull();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_download_to_the_open_database_or_its_files_is_refused_before_anything_is_written()
    {
        var (shell, window) = Show();
        try
        {
            var file = _folder.File("files.db");
            var tab = await OpenTabAsync(shell, file);
            _picker.Uploads.Enqueue([new MemoryFile("report.pdf", RandomBytes(4096, seed: 3))]);
            await tab.Toolbar.UploadCommand.ExecuteAsync(null);
            tab.Results.Select([0]);
            var before = File.ReadAllBytes(file);
            var folder = Path.GetDirectoryName(file)!;
            var spellings = new List<string>
            {
                file,
                Path.Combine(folder, ".", "sub", "..", "files.db"),
                file + Path.DirectorySeparatorChar,
                Path.Combine(folder, "files-log.db"),
                Path.Combine(folder, "files-tmp.db"),
            };
            if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS())
            {
                spellings.Add(Path.Combine(folder, "FILES.DB"));
            }

            if (TryLink(_folder.File("alias.db"), file))
            {
                spellings.Add(_folder.File("alias.db"));
            }

            foreach (var spelling in spellings)
            {
                var target = new MemoryFile("files.db") { LocalPath = spelling };
                _picker.Download = _ => target;

                await tab.Toolbar.DownloadCommand.ExecuteAsync(null);

                tab.TransferError.Should().Be($"report.pdf could not be downloaded. {FilePaths.DatabaseFileMessage}", spelling);
                target.Written.Should().BeNull("the target was never opened: {0}", spelling);
                target.Deleted.Should().BeFalse(spelling);
                tab.IsTransferring.Should().BeFalse();
            }

            File.ReadAllBytes(file).Should().Equal(before);

            // Another file next to the database downloads as before.
            var other = new MemoryFile("report.pdf") { LocalPath = _folder.File("report.pdf") };
            _picker.Download = _ => other;
            await tab.Toolbar.DownloadCommand.ExecuteAsync(null);
            tab.TransferError.Should().BeNull();
            other.Written.Should().HaveCount(4096);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_download_onto_another_open_database_or_its_log_file_is_refused()
    {
        var (shell, window) = Show();
        var other = _folder.File("other.db");
        using (var create = new LiteDatabase(other))
        {
            create.GetCollection("items").Insert(new BsonDocument { ["a"] = 1 });
        }

        await using var second = new DatabaseService(new ConnectionOptions(other));
        await second.OpenAsync();
        try
        {
            var tab = await OpenTabAsync(shell, _folder.File("files.db"));
            _picker.Uploads.Enqueue([new MemoryFile("report.pdf", RandomBytes(4096, seed: 4))]);
            await tab.Toolbar.UploadCommand.ExecuteAsync(null);
            tab.Results.Select([0]);
            var before = File.ReadAllBytes(other);

            foreach (var spelling in new[] { other, _folder.File("other-log.db") })
            {
                var target = new MemoryFile("other.db") { LocalPath = spelling };
                _picker.Download = _ => target;

                await tab.Toolbar.DownloadCommand.ExecuteAsync(null);

                tab.TransferError.Should().Be($"report.pdf could not be downloaded. {FilePaths.DatabaseFileMessage}", spelling);
                target.Written.Should().BeNull(spelling);
            }

            File.ReadAllBytes(other).Should().Equal(before);
            (await second.Worker.RunAsync(database => database.GetCollection("items").Count())).Should().Be(1);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Cancelling_the_picker_transfers_nothing()
    {
        var (shell, window) = Show();
        try
        {
            var tab = await OpenTabAsync(shell, _folder.File("files.db"));
            await tab.Toolbar.UploadCommand.ExecuteAsync(null);

            tab.Files.Should().BeEmpty();
            tab.TransferError.Should().BeNull();
            tab.IsTransferring.Should().BeFalse();
            shell.Workspace.Find(new SidebarNode(SidebarNodeKind.Collection, tab.Database, "_files")).Should().BeNull();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [Fact]
    public void The_status_words_show_the_total_and_share_when_known()
    {
        new TransferStatus("Uploading", "report.pdf", new TransferProgress(13_002_342, 80 * MiB)).Text
            .Should().Be("Uploading report.pdf: 12.4 MB of 80.0 MB (15%)");
        new TransferStatus("Uploading", "report.pdf", new TransferProgress(80 * MiB - 1, 80 * MiB)).Text
            .Should().Be("Uploading report.pdf: 80.0 MB of 80.0 MB (99%)", "100% shows only when it is done");
        new TransferStatus("Downloading", "empty.bin", new TransferProgress(0, 0)).Text
            .Should().Be("Downloading empty.bin: 0 B of 0 B (100%)");
        new TransferStatus("Uploading", "pipe", new TransferProgress(2 * MiB, -1)).Text
            .Should().Be("Uploading pipe: 2.0 MB");
    }

    [AvaloniaFact]
    public async Task Progress_reports_coalesce_and_the_last_one_shows()
    {
        var shown = new List<int>();
        var progress = new CoalescingProgress<int>(shown.Add);

        // Reported while the UI thread is busy, so none has shown yet when the next comes.
        for (var i = 1; i <= 1000; i++)
        {
            progress.Report(i);
        }

        shown.Should().BeEmpty();
        Dispatcher.UIThread.RunJobs();

        shown.Should().Equal(1000);

        await Task.Run(() => progress.Report(1001));
        Dispatcher.UIThread.RunJobs();
        shown.Should().Equal(1000, 1001);
    }

    private (MainWindowViewModel Shell, MainWindow Window) Show()
    {
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new FileStorageFeature(_dialogs, _picker)]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        return (shell, window);
    }

    private async Task<FileStorageViewModel> OpenTabAsync(MainWindowViewModel shell, string file, bool readOnly = false)
    {
        if (!File.Exists(file))
        {
            using var create = new LiteDatabase(file);
        }

        await shell.OpenAsync(new ConnectionOptions(file) { ReadOnly = readOnly });
        var database = shell.Workspace.Databases.Single().Database;
        var tab = await FileStorageFeature.OpenAsync(shell, database, FileStorageName.Default, _picker, _dialogs);
        tab.Should().NotBeNull();
        tab!.IsLoaded.Should().BeTrue();
        Dispatcher.UIThread.RunJobs();
        return tab;
    }

    /// <summary>Every progress text the tab shows, in order.</summary>
    private static List<string> RecordProgress(FileStorageViewModel tab)
    {
        var texts = new List<string>();
        tab.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(FileStorageViewModel.ProgressText) && tab.ProgressText is { } text)
            {
                texts.Add(text);
            }
        };
        return texts;
    }

    /// <summary>Links <paramref name="link"/> to <paramref name="target"/>, or returns false where symbolic links can't be created.</summary>
    private static bool TryLink(string link, string target)
    {
        try
        {
            File.CreateSymbolicLink(link, target);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            return false;
        }
    }

    private static byte[] RandomBytes(int length, int seed)
    {
        var bytes = new byte[length];
        new Random(seed).NextBytes(bytes);
        return bytes;
    }

    /// <summary>Answers each question with <see cref="Answer"/> and records it.</summary>
    private sealed class FakeDialogs : IFileStorageDialogs
    {
        public List<ConfirmRequest> Requests { get; } = [];

        public Func<ConfirmRequest, bool> Answer { get; set; } = _ => false;

        public Task ShowOpenAsync(OpenFileStorageViewModel viewModel) => Task.CompletedTask;

        public Task<bool> ConfirmAsync(ConfirmRequest request)
        {
            Requests.Add(request);
            return Task.FromResult(Answer(request));
        }

        public Task ShowMetadataEditorAsync(MetadataEditorViewModel viewModel) => Task.CompletedTask;
    }

    /// <summary>Picks the next queued uploads, none when the queue is empty, and the download target from <see cref="Download"/>.</summary>
    private sealed class FakePicker : ITransferPicker
    {
        public Queue<IReadOnlyList<ITransferFile>> Uploads { get; } = [];

        public Func<string, ITransferFile?> Download { get; set; } = _ => null;

        public Task<IReadOnlyList<ITransferFile>> PickUploadsAsync() =>
            Task.FromResult(Uploads.TryDequeue(out var files) ? files : (IReadOnlyList<ITransferFile>)[]);

        public Task<ITransferFile?> PickDownloadAsync(string suggestedName) => Task.FromResult(Download(suggestedName));
    }

    /// <summary>A picked file in memory. What is written to it is kept in <see cref="Written"/> when its stream closes.</summary>
    private sealed class MemoryFile : ITransferFile
    {
        private readonly Stream? _source;
        private readonly Exception? _readError;

        public MemoryFile(string name, byte[]? content = null)
        {
            Name = name;
            Content = content ?? [];
        }

        public MemoryFile(string name, Stream source)
            : this(name)
        {
            _source = source;
        }

        public MemoryFile(string name, Exception readError)
            : this(name)
        {
            _readError = readError;
        }

        public string Name { get; }

        public string? LocalPath { get; init; }

        public byte[] Content { get; }

        public byte[]? Written { get; private set; }

        public bool Deleted { get; private set; }

        public Exception? WriteError { get; init; }

        public Exception? OpenWriteError { get; init; }

        public Task<Stream> OpenReadAsync() =>
            _readError is not null ? Task.FromException<Stream>(_readError) : Task.FromResult(_source ?? new MemoryStream(Content, writable: false));

        public Task<Stream> OpenWriteAsync() =>
            OpenWriteError is not null ? Task.FromException<Stream>(OpenWriteError) : Task.FromResult<Stream>(new CapturingStream(this));

        public Task DeleteAsync()
        {
            Deleted = true;
            return Task.CompletedTask;
        }

        private sealed class CapturingStream(MemoryFile file) : MemoryStream
        {
            public override void Write(byte[] buffer, int offset, int count)
            {
                if (file.WriteError is not null)
                {
                    throw file.WriteError;
                }

                base.Write(buffer, offset, count);
            }

            protected override void Dispose(bool disposing)
            {
                file.Written = ToArray();
                base.Dispose(disposing);
            }
        }
    }

    /// <summary>
    /// A seekable source whose reads wait at <c>gateAt</c> bytes until <see cref="Open"/>, so a
    /// test can act while an upload is in the middle.
    /// </summary>
    private sealed class GatedStream(byte[] content, int gateAt) : MemoryStream(content, writable: false)
    {
        private readonly ManualResetEventSlim _gate = new();
        private volatile bool _isWaiting;

        /// <summary>Whether a read is waiting at the gate.</summary>
        public bool IsWaiting => _isWaiting;

        public void Open() => _gate.Set();

        // A derived MemoryStream reads spans through this overload too.
        public override int Read(byte[] buffer, int offset, int count)
        {
            if (!_gate.IsSet)
            {
                if (Position >= gateAt)
                {
                    _isWaiting = true;
                    _gate.Wait(TimeSpan.FromSeconds(30));
                    _isWaiting = false;
                }
                else
                {
                    count = (int)Math.Min(count, gateAt - Position);
                }
            }

            return base.Read(buffer, offset, count);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _gate.Set();
            }

            base.Dispose(disposing);
        }
    }
}
