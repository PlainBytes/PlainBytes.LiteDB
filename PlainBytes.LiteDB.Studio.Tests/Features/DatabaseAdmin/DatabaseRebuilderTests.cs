using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;
using PlainBytes.LiteDB.Studio.Features.OpenDatabase;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.DatabaseAdmin;

/// <summary>Rebuilding real temporary files through a headless main window.</summary>
public sealed class DatabaseRebuilderTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task Adding_a_password_encrypts_the_file()
    {
        var file = CreateDatabase();

        var result = await RebuildAndCloseAsync(new ConnectionOptions(file), RebuildRequest.WithPassword("secret"));

        result.Outcome.Should().Be(RebuildOutcome.Rebuilt);
        OpensWith(file, null).Should().BeFalse();
        OpensWith(file, "secret").Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task Changing_the_password_replaces_it()
    {
        var file = CreateDatabase("old");

        var result = await RebuildAndCloseAsync(new ConnectionOptions(file) { Password = "old" }, RebuildRequest.WithPassword("new"));

        result.Outcome.Should().Be(RebuildOutcome.Rebuilt);
        OpensWith(file, "old").Should().BeFalse();
        OpensWith(file, "new").Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task Removing_the_password_decrypts_the_file()
    {
        var file = CreateDatabase("old");

        var result = await RebuildAndCloseAsync(new ConnectionOptions(file) { Password = "old" }, RebuildRequest.WithoutPassword());

        result.Outcome.Should().Be(RebuildOutcome.Rebuilt);
        OpensWith(file, "old").Should().BeFalse();
        OpensWith(file, null).Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task Keeping_the_password_keeps_the_file_encrypted()
    {
        var file = CreateDatabase("old");

        var result = await RebuildAndCloseAsync(new ConnectionOptions(file) { Password = "old" }, RebuildRequest.Keep);

        result.Outcome.Should().Be(RebuildOutcome.Rebuilt);
        result.SavedBytes.Should().NotBeNull();
        OpensWith(file, null).Should().BeFalse();
        OpensWith(file, "old").Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task A_collation_change_shows_in_the_collation_pragma()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file));

            var result = await new DatabaseRebuilder(shell).RebuildAsync(database, new RebuildRequest { Collation = "pt-BR/IgnoreCase" });

            result.Outcome.Should().Be(RebuildOutcome.Rebuilt);
            var reopened = Reopened(shell, file);
            (await reopened.Worker.RunAsync(db => db.Pragma("COLLATION").AsString)).Should().Be("pt-BR/IgnoreCase");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Data_and_user_version_survive_and_a_backup_is_kept()
    {
        var file = CreateDatabase("old");
        var (shell, window) = Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file) { Password = "old" });

            var result = await new DatabaseRebuilder(shell).RebuildAsync(database, RebuildRequest.WithPassword("new"));

            result.Outcome.Should().Be(RebuildOutcome.Rebuilt);
            result.Message.Should().BeNull();
            result.BackupFilename.Should().Be(_folder.File("data-backup.db"));
            File.Exists(result.BackupFilename).Should().BeTrue();
            result.SavedBytes.Should().Be(new FileInfo(result.BackupFilename!).Length - new FileInfo(file).Length);
            result.TempFilename.Should().BeNull();

            var reopened = Reopened(shell, file);
            (await reopened.Worker.RunAsync(db => db.UserVersion)).Should().Be(7);
            (await reopened.Worker.RunAsync(db => db.GetCollection("people").Count())).Should().Be(3);
            (await reopened.Worker.RunAsync(db => db.GetCollection("people").FindById(2)["name"].AsString)).Should().Be("Bea");
            (await reopened.Worker.RunAsync(db => db.GetCollection("$indexes").Count("$.collection = 'people' AND $.name = 'name'") == 1)).Should().BeTrue();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_document_that_refuses_to_close_cancels_the_rebuild()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file));
            shell.OpenDocument(new RefusingDocument(database));
            var length = new FileInfo(file).Length;
            var written = File.GetLastWriteTimeUtc(file);

            var result = await new DatabaseRebuilder(shell).RebuildAsync(database, RebuildRequest.WithPassword("secret"));

            result.Outcome.Should().Be(RebuildOutcome.RefusedByCloseGuard);
            result.Message.Should().Be(DatabaseRebuilder.CloseRefusedMessage);
            database.IsOpen.Should().BeTrue();
            shell.Workspace.Find(database).Should().NotBeNull();
            new FileInfo(file).Length.Should().Be(length);
            File.GetLastWriteTimeUtc(file).Should().Be(written);
            File.Exists(_folder.File("data-backup.db")).Should().BeFalse();
            (await database.Worker.RunAsync(db => db.GetCollection("people").Count())).Should().Be(3);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        OpensWith(file, null).Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task A_read_only_database_is_refused()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file) { ReadOnly = true });

            var result = await new DatabaseRebuilder(shell).RebuildAsync(database, RebuildRequest.WithPassword("secret"));

            result.Outcome.Should().Be(RebuildOutcome.ReadOnlyRefused);
            result.Message.Should().Be(DatabaseRebuilder.ReadOnlyMessage);
            database.IsOpen.Should().BeTrue();
            shell.Workspace.Find(database).Should().NotBeNull();
            File.Exists(_folder.File("data-backup.db")).Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        OpensWith(file, null).Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task The_reopened_database_appears_in_the_sidebar()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file));

            await new DatabaseRebuilder(shell).RebuildAsync(database, RebuildRequest.WithPassword("secret"));
            Dispatcher.UIThread.RunJobs();

            var node = shell.Workspace.Databases.Should().ContainSingle().Subject;
            node.Database.Should().NotBeSameAs(database);
            node.Database.IsOpen.Should().BeTrue();
            node.Database.Options.Password.Should().Be("secret");
            node.Database.Options.Collation.Should().BeNull();
            node.Collections.Items.Select(item => item.Name).Should().Contain("people");
            shell.SelectedNode.Should().BeSameAs(node.Node);
            database.IsOpen.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task No_password_is_stored_in_the_recent_files()
    {
        var file = CreateDatabase("old");
        var recent = new RecentFilesStore(_folder.File("recent-files.json"));
        var (shell, window) = Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file) { Password = "old" });

            var result = await new DatabaseRebuilder(shell, recent).RebuildAsync(database, RebuildRequest.WithPassword("brand-new"));

            result.Outcome.Should().Be(RebuildOutcome.Rebuilt);
            var entry = recent.Load().Should().ContainSingle().Subject;
            entry.Filename.Should().Be(FilePaths.Normalize(file));
            entry.Password.Should().BeNull();
            var json = File.ReadAllText(recent.Path);
            json.Should().NotContain("brand-new").And.NotContain("Password");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_shared_connection_is_rebuilt_and_reopened_shared()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file) { Connection = ConnectionType.Shared });

            var result = await new DatabaseRebuilder(shell).RebuildAsync(database, RebuildRequest.WithPassword("secret"));

            result.Outcome.Should().Be(RebuildOutcome.Rebuilt);
            var reopened = Reopened(shell, file);
            reopened.Options.Connection.Should().Be(ConnectionType.Shared);
            (await reopened.Worker.RunAsync(db => db.UserVersion)).Should().Be(7);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        OpensWith(file, null).Should().BeFalse();
        OpensWith(file, "secret").Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task A_document_that_throws_while_it_closes_does_not_stop_the_rebuild()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file));
            shell.OpenDocument(new ThrowingDisposeDocument(database));

            var result = await new DatabaseRebuilder(shell).RebuildAsync(database, RebuildRequest.WithPassword("secret"));

            result.Outcome.Should().Be(RebuildOutcome.Rebuilt);
            Reopened(shell, file).IsOpen.Should().BeTrue();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_close_guard_that_throws_cancels_the_rebuild_and_keeps_the_database_open()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file));
            shell.OpenDocument(new ThrowingGuardDocument(database));

            var result = await new DatabaseRebuilder(shell).RebuildAsync(database, RebuildRequest.WithPassword("secret"));

            result.Outcome.Should().Be(RebuildOutcome.RefusedByCloseGuard);
            result.Message.Should().StartWith(DatabaseRebuilder.CloseRefusedMessage).And.Contain("The guard failed.");
            database.IsOpen.Should().BeTrue();
            shell.Workspace.Find(database).Should().NotBeNull();
            File.Exists(_folder.File("data-backup.db")).Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_rebuilt_file_that_opens_only_with_the_old_options_says_it_was_rebuilt()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file));
            var opener = new RefuseFirstOpener(shell);
            var rebuilder = new DatabaseRebuilder(shell, opener, path => shell.Workspace.Find(path)?.Database);

            var result = await rebuilder.RebuildAsync(database, new RebuildRequest { Collation = "pt-BR/IgnoreCase" });

            result.Outcome.Should().Be(RebuildOutcome.RebuiltReopenedWithOldOptions);
            result.Message.Should().StartWith(DatabaseRebuilder.RebuiltWithOldOptionsMessage)
                .And.Contain(RefuseFirstOpener.Refusal)
                .And.NotContain(DatabaseRebuilder.FailedMessage);
            result.BackupFilename.Should().Be(_folder.File("data-backup.db"));
            result.SavedBytes.Should().NotBeNull();
            opener.Opened.Select(options => options.Collation).Should().Equal("pt-BR/IgnoreCase", null);

            var reopened = Reopened(shell, file);
            reopened.Options.Collation.Should().BeNull();
            (await reopened.Worker.RunAsync(db => db.Pragma("COLLATION").AsString)).Should().Be("pt-BR/IgnoreCase");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_reopen_that_does_not_open_the_database_is_reported()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file));
            var rebuilder = new DatabaseRebuilder(shell, new SilentOpener(), path => shell.Workspace.Find(path)?.Database);

            var result = await rebuilder.RebuildAsync(database, RebuildRequest.Keep);

            result.Outcome.Should().Be(RebuildOutcome.FailedAndClosed);
            result.Message.Should().Contain(DatabaseRebuilder.NotReopenedMessage);
            shell.Workspace.Databases.Should().BeEmpty();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [Theory]
    // Swapped: the rebuilt file is the data file.
    [InlineData("D B", "Rebuilt:")]
    [InlineData("D B LB", "Rebuilt:")]
    // A file is at the data path and the rebuilt file is still there: trust neither.
    [InlineData("D B T", "")]
    // The last rename failed: finish it, or else put the old file and its log back.
    [InlineData("B T", "Rebuilt:T>D|Unchanged:B>D")]
    [InlineData("B T LB", "Rebuilt:T>D|Unchanged:LB>L,B>D")]
    [InlineData("B", "Unchanged:B>D")]
    [InlineData("B LB", "Unchanged:LB>L,B>D")]
    // A log next to its backup belongs to neither file: whichever took the data path would open with it.
    [InlineData("B T LB L", "")]
    [InlineData("B LB L", "")]
    // A log at the data file's log path without its backup is a stray: whichever file took the
    // data path would open with it, so trust nothing.
    [InlineData("B T L", "")]
    [InlineData("B L", "")]
    // The data file never moved; its log may have.
    [InlineData("D", "Unchanged:")]
    [InlineData("D T", "Unchanged:")]
    [InlineData("D L", "Unchanged:")]
    [InlineData("D LB", "Unchanged:LB>L")]
    [InlineData("D T LB", "Unchanged:LB>L")]
    [InlineData("D LB L", "")]
    // The data file is gone with no backup.
    [InlineData("", "")]
    [InlineData("T", "")]
    [InlineData("T LB", "")]
    public void The_planner_never_opens_a_partial_state(string existing, string expected)
    {
        var files = new RebuildFiles("D", "L", "B", "LB", "T");
        var present = existing.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);

        var plan = RebuildFilePlanner.Plan(files, present.Contains);

        plan[^1].Should().Be(new RebuildFileRepair(RebuildFileState.Lost, []));
        var described = string.Join("|", plan.SkipLast(1).Select(repair =>
            $"{repair.State}:{string.Join(",", repair.Moves.Select(move => $"{move.From}>{move.To}"))}"));
        described.Should().Be(expected);
    }

    [Fact]
    public void Settling_finishes_a_swap_whose_last_rename_failed()
    {
        var files = RebuildFiles.Predict(_folder.File("data.db"));
        File.WriteAllText(files.Backup, "old");
        File.WriteAllText(files.LogBackup, "old log");
        File.WriteAllText(files.Temp, "rebuilt");

        var settled = RebuildFilePlanner.Settle(files);

        settled.State.Should().Be(RebuildFileState.Rebuilt);
        File.ReadAllText(files.Data).Should().Be("rebuilt");
        File.Exists(files.Temp).Should().BeFalse();
        File.ReadAllText(files.Backup).Should().Be("old");
        File.ReadAllText(files.LogBackup).Should().Be("old log");
    }

    [Fact]
    public void Settling_puts_the_old_file_and_log_back_when_the_swap_cannot_finish()
    {
        var files = RebuildFiles.Predict(_folder.File("data.db"));
        File.WriteAllText(files.Backup, "old");
        File.WriteAllText(files.LogBackup, "old log");
        Directory.CreateDirectory(files.Temp); // Can't be renamed to a file.

        var settled = RebuildFilePlanner.Settle(files);

        settled.State.Should().Be(RebuildFileState.Unchanged);
        settled.Error.Should().NotBeNull();
        File.ReadAllText(files.Data).Should().Be("old");
        File.ReadAllText(files.Log).Should().Be("old log");
        File.Exists(files.Backup).Should().BeFalse();
        File.Exists(files.LogBackup).Should().BeFalse();
    }

    [Fact]
    public void Settling_puts_a_moved_log_back_when_the_data_file_did_not_move()
    {
        var files = RebuildFiles.Predict(_folder.File("data.db"));
        File.WriteAllText(files.Data, "old");
        File.WriteAllText(files.LogBackup, "old log");

        var settled = RebuildFilePlanner.Settle(files);

        settled.State.Should().Be(RebuildFileState.Unchanged);
        File.ReadAllText(files.Log).Should().Be("old log");
        File.Exists(files.LogBackup).Should().BeFalse();
    }

    [Fact]
    public void Settling_gives_up_when_no_rename_works_and_names_the_files()
    {
        var files = RebuildFiles.Predict(_folder.File("data.db"));
        Directory.CreateDirectory(files.Backup);
        Directory.CreateDirectory(files.Temp);

        var settled = RebuildFilePlanner.Settle(files);

        settled.State.Should().Be(RebuildFileState.Lost);
        File.Exists(files.Data).Should().BeFalse();
        files.Describe().Should().Contain(files.Backup).And.Contain(files.Temp);
    }

    [Fact]
    public void A_leftover_log_of_the_rebuilt_file_is_reported_and_named()
    {
        var files = RebuildFiles.Predict(_folder.File("data.db"));
        File.WriteAllText(files.Backup, "old");
        File.WriteAllText(files.TempLog, "log");

        var leftovers = RebuildLeftovers.Find(files);
        var result = leftovers.Result(RebuildOutcome.FailedAndClosed, "Lost.");

        files.TempLog.Should().Be(_folder.File("data-temp-log.db"));
        leftovers.Should().Be(new RebuildLeftovers(files.Backup, null, null, files.TempLog));
        result.TempLogFilename.Should().Be(files.TempLog);
        result.BackupFilename.Should().Be(files.Backup);
        files.Describe().Should().Contain($"the log of the rebuilt file: {files.TempLog}");
    }

    [Fact]
    public void The_predicted_names_skip_files_that_exist()
    {
        File.WriteAllText(_folder.File("data-backup.db"), "");
        File.WriteAllText(_folder.File("data-temp.db"), "");

        var files = RebuildFiles.Predict(_folder.File("data.db"));

        files.Backup.Should().Be(_folder.File("data-backup-1.db"));
        files.Temp.Should().Be(_folder.File("data-temp-1.db"));
        files.Log.Should().Be(_folder.File("data-log.db"));
        files.LogBackup.Should().Be(_folder.File("data-log-backup.db"));
    }

    /// <summary>Opens the file in a shell, rebuilds it, and shuts the shell down so the file can be checked.</summary>
    private static async Task<RebuildResult> RebuildAndCloseAsync(ConnectionOptions options, RebuildRequest request)
    {
        var (shell, window) = Show();
        try
        {
            var database = await OpenAsync(shell, options);
            var result = await new DatabaseRebuilder(shell).RebuildAsync(database, request);
            shell.ErrorBanner.IsVisible.Should().BeFalse();
            return result;
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    private static (MainWindowViewModel Shell, MainWindow Window) Show()
    {
        var shell = new MainWindowViewModel([new WorkspaceFeature()]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        return (shell, window);
    }

    private static async Task<DatabaseService> OpenAsync(MainWindowViewModel shell, ConnectionOptions options)
    {
        await shell.OpenAsync(options);
        Dispatcher.UIThread.RunJobs();
        return shell.Workspace.Databases[^1].Database;
    }

    private static DatabaseService Reopened(MainWindowViewModel shell, string file) =>
        shell.Workspace.Find(file)?.Database ?? throw new InvalidOperationException("The database did not open again.");

    private static bool OpensWith(string file, string? password)
    {
        try
        {
            using var database = new LiteDatabase(new ConnectionString { Filename = file, Password = password });
            return database.GetCollection("people").Count() == 3;
        }
        catch (LiteException)
        {
            return false;
        }
    }

    private string CreateDatabase(string? password = null)
    {
        var file = _folder.File("data.db");
        using var database = new LiteDatabase(new ConnectionString { Filename = file, Password = password });
        var people = database.GetCollection("people");
        people.Insert(new BsonDocument { ["_id"] = 1, ["name"] = "Ann" });
        people.Insert(new BsonDocument { ["_id"] = 2, ["name"] = "Bea" });
        people.Insert(new BsonDocument { ["_id"] = 3, ["name"] = "Cid" });
        people.EnsureIndex("name", "$.name");
        database.UserVersion = 7;
        return file;
    }

    private sealed class ThrowingDisposeDocument(DatabaseService database) : IDocument, IDatabaseDocument, IDisposable
    {
        public string Title => "Throws when disposed";

        public DatabaseService Database { get; } = database;

        public void Dispose() => throw new InvalidOperationException("The dispose failed.");
    }

    private sealed class ThrowingGuardDocument(DatabaseService database) : IDocument, IDatabaseDocument, ICloseGuard
    {
        private bool _thrown;

        public string Title => "Throws when asked to close";

        public DatabaseService Database { get; } = database;

        public Task<bool> CanCloseAsync()
        {
            if (_thrown)
            {
                return Task.FromResult(true);
            }

            _thrown = true;
            throw new InvalidOperationException("The guard failed.");
        }
    }

    /// <summary>Refuses the first open, then opens through the shell.</summary>
    private sealed class RefuseFirstOpener(MainWindowViewModel shell) : IDatabaseOpener
    {
        public const string Refusal = "The new settings were refused.";

        public List<ConnectionOptions> Opened { get; } = [];

        public Task OpenAsync(ConnectionOptions options)
        {
            Opened.Add(options);
            return Opened.Count == 1
                ? Task.FromException(new DatabaseOpenException(options.Filename, DatabaseOpenError.InvalidOption, Refusal))
                : shell.OpenAsync(options);
        }
    }

    private sealed class SilentOpener : IDatabaseOpener
    {
        public Task OpenAsync(ConnectionOptions options) => Task.CompletedTask;
    }

    private sealed class RefusingDocument(DatabaseService database) : IDocument, IDatabaseDocument, ICloseGuard
    {
        public string Title => "Refuses to close";

        public DatabaseService Database { get; } = database;

        public Task<bool> CanCloseAsync() => Task.FromResult(false);
    }
}
