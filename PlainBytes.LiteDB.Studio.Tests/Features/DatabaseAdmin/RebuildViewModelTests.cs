using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.DatabaseAdmin;

/// <summary>The rebuild dialog's choices, checks and results, against real temporary files.</summary>
public sealed class RebuildViewModelTests : IAsyncLifetime
{
    private readonly TempFolder _folder = new();
    private readonly List<RebuildRequest> _requests = [];
    private DatabaseService? _service;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        if (_service is not null)
        {
            await _service.DisposeAsync();
        }

        _folder.Dispose();
    }

    [AvaloniaFact]
    public async Task It_starts_by_keeping_everything_with_an_error_report_and_names_the_backup()
    {
        var dialog = await LoadedAsync();

        dialog.IsKeepPassword.Should().BeTrue();
        dialog.KeepCollation.Should().BeTrue();
        dialog.ChangeCollation.Should().BeFalse();
        dialog.IncludeErrorReport.Should().BeTrue();
        dialog.Filename.Should().Be("data.db");
        dialog.CurrentCollation.Should().NotBeNullOrEmpty();
        dialog.KeepCollationText.Should().Be($"Keep the current collation, {dialog.CurrentCollation}");
        dialog.BackupFilename.Should().Be(_folder.File("data-backup.db"));
        dialog.BackupText.Should().Be("The current file is kept as data-backup.db, next to the database.");
        dialog.HasError.Should().BeFalse();
        dialog.Check().Should().BeNull();
        dialog.BuildRequest().Should().Be(RebuildRequest.Keep);
    }

    [AvaloniaTheory]
    [InlineData(null, false, "Keep it without a password")]
    [InlineData("secret", true, "Keep the current password")]
    public async Task Removing_a_password_is_offered_only_when_the_file_has_one(string? password, bool offered, string keepText)
    {
        var dialog = await LoadedAsync(password);

        dialog.HasPassword.Should().Be(offered);
        dialog.KeepPasswordText.Should().Be(keepText);
    }

    [AvaloniaTheory]
    [InlineData("", "", RebuildViewModel.EmptyPasswordMessage)]
    [InlineData("new", "", RebuildViewModel.PasswordMismatchMessage)]
    [InlineData("new", "New", RebuildViewModel.PasswordMismatchMessage)]
    public async Task A_new_password_must_be_typed_twice(string password, string confirm, string message)
    {
        var dialog = await LoadedAsync();
        dialog.IsChangePassword = true;
        dialog.NewPassword = password;
        dialog.ConfirmPassword = confirm;

        await dialog.RebuildCommand.ExecuteAsync(null);

        dialog.Error.Should().Be(message);
        dialog.IsDone.Should().BeFalse();
        _requests.Should().BeEmpty();
    }

    [AvaloniaTheory]
    [InlineData("", RebuildViewModel.EmptyCultureMessage)]
    [InlineData("xx-Nowhere", "'xx-Nowhere' is not a culture LiteDB knows. Choose one from the list.")]
    public async Task A_new_collation_needs_a_known_culture(string culture, string message)
    {
        var dialog = await LoadedAsync();
        dialog.ChangeCollation = true;
        dialog.CollationCulture = culture;

        await dialog.RebuildCommand.ExecuteAsync(null);

        dialog.Error.Should().Be(message);
        _requests.Should().BeEmpty();
    }

    [AvaloniaFact]
    public async Task The_choices_make_the_request()
    {
        var dialog = await LoadedAsync("old");

        dialog.IsChangePassword = true;
        dialog.NewPassword = dialog.ConfirmPassword = "new";
        dialog.BuildRequest().Should().Be(RebuildRequest.WithPassword("new"));

        dialog.IsRemovePassword = true;
        dialog.BuildRequest().Should().Be(RebuildRequest.WithoutPassword());

        dialog.IsKeepPassword = true;
        dialog.ChangeCollation = true;
        dialog.CollationCulture = " pt-BR ";
        dialog.IncludeErrorReport = false;
        dialog.BuildRequest().Should().Be(new RebuildRequest { Collation = "pt-BR/IgnoreCase", IncludeErrorReport = false });

        dialog.Ordinal = true;
        dialog.CanSetCultureCompareOptions.Should().BeFalse();
        dialog.BuildRequest().Collation.Should().Be("pt-BR/OrdinalIgnoreCase");

        dialog.Ordinal = false;
        dialog.IgnoreCase = false;
        dialog.IgnoreNonSpace = true;
        dialog.BuildRequest().Collation.Should().Be("pt-BR/IgnoreNonSpace");

        dialog.KeepCollation = true;
        dialog.BuildRequest().Collation.Should().BeNull();
    }

    [AvaloniaFact]
    public async Task A_refusal_that_changed_nothing_shows_and_can_be_tried_again()
    {
        var dialog = await LoadedAsync(rebuild: _ => Task.FromResult(
            new RebuildResult(RebuildOutcome.RefusedByCloseGuard, DatabaseRebuilder.CloseRefusedMessage)));

        await dialog.RebuildCommand.ExecuteAsync(null);

        dialog.Error.Should().Be(DatabaseRebuilder.CloseRefusedMessage);
        dialog.IsDone.Should().BeFalse();
        dialog.IsBusy.Should().BeFalse();
        dialog.RebuildCommand.CanExecute(null).Should().BeTrue();
        dialog.CloseText.Should().Be("Cancel");
    }

    [AvaloniaFact]
    public async Task A_failure_that_closed_the_database_shows_and_only_closes()
    {
        var message = "The rebuild failed. The disk is full. The database could not be opened again.";
        var dialog = await LoadedAsync(rebuild: _ => Task.FromResult(new RebuildResult(RebuildOutcome.FailedAndClosed, message)));

        await dialog.RebuildCommand.ExecuteAsync(null);

        dialog.Error.Should().Be(message);
        dialog.HasResultText.Should().BeFalse();
        dialog.IsDone.Should().BeTrue();
        dialog.RebuildCommand.CanExecute(null).Should().BeFalse();
        dialog.CloseCommand.CanExecute(null).Should().BeTrue();
        dialog.CloseText.Should().Be("Close");
    }

    [AvaloniaFact]
    public async Task An_exception_from_the_rebuild_shows_in_words()
    {
        var dialog = await LoadedAsync(rebuild: _ => throw new ArgumentException("The collation 'x' is not valid."));

        await dialog.RebuildCommand.ExecuteAsync(null);

        dialog.Error.Should().Be("The rebuild failed. The collation 'x' is not valid.");
        dialog.IsBusy.Should().BeFalse();
        dialog.IsDone.Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task It_is_busy_while_the_rebuild_runs_and_cannot_close()
    {
        var running = new TaskCompletionSource<RebuildResult>();
        var dialog = await LoadedAsync(rebuild: _ => running.Task);

        var rebuild = dialog.RebuildCommand.ExecuteAsync(null);

        dialog.IsBusy.Should().BeTrue();
        dialog.CanEdit.Should().BeFalse();
        dialog.RebuildCommand.CanExecute(null).Should().BeFalse();
        dialog.CloseCommand.CanExecute(null).Should().BeFalse();

        running.SetResult(new RebuildResult(RebuildOutcome.Rebuilt, BackupFilename: _folder.File("data-backup.db"), SavedBytes: 2048));
        await rebuild;

        dialog.IsBusy.Should().BeFalse();
        dialog.IsDone.Should().BeTrue();
        dialog.ResultText.Should().Be("The database was rebuilt. It is 2.0 KB smaller.");
        dialog.BackupText.Should().Be("The old file is kept as data-backup.db, next to the database.");
        dialog.CloseCommand.CanExecute(null).Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task A_password_change_through_the_dialog_replaces_the_password()
    {
        var file = _folder.CreateDatabase("data.db", "old", "people");
        var recent = new RecentFilesStore(_folder.File("recent-files.json"));
        var dialogs = new FakeAdminDialogs(async dialog =>
        {
            await dialog.LoadAsync();
            dialog.IsChangePassword = true;
            dialog.NewPassword = "new";
            dialog.ConfirmPassword = "new";
            await dialog.RebuildCommand.ExecuteAsync(null);
            dialog.CloseCommand.Execute(null);
        });
        var feature = new DatabaseAdminFeature(dialogs, recent);
        var shell = new MainWindowViewModel([new WorkspaceFeature(), feature]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file) { Password = "old" });
            Dispatcher.UIThread.RunJobs();
            var node = shell.Workspace.Databases.Should().ContainSingle().Subject.Node;
            var item = shell.GetSidebarContext(node).Should().ContainSingle(item => item.Header == DatabaseAdminFeature.RebuildHeader).Subject;

            await item.Command.Should().BeAssignableTo<CommunityToolkit.Mvvm.Input.IAsyncRelayCommand>().Which.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            var dialog = dialogs.Shown.Should().ContainSingle().Subject;
            dialog.Result!.Outcome.Should().Be(RebuildOutcome.Rebuilt);
            dialog.IsDone.Should().BeTrue();
            dialog.HasError.Should().BeFalse();
            dialog.ResultText.Should().StartWith("The database was rebuilt.");
            dialog.BackupText.Should().Be("The old file is kept as data-backup.db, next to the database.");
            dialog.NewPassword.Should().BeNull();
            shell.ErrorBanner.IsVisible.Should().BeFalse();
            shell.Workspace.Find(file)!.Database.Options.Password.Should().Be("new");
            File.ReadAllText(recent.Path).Should().NotContain("new\"");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        OpensWith(file, "old").Should().BeFalse();
        OpensWith(file, "new").Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task The_menu_item_is_on_database_nodes_and_disabled_when_read_only()
    {
        var file = _folder.CreateDatabase("data.db", null, "people");
        var dialogs = new FakeAdminDialogs(_ => Task.CompletedTask);
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new DatabaseAdminFeature(dialogs, null)]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file) { ReadOnly = true });
            Dispatcher.UIThread.RunJobs();
            var database = shell.Workspace.Databases.Should().ContainSingle().Subject;
            var readOnly = shell.GetSidebarContext(database.Node).Single(item => item.Header == DatabaseAdminFeature.RebuildHeader);
            readOnly.Command!.CanExecute(null).Should().BeFalse();

            var collection = new SidebarNode(SidebarNodeKind.Collection, database.Database, "people");
            shell.GetSidebarContext(collection).Should().NotContain(item => item.Header == DatabaseAdminFeature.RebuildHeader);

            await shell.CloseDatabaseAsync(database.Database);
            await shell.OpenAsync(new ConnectionOptions(file));
            Dispatcher.UIThread.RunJobs();
            var writable = shell.Workspace.Databases.Should().ContainSingle().Subject;
            var item = shell.GetSidebarContext(writable.Node).Single(item => item.Header == DatabaseAdminFeature.RebuildHeader);
            item.Command!.CanExecute(null).Should().BeTrue();

            await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)item.Command).ExecuteAsync(null);
            dialogs.Shown.Should().ContainSingle().Which.Filename.Should().Be("data.db");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    private async Task<RebuildViewModel> LoadedAsync(string? password = null, Func<RebuildRequest, Task<RebuildResult>>? rebuild = null)
    {
        if (_service is null)
        {
            var file = _folder.CreateDatabase("data.db", password, "people");
            _service = new DatabaseService(new ConnectionOptions(file) { Password = password });
            await _service.OpenAsync();
        }

        var dialog = new RebuildViewModel(_service, request =>
        {
            _requests.Add(request);
            return rebuild?.Invoke(request) ?? Task.FromResult(new RebuildResult(RebuildOutcome.Rebuilt));
        });
        await dialog.LoadAsync();
        return dialog;
    }

    private static bool OpensWith(string file, string? password)
    {
        try
        {
            using var database = new LiteDatabase(new ConnectionString { Filename = file, Password = password });
            return database.GetCollection("people").Count() == 1;
        }
        catch (LiteException)
        {
            return false;
        }
    }
}

/// <summary>Records the dialogs it is asked to show and runs <paramref name="show"/> in place of the user.</summary>
internal sealed class FakeAdminDialogs(Func<RebuildViewModel, Task> show) : IDatabaseAdminDialogs
{
    public List<RebuildViewModel> Shown { get; } = [];

    public Task RebuildAsync(RebuildViewModel dialog)
    {
        Shown.Add(dialog);
        return show(dialog);
    }
}
