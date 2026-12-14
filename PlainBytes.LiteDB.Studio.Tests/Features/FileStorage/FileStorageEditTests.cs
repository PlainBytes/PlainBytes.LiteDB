using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.FileStorage;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.FileStorage;

public sealed class FileStorageEditTests : IDisposable
{
    private const int KiB = 1024;

    private readonly TempFolder _folder = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly FakePicker _picker = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task Edit_metadata_refuses_what_is_not_a_document_then_saves_and_persists()
    {
        var file = _folder.File("files.db");
        var (shell, window) = Show();
        try
        {
            var tab = await OpenTabAsync(shell, file);
            await tab.Store.UploadAsync("a.txt", "a.txt", new MemoryStream("a"u8.ToArray()), new BsonDocument { ["author"] = "Ann" }, stop: TestContext.Current.CancellationToken);
            await tab.Store.UploadAsync("b.txt", "b.txt", new MemoryStream("b"u8.ToArray()), stop: TestContext.Current.CancellationToken);
            await tab.LoadAsync();

            tab.Toolbar.EditMetadataCommand.CanExecute(null).Should().BeFalse("nothing is selected");
            tab.Results.IsReadOnly.Should().BeFalse("a double-click or F2 asks to edit");
            tab.Results.Select([0]);
            tab.Toolbar.EditMetadataCommand.CanExecute(null).Should().BeTrue();

            var closes = 0;
            _dialogs.Editor = async editor =>
            {
                editor.CloseRequested += (_, _) => closes++;
                editor.FileName.Should().Be("a.txt");
                JsonSerializer.Deserialize(editor.Text).Should().Be(new BsonDocument { ["author"] = "Ann" });

                editor.Text = "{ \"author\": ";
                await editor.SaveCommand.ExecuteAsync(null);
                editor.Error.Should().StartWith("The metadata is not valid JSON.");
                closes.Should().Be(0, "the dialog stays open");

                editor.Text = "[1, 2]";
                await editor.SaveCommand.ExecuteAsync(null);
                editor.Error.Should().Be("The metadata must be a JSON document in braces, such as { \"author\": \"Ann\" }.");
                closes.Should().Be(0);

                editor.Text = "{ \"author\": \"Bo\", \"pages\": 3 }";
                await editor.SaveCommand.ExecuteAsync(null);
                editor.HasError.Should().BeFalse();
                closes.Should().Be(1);
            };

            await tab.Toolbar.EditMetadataCommand.ExecuteAsync(null);

            _dialogs.Editors.Should().ContainSingle();
            var row = tab.Results.Values[0].AsDocument;
            row["metadata"].Should().Be(new BsonDocument { ["author"] = "Bo", ["pages"] = 3 });
            tab.Results.SelectedIndexes.Should().Equal(0);

            // A double-click or F2 on b's row edits b; cancelling changes nothing.
            _dialogs.Editor = editor =>
            {
                editor.FileName.Should().Be("b.txt");
                editor.CancelCommand.Execute(null);
                return Task.CompletedTask;
            };
            tab.Results.RequestEdit(tab.Results.Rows[1], "metadata").Should().BeTrue();
            await UiWait.UntilAsync(() => _dialogs.Editors.Count == 2 && !tab.Toolbar.EditMetadataCommand.IsRunning);
            tab.Results.Values[1].AsDocument["metadata"].Should().Be(new BsonDocument());

            // The change is stored: reading the list again shows it.
            await tab.LoadAsync();
            ((BsonValue)tab.Files[0].Metadata).Should().Be(new BsonDocument { ["author"] = "Bo", ["pages"] = 3 });
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        // And it is still there when the file is opened again.
        using var reopened = new LiteDatabase(file);
        ((BsonValue)reopened.GetStorage<string>().FindById("a.txt").Metadata)
            .Should().Be(new BsonDocument { ["author"] = "Bo", ["pages"] = 3 });
    }

    [AvaloniaFact]
    public async Task The_metadata_dialog_shows_its_error_in_words_and_closes_when_saved()
    {
        BsonDocument? stored = null;
        var editor = new MetadataEditorViewModel("a.txt", null, metadata =>
        {
            stored = metadata;
            return Task.FromResult(true);
        });
        var dialog = new MetadataEditorDialog { DataContext = editor };
        var closed = false;
        dialog.Closed += (_, _) => closed = true;
        dialog.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            JsonSerializer.Deserialize(editor.Text).Should().Be(new BsonDocument());
            dialog.Title.Should().Be("Edit metadata");
            var border = dialog.GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("dialog"));
            border.BorderThickness.Should().Be(new Avalonia.Thickness(1));
            var buttons = dialog.GetVisualDescendants().OfType<Button>().Where(button => button.Name is "CancelButton" or "SaveButton");
            buttons.Select(button => button.Content).Should().Equal("Cancel", "Save metadata");

            editor.Text = "not json";
            await editor.SaveCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            var error = dialog.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "ErrorText");
            error.IsEffectivelyVisible.Should().BeTrue();
            error.Classes.Should().Contain("error");
            error.Text.Should().StartWith("The metadata is not valid JSON.");
            closed.Should().BeFalse();

            editor.Text = "{ \"tag\": \"x\" }";
            await editor.SaveCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            closed.Should().BeTrue();
            ((BsonValue?)stored).Should().Be(new BsonDocument { ["tag"] = "x" });
            ReferenceEquals(editor.Saved, stored).Should().BeTrue();
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task Delete_files_asks_then_deletes_the_files_and_their_chunks()
    {
        var (shell, window) = Show();
        try
        {
            var tab = await OpenTabAsync(shell, _folder.File("files.db"));

            // Each file spans several chunks.
            foreach (var name in new[] { "a.bin", "b.bin", "c.bin" })
            {
                await tab.Store.UploadAsync(name, name, new MemoryStream(new byte[700 * KiB]), stop: TestContext.Current.CancellationToken);
            }

            await tab.LoadAsync();
            var chunksOfC = await CountChunksAsync(tab, "c.bin");
            chunksOfC.Should().BeGreaterThan(1);
            (await CountChunksAsync(tab)).Should().Be(3 * chunksOfC);

            tab.Toolbar.DeleteCommand.CanExecute(null).Should().BeFalse("nothing is selected");
            tab.Results.Select([0, 1]);
            tab.Toolbar.DeleteCommand.CanExecute(null).Should().BeTrue();

            // "No" keeps them.
            _dialogs.Answer = _ => false;
            await tab.Toolbar.DeleteCommand.ExecuteAsync(null);
            var request = _dialogs.Requests.Should().ContainSingle().Subject;
            request.Title.Should().Be("Delete files");
            request.Message.Should().Be("Delete 2 files and their chunks from _files? This cannot be undone.");
            request.Confirm.Should().Be("Delete files");
            request.Cancel.Should().Be("Keep the files");
            tab.Files.Should().HaveCount(3);
            (await CountChunksAsync(tab)).Should().Be(3 * chunksOfC);

            // "Yes" deletes them, their rows and their chunks.
            _dialogs.Answer = _ => true;
            await tab.Toolbar.DeleteCommand.ExecuteAsync(null);

            tab.ChangeError.Should().BeNull();
            tab.Files.Select(file => file.Id.AsString).Should().Equal("c.bin");
            tab.Results.Values.Select(value => value["_id"].AsString).Should().Equal("c.bin");
            tab.Results.CountText.Should().Be("1 file · 700.0 KB");
            (await CountChunksAsync(tab, "a.bin")).Should().Be(0);
            (await CountChunksAsync(tab, "b.bin")).Should().Be(0);
            (await CountChunksAsync(tab)).Should().Be(chunksOfC, "only c's chunks are left");
            var files = await tab.Database.Worker.RunAsync(database => database.GetCollection("_files").Count());
            files.Should().Be(1);

            // One file is asked about by name.
            tab.Results.Select([0]);
            _dialogs.Answer = _ => false;
            await tab.Toolbar.DeleteCommand.ExecuteAsync(null);
            _dialogs.Requests[^1].Should().Be(new ConfirmRequest(
                "Delete file",
                "Delete c.bin and its chunks from _files? This cannot be undone.",
                "Delete file",
                "Keep the file"));
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_delete_or_edit_of_a_file_being_uploaded_is_refused_in_words()
    {
        var (shell, window) = Show();
        using var source = new GatedStream(new byte[3 * KiB]);
        Task? upload = null;
        try
        {
            var tab = await OpenTabAsync(shell, _folder.File("files.db"));
            await tab.Store.UploadAsync("a.txt", "a.txt", new MemoryStream("original"u8.ToArray()), stop: TestContext.Current.CancellationToken);
            await tab.LoadAsync();

            // A replace keeps the file's row while the new content uploads.
            upload = tab.Store.UploadAsync("a.txt", "a.txt", source, replace: true, stop: TestContext.Current.CancellationToken);
            await UiWait.UntilAsync(() => source.IsWaiting);
            tab.Results.Select([0]);

            _dialogs.Answer = _ => true;
            await tab.Toolbar.DeleteCommand.ExecuteAsync(null);

            const string Refusal = "The file with the id \"a.txt\" is being uploaded or changed. Try again when that has finished.";
            tab.ChangeError.Should().Be($"a.txt could not be deleted. {Refusal}");
            tab.Files.Should().ContainSingle();
            Dispatcher.UIThread.RunJobs();
            var view = window.GetVisualDescendants().OfType<FileStorageView>().Single();
            view.GetVisualDescendants().OfType<TextBlock>()
                .Should().Contain(text => text.Text == tab.ChangeError && text.IsEffectivelyVisible && text.Classes.Contains("error"));

            var closes = 0;
            _dialogs.Editor = async editor =>
            {
                editor.CloseRequested += (_, _) => closes++;
                editor.Text = "{ \"tag\": \"x\" }";
                await editor.SaveCommand.ExecuteAsync(null);
                editor.Error.Should().Be($"The metadata of a.txt could not be saved. {Refusal}");
                (editor.Saved is null).Should().BeTrue();
                closes.Should().Be(0, "the dialog stays open");
                editor.CancelCommand.Execute(null);
            };
            await tab.Toolbar.EditMetadataCommand.ExecuteAsync(null);
            tab.Results.Values[0].AsDocument["metadata"].Should().Be(new BsonDocument());

            source.Open();
            await upload;

            // Once the upload has finished, the delete goes through and clears the error.
            await tab.LoadAsync();
            tab.Results.Select([0]);
            await tab.Toolbar.DeleteCommand.ExecuteAsync(null);
            tab.ChangeError.Should().BeNull();
            tab.Files.Should().BeEmpty();
            (await CountChunksAsync(tab)).Should().Be(0);
        }
        finally
        {
            source.Open();
            if (upload is not null)
            {
                await upload;
            }

            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_new_transfer_or_change_clears_the_error_line_of_the_last_one()
    {
        var (shell, window) = Show();
        using var source = new GatedStream(new byte[3 * KiB]);
        Task? upload = null;
        try
        {
            var tab = await OpenTabAsync(shell, _folder.File("files.db"));
            await tab.Store.UploadAsync("a.txt", "a.txt", new MemoryStream("a"u8.ToArray()), stop: TestContext.Current.CancellationToken);
            await tab.Store.UploadAsync("b.txt", "b.txt", new MemoryStream("b"u8.ToArray()), stop: TestContext.Current.CancellationToken);
            await tab.LoadAsync();

            // A failed download, then a delete: the delete clears the download's error.
            tab.Results.Select([1]);
            _picker.Download = _ => new FailingFile();
            await tab.Toolbar.DownloadCommand.ExecuteAsync(null);
            tab.TransferError.Should().Be("b.txt could not be downloaded. The disk is full.");

            _dialogs.Answer = _ => false;
            await tab.Toolbar.DeleteCommand.ExecuteAsync(null);
            tab.TransferError.Should().BeNull();

            // A refused delete, then an upload: the upload clears the delete's error.
            upload = tab.Store.UploadAsync("a.txt", "a.txt", source, replace: true, stop: TestContext.Current.CancellationToken);
            await UiWait.UntilAsync(() => source.IsWaiting);
            tab.Results.Select([0]);
            _dialogs.Answer = _ => true;
            await tab.Toolbar.DeleteCommand.ExecuteAsync(null);
            tab.ChangeError.Should().StartWith("a.txt could not be deleted.");

            await tab.Toolbar.UploadCommand.ExecuteAsync(null);
            tab.ChangeError.Should().BeNull();
            tab.HasStatus.Should().BeFalse();

            // An edit clears both, too.
            await tab.Toolbar.DownloadCommand.ExecuteAsync(null);
            tab.TransferError.Should().NotBeNull();
            await tab.Toolbar.EditMetadataCommand.ExecuteAsync(null);
            tab.TransferError.Should().BeNull();
        }
        finally
        {
            source.Open();
            if (upload is not null)
            {
                await upload;
            }

            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [Theory]
    [InlineData("{ \"a\": 1 }", null)]
    [InlineData("  { \"a\": 1 }  \n\t ", null)]
    [InlineData("{ \"a\": 1 } trailing", MetadataEditorViewModel.TrailingMessage)]
    [InlineData("{ \"a\": 1 }{ \"b\": 2 }", MetadataEditorViewModel.TrailingMessage)]
    [InlineData("{ \"a\": 1 },", MetadataEditorViewModel.TrailingMessage)]
    [InlineData("", MetadataEditorViewModel.NotDocumentMessage)]
    [InlineData("   ", MetadataEditorViewModel.NotDocumentMessage)]
    [InlineData("[1, 2]", MetadataEditorViewModel.NotDocumentMessage)]
    [InlineData("5", MetadataEditorViewModel.NotDocumentMessage)]
    [InlineData("\"text\"", MetadataEditorViewModel.NotDocumentMessage)]
    public void Metadata_must_be_exactly_one_document(string text, string? error)
    {
        var (metadata, refusal) = MetadataEditorViewModel.Parse(text);

        refusal.Should().Be(error);
        (metadata is null).Should().Be(error is not null);
    }

    [Fact]
    public async Task Text_after_the_metadata_is_refused_and_the_dialog_stays_open()
    {
        var saves = 0;
        var closes = 0;
        var editor = new MetadataEditorViewModel("a.txt", null, _ =>
        {
            saves++;
            return Task.FromResult(true);
        });
        editor.CloseRequested += (_, _) => closes++;

        editor.Text = "{ \"a\": 1 } trailing";
        await editor.SaveCommand.ExecuteAsync(null);

        editor.Error.Should().Be(MetadataEditorViewModel.TrailingMessage);
        saves.Should().Be(0);
        closes.Should().Be(0);

        MetadataEditorViewModel.Parse("{ \"a\": ").Error.Should().StartWith("The metadata is not valid JSON.");
    }

    [AvaloniaFact]
    public async Task A_read_only_database_disables_edit_and_delete()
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
            tab.Results.Select([0]);
            Dispatcher.UIThread.RunJobs();

            tab.Results.IsReadOnly.Should().BeTrue();
            tab.Results.RequestEdit(tab.Results.Rows[0], "metadata").Should().BeFalse();
            tab.Toolbar.EditMetadataCommand.CanExecute(null).Should().BeFalse();
            tab.Toolbar.DeleteCommand.CanExecute(null).Should().BeFalse();
            var buttons = window.GetVisualDescendants().OfType<Button>().ToList();
            buttons.Single(button => Equals(button.Content, FileStorageToolbar.EditMetadataHeader)).IsEffectivelyEnabled.Should().BeFalse();
            buttons.Single(button => Equals(button.Content, FileStorageToolbar.DeleteHeader)).IsEffectivelyEnabled.Should().BeFalse();

            await tab.Toolbar.DeleteCommand.ExecuteAsync(null);
            await tab.Toolbar.EditMetadataCommand.ExecuteAsync(null);
            _dialogs.Requests.Should().BeEmpty();
            _dialogs.Editors.Should().BeEmpty();
            tab.Files.Should().ContainSingle();

            // The preview still reads.
            await UiWait.UntilAsync(() => tab.Preview.IsText);
            tab.Preview.Text.Should().Be("hello");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [Fact]
    public async Task Progress_needs_a_synchronization_context()
    {
        var error = await Task.Run(() => Record.Exception(() => { _ = new CoalescingProgress<int>(_ => { }); }));

        error.Should().BeOfType<InvalidOperationException>();
    }

    private static Task<int> CountChunksAsync(FileStorageViewModel tab, string? id = null) =>
        tab.Database.Worker.RunAsync(database =>
        {
            var chunks = database.GetCollection("_chunks");
            return id is null ? chunks.Count() : chunks.Count("_id.f = @0", id);
        });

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

    /// <summary>Answers each question with <see cref="Answer"/>, runs each editor through <see cref="Editor"/>, and records both.</summary>
    private sealed class FakeDialogs : IFileStorageDialogs
    {
        public List<ConfirmRequest> Requests { get; } = [];

        public List<MetadataEditorViewModel> Editors { get; } = [];

        public Func<ConfirmRequest, bool> Answer { get; set; } = _ => false;

        public Func<MetadataEditorViewModel, Task> Editor { get; set; } = _ => Task.CompletedTask;

        public Task ShowOpenAsync(OpenFileStorageViewModel viewModel) => Task.CompletedTask;

        public Task<bool> ConfirmAsync(ConfirmRequest request)
        {
            Requests.Add(request);
            return Task.FromResult(Answer(request));
        }

        public async Task ShowMetadataEditorAsync(MetadataEditorViewModel viewModel)
        {
            Editors.Add(viewModel);
            await Editor(viewModel);
        }
    }

    /// <summary>Picks no uploads, and the download target from <see cref="Download"/>.</summary>
    private sealed class FakePicker : ITransferPicker
    {
        public Func<string, ITransferFile?> Download { get; set; } = _ => null;

        public Task<IReadOnlyList<ITransferFile>> PickUploadsAsync() => Task.FromResult<IReadOnlyList<ITransferFile>>([]);

        public Task<ITransferFile?> PickDownloadAsync(string suggestedName) => Task.FromResult(Download(suggestedName));
    }

    /// <summary>A download target that cannot be written.</summary>
    private sealed class FailingFile : ITransferFile
    {
        public string Name => "full.bin";

        public string? LocalPath => null;

        public Task<Stream> OpenReadAsync() => throw new NotSupportedException();

        public Task<Stream> OpenWriteAsync() => Task.FromException<Stream>(new IOException("The disk is full."));

        public Task DeleteAsync() => Task.CompletedTask;
    }

    /// <summary>A seekable source whose first read waits until <see cref="Open"/>, so a test can act during an upload.</summary>
    private sealed class GatedStream(byte[] content) : MemoryStream(content, writable: false)
    {
        private readonly ManualResetEventSlim _gate = new();
        private volatile bool _isWaiting;

        public bool IsWaiting => _isWaiting;

        public void Open() => _gate.Set();

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (!_gate.IsSet)
            {
                _isWaiting = true;
                _gate.Wait(TimeSpan.FromSeconds(30));
                _isWaiting = false;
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
