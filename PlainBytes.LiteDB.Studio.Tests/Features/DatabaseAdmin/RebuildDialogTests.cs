using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.DatabaseAdmin;

/// <summary>The rebuild dialog in a headless window, over a real temporary database.</summary>
public sealed class RebuildDialogTests : IAsyncLifetime
{
    private readonly TempFolder _folder = new();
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
    public async Task It_shows_the_choices_with_the_error_report_on_and_names_the_backup()
    {
        var (dialog, _) = await ShowAsync();
        try
        {
            dialog.Title.Should().Be("Rebuild database");
            Find<TextBlock>(dialog, "FilenameText").Text.Should().Be("data.db");
            Find<RadioButton>(dialog, "KeepPasswordRadio").IsChecked.Should().BeTrue();
            Find<RadioButton>(dialog, "KeepPasswordRadio").Content.Should().Be("Keep it without a password");
            Find<RadioButton>(dialog, "RemovePasswordRadio").IsVisible.Should().BeFalse();
            Find<StackPanel>(dialog, "NewPasswordFields").IsVisible.Should().BeFalse();
            Find<RadioButton>(dialog, "KeepCollationRadio").IsChecked.Should().BeTrue();
            Find<StackPanel>(dialog, "CollationFields").IsVisible.Should().BeFalse();
            Find<CheckBox>(dialog, "ErrorReportCheck").Content.Should().Be("Include an error report");
            Find<CheckBox>(dialog, "ErrorReportCheck").IsChecked.Should().BeTrue();
            Find<TextBlock>(dialog, "BackupText").IsEffectivelyVisible.Should().BeTrue();
            Find<TextBlock>(dialog, "BackupText").Text.Should().Be("The current file is kept as data-backup.db, next to the database.");
            Find<Button>(dialog, "RebuildButton").Content.Should().Be("Rebuild database");
            Find<Button>(dialog, "RebuildButton").Classes.Should().Contain("primary");
            Find<Button>(dialog, "CancelButton").Content.Should().Be("Cancel");
            Find<TextBlock>(dialog, "ErrorText").IsVisible.Should().BeFalse();
            Find<TextBlock>(dialog, "BusyText").IsVisible.Should().BeFalse();
            dialog.GetVisualDescendants().OfType<Border>().Should().Contain(border => border.Classes.Contains("dialog"));
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task A_file_with_a_password_offers_to_remove_it()
    {
        var (dialog, viewModel) = await ShowAsync("secret");
        try
        {
            Find<RadioButton>(dialog, "KeepPasswordRadio").Content.Should().Be("Keep the current password");
            var remove = Find<RadioButton>(dialog, "RemovePasswordRadio");
            remove.IsVisible.Should().BeTrue();

            remove.IsChecked = true;
            Dispatcher.UIThread.RunJobs();

            viewModel.PasswordChoice.Should().Be(RebuildPasswordChoice.Remove);
            viewModel.BuildRequest().Should().Be(RebuildRequest.WithoutPassword());
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task Passwords_that_do_not_match_show_why_in_words_and_the_dialog_stays_open()
    {
        var rebuilt = false;
        var (dialog, viewModel) = await ShowAsync(rebuild: _ =>
        {
            rebuilt = true;
            return Task.FromResult(new RebuildResult(RebuildOutcome.Rebuilt));
        });
        try
        {
            Find<RadioButton>(dialog, "ChangePasswordRadio").IsChecked = true;
            Dispatcher.UIThread.RunJobs();
            Find<StackPanel>(dialog, "NewPasswordFields").IsVisible.Should().BeTrue();
            Find<TextBox>(dialog, "NewPasswordBox").PasswordChar.Should().Be('•');
            Find<TextBox>(dialog, "NewPasswordBox").Text = "new";
            Find<TextBox>(dialog, "ConfirmPasswordBox").Text = "neW";

            await viewModel.RebuildCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            var error = Find<TextBlock>(dialog, "ConfirmPasswordErrorText");
            error.IsEffectivelyVisible.Should().BeTrue();
            error.Text.Should().Be(RebuildViewModel.PasswordMismatchMessage);
            error.Foreground.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(((ISolidColorBrush)Resource("SignalFailBrush")!).Color);
            dialog.IsVisible.Should().BeTrue();
            rebuilt.Should().BeFalse();
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task A_new_collation_shows_its_culture_and_options()
    {
        var (dialog, viewModel) = await ShowAsync();
        try
        {
            Find<RadioButton>(dialog, "ChangeCollationRadio").IsChecked = true;
            Dispatcher.UIThread.RunJobs();

            Find<StackPanel>(dialog, "CollationFields").IsVisible.Should().BeTrue();
            Find<AutoCompleteBox>(dialog, "CollationCultureBox").Text = "en-US";
            Find<CheckBox>(dialog, "OrdinalCheck").IsChecked = true;
            Dispatcher.UIThread.RunJobs();

            Find<CheckBox>(dialog, "IgnoreNonSpaceCheck").IsEnabled.Should().BeFalse();
            viewModel.BuildRequest().Collation.Should().Be("en-US/OrdinalIgnoreCase");

            Find<RadioButton>(dialog, "KeepCollationRadio").IsChecked = true;
            Dispatcher.UIThread.RunJobs();
            viewModel.ChangeCollation.Should().BeFalse();
            viewModel.BuildRequest().Collation.Should().BeNull();
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task It_is_busy_and_stays_open_while_the_rebuild_runs_then_shows_the_result()
    {
        var running = new TaskCompletionSource<RebuildResult>();
        var (dialog, viewModel) = await ShowAsync(rebuild: _ => running.Task);
        var closed = false;
        dialog.Closed += (_, _) => closed = true;
        try
        {
            var rebuild = viewModel.RebuildCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            Find<TextBlock>(dialog, "BusyText").IsEffectivelyVisible.Should().BeTrue();
            Find<TextBlock>(dialog, "BusyText").Text.Should().Be(RebuildViewModel.BusyText);
            Find<RadioButton>(dialog, "ChangePasswordRadio").IsEffectivelyEnabled.Should().BeFalse();
            Find<Button>(dialog, "RebuildButton").IsEffectivelyEnabled.Should().BeFalse();
            Find<Button>(dialog, "CancelButton").IsEffectivelyEnabled.Should().BeFalse();
            dialog.Close();
            Dispatcher.UIThread.RunJobs();
            closed.Should().BeFalse();

            running.SetResult(new RebuildResult(RebuildOutcome.Rebuilt, BackupFilename: _folder.File("data-backup.db"), SavedBytes: 0));
            await rebuild;
            Dispatcher.UIThread.RunJobs();

            Find<TextBlock>(dialog, "BusyText").IsVisible.Should().BeFalse();
            var result = Find<TextBlock>(dialog, "ResultText");
            result.IsEffectivelyVisible.Should().BeTrue();
            result.Text.Should().Be("The database was rebuilt.");
            result.Foreground.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(((ISolidColorBrush)Resource("SignalOkBrush")!).Color);
            Find<TextBlock>(dialog, "BackupText").Text.Should().Be("The old file is kept as data-backup.db, next to the database.");
            Find<Button>(dialog, "RebuildButton").IsVisible.Should().BeFalse();
            var close = Find<Button>(dialog, "CancelButton");
            close.Content.Should().Be("Close");

            close.Command!.Execute(null);
            Dispatcher.UIThread.RunJobs();
            closed.Should().BeTrue();
        }
        finally
        {
            running.TrySetResult(new RebuildResult(RebuildOutcome.Rebuilt));
            Dispatcher.UIThread.RunJobs();
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task A_failure_shows_in_words()
    {
        var message = "The rebuild failed. The disk is full.";
        var (dialog, viewModel) = await ShowAsync(rebuild: _ => Task.FromResult(new RebuildResult(RebuildOutcome.FailedReopenedWithOldOptions, message)));
        try
        {
            await viewModel.RebuildCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            Find<TextBlock>(dialog, "ErrorText").Text.Should().Be(message);
            Find<TextBlock>(dialog, "ResultText").IsVisible.Should().BeFalse();
            Find<Button>(dialog, "CancelButton").Content.Should().Be("Close");
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task A_file_rebuilt_but_opened_with_its_old_settings_shows_in_plain_ink()
    {
        var message = $"{DatabaseRebuilder.RebuiltWithOldOptionsMessage} The new settings were refused.";
        var (dialog, viewModel) = await ShowAsync(rebuild: _ => Task.FromResult(
            new RebuildResult(RebuildOutcome.RebuiltReopenedWithOldOptions, message, _folder.File("data-backup.db"))));
        try
        {
            await viewModel.RebuildCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            var notice = Find<TextBlock>(dialog, "NoticeText");
            notice.IsEffectivelyVisible.Should().BeTrue();
            notice.Text.Should().Be(message);
            notice.Foreground.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(((ISolidColorBrush)Resource("InkBrush")!).Color);
            Find<TextBlock>(dialog, "ErrorText").IsVisible.Should().BeFalse();
            Find<TextBlock>(dialog, "ResultText").IsVisible.Should().BeFalse();
            Find<TextBlock>(dialog, "BackupText").Text.Should().Be("The old file is kept as data-backup.db, next to the database.");
            Find<Button>(dialog, "CancelButton").Content.Should().Be("Close");
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task Escape_closes_the_dialog_unless_the_rebuild_runs()
    {
        var running = new TaskCompletionSource<RebuildResult>();
        var (dialog, viewModel) = await ShowAsync(rebuild: _ => running.Task);
        var closed = false;
        dialog.Closed += (_, _) => closed = true;
        try
        {
            var rebuild = viewModel.RebuildCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            dialog.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            closed.Should().BeFalse();

            running.SetResult(new RebuildResult(RebuildOutcome.RefusedByCloseGuard, DatabaseRebuilder.CloseRefusedMessage));
            await rebuild;
            Dispatcher.UIThread.RunJobs();

            dialog.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            closed.Should().BeTrue();
        }
        finally
        {
            running.TrySetResult(new RebuildResult(RebuildOutcome.Rebuilt));
            Dispatcher.UIThread.RunJobs();
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task Without_a_main_window_the_dialog_refuses_to_show()
    {
        var file = _folder.CreateDatabase("data.db", null, "people");
        _service = new DatabaseService(new ConnectionOptions(file));
        await _service.OpenAsync();
        var viewModel = new RebuildViewModel(_service, _ => Task.FromResult(new RebuildResult(RebuildOutcome.Rebuilt)));

        var show = () => new WindowDatabaseAdminDialogs(() => null).RebuildAsync(viewModel);

        (await show.Should().ThrowAsync<InvalidOperationException>()).WithMessage(WindowDatabaseAdminDialogs.NoOwnerMessage);
    }

    [AvaloniaFact]
    public async Task The_main_window_does_not_close_while_the_modal_rebuild_runs()
    {
        var file = _folder.CreateDatabase("data.db", null, "people");
        var running = new TaskCompletionSource<RebuildResult>();
        var shell = new MainWindowViewModel([]);
        var owner = new MainWindow { DataContext = shell };
        owner.Show();
        var ownerClosed = false;
        owner.Closed += (_, _) => ownerClosed = true;
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file));
            Dispatcher.UIThread.RunJobs();
            var database = shell.Workspace.Databases.Should().ContainSingle().Subject.Database;
            var viewModel = new RebuildViewModel(database, _ => running.Task);
            var shown = new WindowDatabaseAdminDialogs(() => owner).RebuildAsync(viewModel);
            Dispatcher.UIThread.RunJobs();
            var dialog = owner.OwnedWindows.Should().ContainSingle().Which.Should().BeOfType<RebuildDialog>().Subject;
            await UiWait.UntilAsync(() => !viewModel.IsLoading);

            var rebuild = viewModel.RebuildCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            owner.Close();
            Dispatcher.UIThread.RunJobs();

            ownerClosed.Should().BeFalse();
            dialog.IsVisible.Should().BeTrue();
            // The shutdown did not start: it would have closed the database.
            database.IsOpen.Should().BeTrue();
            shell.Workspace.Databases.Should().ContainSingle().Which.Database.Should().BeSameAs(database);

            running.SetResult(new RebuildResult(RebuildOutcome.Rebuilt));
            await rebuild;
            viewModel.CloseCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            await shown;
        }
        finally
        {
            running.TrySetResult(new RebuildResult(RebuildOutcome.Rebuilt));
            Dispatcher.UIThread.RunJobs();
            owner.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Cancel_closes_without_rebuilding()
    {
        var rebuilt = false;
        var (dialog, _) = await ShowAsync(rebuild: _ =>
        {
            rebuilt = true;
            return Task.FromResult(new RebuildResult(RebuildOutcome.Rebuilt));
        });
        var closed = false;
        dialog.Closed += (_, _) => closed = true;
        try
        {
            Find<Button>(dialog, "CancelButton").Command!.Execute(null);
            Dispatcher.UIThread.RunJobs();

            closed.Should().BeTrue();
            rebuilt.Should().BeFalse();
        }
        finally
        {
            dialog.Close();
        }
    }

    private async Task<(RebuildDialog Dialog, RebuildViewModel ViewModel)> ShowAsync(
        string? password = null,
        Func<RebuildRequest, Task<RebuildResult>>? rebuild = null)
    {
        var file = _folder.CreateDatabase("data.db", password, "people");
        _service = new DatabaseService(new ConnectionOptions(file) { Password = password });
        await _service.OpenAsync();

        var viewModel = new RebuildViewModel(_service, rebuild ?? (_ => Task.FromResult(new RebuildResult(RebuildOutcome.Rebuilt))));
        var dialog = new RebuildDialog { RequestedThemeVariant = ThemeVariant.Light, DataContext = viewModel };
        dialog.Show();
        await viewModel.LoadAsync();
        Dispatcher.UIThread.RunJobs();
        return (dialog, viewModel);
    }

    private static T Find<T>(Window window, string name)
        where T : Control =>
        window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    private static object? Resource(string key)
    {
        Application.Current!.TryGetResource(key, ThemeVariant.Light, out var value).Should().BeTrue(key);
        return value;
    }
}
