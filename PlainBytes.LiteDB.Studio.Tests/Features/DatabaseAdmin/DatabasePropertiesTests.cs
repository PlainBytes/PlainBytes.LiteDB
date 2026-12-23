using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Engine;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.DatabaseAdmin;

/// <summary>The properties tab and the checkpoint, against real temporary files in a headless main window.</summary>
public sealed class DatabasePropertiesTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task The_items_are_on_database_nodes_and_the_checkpoint_is_disabled_when_read_only()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var node = await OpenAsync(shell, new ConnectionOptions(file) { ReadOnly = true });
            var items = shell.GetSidebarContext(node);
            items.Select(item => item.Header).Should().ContainInOrder(
                DatabaseAdminFeature.PropertiesHeader, DatabaseAdminFeature.CheckpointHeader, DatabaseAdminFeature.RebuildHeader);
            Item(shell, node, DatabaseAdminFeature.PropertiesHeader).CanExecute(null).Should().BeTrue();
            Item(shell, node, DatabaseAdminFeature.CheckpointHeader).CanExecute(null).Should().BeFalse();

            var collection = new SidebarNode(SidebarNodeKind.Collection, node.Database, "people");
            shell.GetSidebarContext(collection).Should().NotContain(item =>
                item.Header == DatabaseAdminFeature.PropertiesHeader || item.Header == DatabaseAdminFeature.CheckpointHeader);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Showing_the_properties_twice_keeps_one_tab_per_database()
    {
        var file = CreateDatabase();
        var other = _folder.CreateDatabase("other.db", null, "things");
        var (shell, window) = Show();
        try
        {
            var node = await OpenAsync(shell, new ConnectionOptions(file));
            var otherNode = await OpenAsync(shell, new ConnectionOptions(other));

            await Item(shell, node, DatabaseAdminFeature.PropertiesHeader).ExecuteAsync(null);
            var first = shell.ActiveDocument.Should().BeOfType<DatabasePropertiesViewModel>().Subject;
            await Item(shell, otherNode, DatabaseAdminFeature.PropertiesHeader).ExecuteAsync(null);
            await Item(shell, node, DatabaseAdminFeature.PropertiesHeader).ExecuteAsync(null);

            shell.Documents.OfType<DatabasePropertiesViewModel>().Should().HaveCount(2);
            shell.ActiveDocument.Should().BeSameAs(first);
            first.Title.Should().Be("data.db properties");
            first.Should().BeAssignableTo<IDatabaseDocument>().Which.Database.Should().BeSameAs(node.Database);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task It_reads_the_pragmas_with_the_collation_read_only()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var properties = await ShowPropertiesAsync(shell, new ConnectionOptions(file));

            properties.UserVersionText.Should().Be("7");
            properties.TimeoutText.Should().Be("60");
            properties.LimitSizeText.Should().BeEmpty();
            properties.UtcDate.Should().BeFalse();
            properties.CheckpointText.Should().Be("1000");
            properties.Collation.Should().Be(properties.Loaded!.Collation).And.NotBeNullOrEmpty();
            properties.CanEdit.Should().BeTrue();
            properties.Error.Should().BeNull();
            properties.Status.Should().BeNull();
            typeof(DatabasePropertiesViewModel).GetProperty(nameof(DatabasePropertiesViewModel.Collation))!.CanWrite.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Saved_changes_persist_after_reopening()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var properties = await ShowPropertiesAsync(shell, new ConnectionOptions(file));
            properties.UserVersionText = "42";
            properties.TimeoutText = "15";
            properties.LimitSizeText = "10485760";
            properties.UtcDate = true;
            properties.CheckpointText = "500";

            await properties.SaveCommand.ExecuteAsync(null);

            properties.Error.Should().BeNull();
            properties.Status.Should().Be(DatabasePropertiesViewModel.SavedText);
            properties.Loaded.Should().Be(properties.Loaded! with { UserVersion = 42, Timeout = 15, LimitSize = 10485760, UtcDate = true, Checkpoint = 500 });
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        using var database = new LiteDatabase(new ConnectionString { Filename = file });
        database.Pragma(Pragmas.USER_VERSION).AsInt32.Should().Be(42);
        database.Pragma(Pragmas.TIMEOUT).AsInt32.Should().Be(15);
        database.Pragma(Pragmas.LIMIT_SIZE).AsInt64.Should().Be(10485760);
        database.Pragma(Pragmas.UTC_DATE).AsBoolean.Should().BeTrue();
        database.Pragma(Pragmas.CHECKPOINT).AsInt32.Should().Be(500);
    }

    [AvaloniaFact]
    public async Task Only_the_changed_values_are_applied()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var properties = await ShowPropertiesAsync(shell, new ConnectionOptions(file));

            properties.ReadChanges().Changes.Should().BeEmpty();
            await properties.SaveCommand.ExecuteAsync(null);
            properties.Status.Should().Be(DatabasePropertiesViewModel.NoChangesText);

            properties.UserVersionText = " 8 ";
            properties.UtcDate = true;
            properties.ReadChanges().Changes.Select(change => change.Key).Should().Equal(Pragmas.USER_VERSION, Pragmas.UTC_DATE);

            // Another writer changes the timeout meanwhile: a save that doesn't touch it leaves it.
            await properties.Database.Worker.RunAsync(db => db.Pragma(Pragmas.TIMEOUT, 99));
            await properties.SaveCommand.ExecuteAsync(null);

            properties.Loaded!.Timeout.Should().Be(99);
            properties.TimeoutText.Should().Be("99");
            properties.Loaded.UserVersion.Should().Be(8);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaTheory]
    [InlineData("UserVersion", "seven", DatabasePropertiesViewModel.UserVersionMessage)]
    [InlineData("Timeout", "0", DatabasePropertiesViewModel.TimeoutMessage)]
    [InlineData("Timeout", "1.5", DatabasePropertiesViewModel.TimeoutMessage)]
    [InlineData("LimitSize", "1024", DatabasePropertiesViewModel.LimitSizeMessage)]
    [InlineData("LimitSize", "10 MB", DatabasePropertiesViewModel.LimitSizeMessage)]
    [InlineData("Checkpoint", "-1", DatabasePropertiesViewModel.CheckpointMessage)]
    public async Task A_value_that_is_not_valid_shows_why_in_words_and_nothing_is_saved(string field, string text, string message)
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var properties = await ShowPropertiesAsync(shell, new ConnectionOptions(file));
            properties.UserVersionText = "8";
            typeof(DatabasePropertiesViewModel).GetProperty(field + "Text")!.SetValue(properties, text);

            await properties.SaveCommand.ExecuteAsync(null);

            properties.Error.Should().Be(message);
            properties.Status.Should().BeNull();
            (await properties.Database.Worker.RunAsync(db => db.UserVersion)).Should().Be(7);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_size_limit_under_the_database_size_is_refused_in_words_and_the_edits_stay()
    {
        var file = CreateDatabase(documents: 200);
        var (shell, window) = Show();
        try
        {
            var properties = await ShowPropertiesAsync(shell, new ConnectionOptions(file));
            var lastPageId = await properties.Database.Worker.RunAsync(db =>
                db.Execute("SELECT lastPageID FROM $database").ToEnumerable().Single()["lastPageID"].AsInt64);
            var smallest = (lastPageId + 1) * DatabasePropertiesViewModel.PageSize;
            smallest.Should().BeGreaterThan(DatabasePropertiesViewModel.MinimumLimitSize).And.BeLessThan(1024 * 1024);
            properties.LimitSizeText = "32768";
            properties.UserVersionText = "8";

            await properties.SaveCommand.ExecuteAsync(null);

            properties.Error.Should().Be(
                $"The size limit, 32.0 KB, can't be smaller than the database, which is {(smallest / 1024.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} KB now. Nothing was saved.");
            properties.Status.Should().BeNull();
            properties.IsBusy.Should().BeFalse();
            properties.LimitSizeText.Should().Be("32768");
            properties.UserVersionText.Should().Be("8");
            (await properties.Database.Worker.RunAsync(db => db.UserVersion)).Should().Be(7);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_size_limit_under_an_initial_size_but_over_the_pages_is_saved()
    {
        var file = _folder.File("sized.db");
        using (var database = new LiteDatabase(new ConnectionString { Filename = file, InitialSize = 1024 * 1024 }))
        {
            database.GetCollection("people").Insert(new BsonDocument { ["_id"] = 1 });
        }

        new FileInfo(file).Length.Should().BeGreaterThanOrEqualTo(1024 * 1024);
        var (shell, window) = Show();
        try
        {
            var properties = await ShowPropertiesAsync(shell, new ConnectionOptions(file));
            properties.LimitSizeText = "524288";

            await properties.SaveCommand.ExecuteAsync(null);

            properties.Error.Should().BeNull();
            properties.Status.Should().Be(DatabasePropertiesViewModel.SavedText);
            properties.Loaded!.LimitSize.Should().Be(524288);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_save_refused_part_way_names_what_was_saved_and_keeps_the_other_edits()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            await OpenAsync(shell, new ConnectionOptions(file));
            var database = shell.Workspace.Find(file)!.Database;
            // A pragma that fails as another writer could make it fail between the check and the commit.
            var properties = new DatabasePropertiesViewModel(database, (db, name, value) =>
            {
                if (name == Pragmas.TIMEOUT)
                {
                    throw new LiteException(0, "The timeout was refused.");
                }

                db.Pragma(name, value);
            });
            shell.OpenDocument(properties);
            await properties.LoadAsync();
            properties.UserVersionText = "8";
            properties.TimeoutText = "30";
            properties.UtcDate = true;

            await properties.SaveCommand.ExecuteAsync(null);

            properties.Error.Should().Be("Some changes could not be saved. The timeout was refused. Saved: user version.");
            properties.Status.Should().BeNull();
            properties.Loaded!.UserVersion.Should().Be(8);
            properties.Loaded.Timeout.Should().Be(60);
            properties.Loaded.UtcDate.Should().BeFalse();
            properties.UserVersionText.Should().Be("8");
            properties.TimeoutText.Should().Be("30");
            properties.UtcDate.Should().BeTrue();
            properties.ReadChanges().Changes.Select(change => change.Key).Should().Equal(Pragmas.TIMEOUT, Pragmas.UTC_DATE);
            (await database.Worker.RunAsync(db => db.UserVersion)).Should().Be(8);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_checkpoint_blocked_by_an_open_transaction_says_so_in_words(bool fromTheTab)
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        DatabaseWorker? worker = null;
        try
        {
            var node = await OpenAsync(shell, new ConnectionOptions(file));
            await node.Database.Worker.RunAsync(db => db.Pragma(Pragmas.TIMEOUT, 1));
            worker = node.Database.CreateWorker();
            await worker.RunAsync(db =>
            {
                db.BeginTrans();
                db.GetCollection("people").Insert(new BsonDocument { ["_id"] = 100 });
            });

            if (fromTheTab)
            {
                await Item(shell, node, DatabaseAdminFeature.PropertiesHeader).ExecuteAsync(null);
                var properties = (DatabasePropertiesViewModel)shell.ActiveDocument!;
                await properties.CheckpointCommand.ExecuteAsync(null);
                properties.Error.Should().Be(DatabasePropertiesViewModel.CheckpointLockedMessage);
                properties.Status.Should().BeNull();
            }
            else
            {
                await Item(shell, node, DatabaseAdminFeature.CheckpointHeader).ExecuteAsync(null);
                shell.ErrorBanner.Message.Should().Be(DatabasePropertiesViewModel.CheckpointLockedMessage);
            }
        }
        finally
        {
            if (worker is not null)
            {
                await worker.RunAsync(db => db.Rollback());
                worker.Dispose();
            }

            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Showing_an_open_tab_again_reads_the_values_again_unless_it_has_edits()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var properties = await ShowPropertiesAsync(shell, new ConnectionOptions(file));
            var node = shell.Workspace.Find(file)!.Node;
            properties.HasUnsavedEdits.Should().BeFalse();

            await properties.Database.Worker.RunAsync(db => db.UserVersion = 9);
            await Item(shell, node, DatabaseAdminFeature.PropertiesHeader).ExecuteAsync(null);
            properties.UserVersionText.Should().Be("9");

            properties.TimeoutText = "30";
            properties.HasUnsavedEdits.Should().BeTrue();
            await properties.Database.Worker.RunAsync(db => db.UserVersion = 10);
            await Item(shell, node, DatabaseAdminFeature.PropertiesHeader).ExecuteAsync(null);

            shell.ActiveDocument.Should().BeSameAs(properties);
            properties.TimeoutText.Should().Be("30");
            properties.UserVersionText.Should().Be("9");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_read_only_database_shows_its_properties_without_editing_or_checkpoint()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var properties = await ShowPropertiesAsync(shell, new ConnectionOptions(file) { ReadOnly = true });
            Dispatcher.UIThread.RunJobs();

            properties.UserVersionText.Should().Be("7");
            properties.IsReadOnly.Should().BeTrue();
            properties.CanEdit.Should().BeFalse();
            properties.SaveCommand.CanExecute(null).Should().BeFalse();
            properties.CheckpointCommand.CanExecute(null).Should().BeFalse();

            Find<TextBlock>(window, "ReadOnlyText").IsEffectivelyVisible.Should().BeTrue();
            Bar(window).Header.Should().Be("Read-only");
            Find<TextBox>(window, "UserVersionBox").IsEffectivelyEnabled.Should().BeFalse();
            Find<CheckBox>(window, "UtcDateCheck").IsEffectivelyEnabled.Should().BeFalse();
            Find<Button>(window, "CheckpointButton").IsEffectivelyEnabled.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_checkpoint_empties_the_log_file(bool fromTheTab)
    {
        var file = CreateDatabase(checkpoint: 0);
        var log = _folder.File("data-log.db");
        var (shell, window) = Show();
        try
        {
            var node = await OpenAsync(shell, new ConnectionOptions(file));
            await node.Database.Worker.RunAsync(db => db.GetCollection("people").Insert(new BsonDocument { ["_id"] = 100, ["name"] = "Dee" }));
            new FileInfo(log).Length.Should().BeGreaterThan(0);

            if (fromTheTab)
            {
                await Item(shell, node, DatabaseAdminFeature.PropertiesHeader).ExecuteAsync(null);
                var properties = (DatabasePropertiesViewModel)shell.ActiveDocument!;
                await properties.CheckpointCommand.ExecuteAsync(null);
                properties.Status.Should().Be(DatabasePropertiesViewModel.CheckpointDoneText);
                properties.Error.Should().BeNull();
            }
            else
            {
                await Item(shell, node, DatabaseAdminFeature.CheckpointHeader).ExecuteAsync(null);
                shell.ErrorBanner.IsVisible.Should().BeFalse();
            }

            (File.Exists(log) ? new FileInfo(log).Length : 0).Should().Be(0);
            (await node.Database.Worker.RunAsync(db => db.GetCollection("people").Count())).Should().Be(4);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_tab_shows_the_fields_and_an_error_in_the_signal_fail_colour()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var properties = await ShowPropertiesAsync(shell, new ConnectionOptions(file));
            Dispatcher.UIThread.RunJobs();

            Find<TextBlock>(window, "FilenameText").Text.Should().Be("data.db");
            Find<TextBlock>(window, "CollationText").Text.Should().Be(properties.Collation);
            window.GetVisualDescendants().OfType<TextBox>().Should().NotContain(box => box.Name == "CollationBox");
            Find<TextBox>(window, "UserVersionBox").Text.Should().Be("7");
            Find<TextBox>(window, "UserVersionBox").IsEffectivelyEnabled.Should().BeTrue();
            Find<Button>(window, "SaveButton").Content.Should().Be("Save changes");
            Find<Button>(window, "CheckpointButton").Content.Should().Be("Run checkpoint");
            window.GetVisualDescendants().OfType<HeaderedContentControl>().Should().NotContain(bar => bar.Classes.Contains("message") && bar.IsEffectivelyVisible, "there is nothing to say yet");
            Find<TextBlock>(window, "CheckpointHintText").Text.Should().Be(
                "0 writes the log into the data file only when you run a checkpoint. It is not written when the database closes, so keep the -log file with the database.");
            DatabasePropertiesViewModel.CheckpointHint.Should().Be(Find<TextBlock>(window, "CheckpointHintText").Text);

            Find<TextBox>(window, "TimeoutBox").Text = "never";
            await properties.SaveCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            var error = Find<TextBlock>(window, "TimeoutErrorText");
            error.IsEffectivelyVisible.Should().BeTrue();
            error.Text.Should().Be(DatabasePropertiesViewModel.TimeoutMessage);
            error.Foreground.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(((ISolidColorBrush)Resource("SignalFailBrush")!).Color);

            properties.RevertCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Find<TextBox>(window, "TimeoutBox").Text.Should().Be("60");
            error.IsVisible.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    // A result and a failure about the whole tab each show in a message bar; a load is a plain line.
    [AvaloniaFact]
    public async Task A_result_and_a_failure_show_in_a_message_bar()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var properties = await ShowPropertiesAsync(shell, new ConnectionOptions(file));
            properties.UserVersionText = "8";
            await properties.SaveCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Bar(window).Classes.Should().Contain("ok");
            Find<TextBlock>(window, "DoneText").Text.Should().Be(DatabasePropertiesViewModel.SavedText);

            await properties.SaveCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Find<TextBlock>(window, "StatusText").Text.Should().Be(DatabasePropertiesViewModel.NoChangesText);
            window.GetVisualDescendants().OfType<HeaderedContentControl>().Should().NotContain(bar => bar.Classes.Contains("message") && bar.IsEffectivelyVisible);

            await properties.Database.CloseAsync();
            await properties.LoadAsync();
            Dispatcher.UIThread.RunJobs();
            Bar(window).Classes.Should().Contain("fail");
            Find<TextBlock>(window, "ErrorText").Text.Should().Be(properties.Error).And.StartWith("The properties could not be read.");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    // "The changes were saved" must not stand over an edit that isn't. An error still waits for a save.
    [AvaloniaTheory]
    [InlineData("version")]
    [InlineData("timeout")]
    [InlineData("limit")]
    [InlineData("utc")]
    [InlineData("checkpoint")]
    public async Task An_edit_clears_the_result_of_the_last_save_or_checkpoint(string input)
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var properties = await ShowPropertiesAsync(shell, new ConnectionOptions(file));
            foreach (var checkpoint in new[] { false, true })
            {
                if (checkpoint)
                {
                    await properties.LoadAsync();
                    await properties.CheckpointCommand.ExecuteAsync(null);
                }
                else
                {
                    properties.UserVersionText = "8";
                    await properties.SaveCommand.ExecuteAsync(null);
                }

                Dispatcher.UIThread.RunJobs();
                Bar(window).Classes.Should().Contain("ok");

                _ = input switch
                {
                    "version" => properties.UserVersionText = "x",
                    "timeout" => properties.TimeoutText = "x",
                    "limit" => properties.LimitSizeText = "x",
                    "checkpoint" => properties.CheckpointText = "x",
                    _ => (properties.UtcDate = true).ToString(),
                };
                Dispatcher.UIThread.RunJobs();

                properties.Status.Should().BeNull();
                properties.Error.Should().BeNull();
                Find<TextBlock>(window, "DoneText").IsEffectivelyVisible.Should().BeFalse();
            }
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    // The values read back after a save can differ from the typed text, and are no edit.
    [AvaloniaFact]
    public async Task Values_read_back_after_a_save_keep_its_result()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            var properties = await ShowPropertiesAsync(shell, new ConnectionOptions(file));
            properties.UserVersionText = " 08 ";
            await properties.SaveCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            properties.UserVersionText.Should().Be("8");
            Bar(window).Classes.Should().Contain("ok");
            Find<TextBlock>(window, "DoneText").Text.Should().Be(DatabasePropertiesViewModel.SavedText);

            await properties.CheckpointCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Find<TextBlock>(window, "DoneText").Text.Should().Be(DatabasePropertiesViewModel.CheckpointDoneText);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    // In a small window a field can be out of view, so its error brings it back.
    [AvaloniaFact]
    public async Task An_error_scrolls_to_its_field()
    {
        var file = CreateDatabase();
        var (shell, window) = Show();
        try
        {
            window.Height = 400;
            var properties = await ShowPropertiesAsync(shell, new ConnectionOptions(file));
            var scroller = window.GetVisualDescendants().OfType<ScrollViewer>().Single(s => s.Content is StackPanel { Name: null } panel && panel.Classes.Contains("properties"));
            var error = Find<TextBlock>(window, "CheckpointErrorText");
            properties.CheckpointText = "none";

            // A second try with the same mistake scrolls back too.
            for (var attempt = 0; attempt < 2; attempt++)
            {
                scroller.Offset = default;
                await properties.SaveCommand.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();

                error.Text.Should().Be(DatabasePropertiesViewModel.CheckpointMessage);
                var bottom = error.TranslatePoint(new Avalonia.Point(0, error.Bounds.Height), scroller)!.Value.Y;
                bottom.Should().BeInRange(0, scroller.Bounds.Height);
            }
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    private static HeaderedContentControl Bar(Window window) =>
        window.GetVisualDescendants().OfType<HeaderedContentControl>().Should().ContainSingle(bar => bar.Classes.Contains("message") && bar.IsEffectivelyVisible).Subject;

    private static IAsyncRelayCommand Item(MainWindowViewModel shell, SidebarNode node, string header) =>
        shell.GetSidebarContext(node).Single(item => item.Header == header).Command.Should().BeAssignableTo<IAsyncRelayCommand>().Subject;

    private static async Task<DatabasePropertiesViewModel> ShowPropertiesAsync(MainWindowViewModel shell, ConnectionOptions options)
    {
        var node = await OpenAsync(shell, options);
        await Item(shell, node, DatabaseAdminFeature.PropertiesHeader).ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();
        return shell.ActiveDocument.Should().BeOfType<DatabasePropertiesViewModel>().Subject;
    }

    private static (MainWindowViewModel Shell, MainWindow Window) Show()
    {
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new DatabaseAdminFeature(new FakeAdminDialogs(_ => Task.CompletedTask), null)]);
        var window = new MainWindow { RequestedThemeVariant = ThemeVariant.Light, DataContext = shell };
        window.Show();
        return (shell, window);
    }

    private static async Task<SidebarNode> OpenAsync(MainWindowViewModel shell, ConnectionOptions options)
    {
        await shell.OpenAsync(options);
        Dispatcher.UIThread.RunJobs();
        return shell.Workspace.Find(options.Filename)!.Node;
    }

    private string CreateDatabase(int documents = 3, int? checkpoint = null)
    {
        var file = _folder.File("data.db");
        using var database = new LiteDatabase(new ConnectionString { Filename = file });
        var people = database.GetCollection("people");
        for (var id = 1; id <= documents; id++)
        {
            people.Insert(new BsonDocument { ["_id"] = id, ["name"] = new string('x', 200) });
        }

        database.UserVersion = 7;
        if (checkpoint is { } pages)
        {
            database.Pragma(Pragmas.CHECKPOINT, pages);
        }

        return file;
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
