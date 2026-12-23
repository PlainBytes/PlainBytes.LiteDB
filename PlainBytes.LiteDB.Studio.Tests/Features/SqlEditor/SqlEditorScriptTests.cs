using System.Text;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;

public sealed class SqlEditorScriptTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly FakePicker _picker = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task Open_script_opens_the_file_into_the_selected_database_titled_by_its_name()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var path = _folder.File("daily.sql");
            File.WriteAllText(path, "SELECT $ FROM orders;");
            shell.SelectedNode = shell.Workspace.Databases[0].Collections.Items[0].Node;
            _picker.Opens.Enqueue(path);

            await Execute(shell, SqlEditorFeature.OpenScriptHeader);

            var query = shell.ActiveDocument.Should().BeOfType<SqlEditorViewModel>().Subject;
            query.Database.Should().BeSameAs(shell.Workspace.Databases[0].Database);
            query.Text.Should().Be("SELECT $ FROM orders;");
            query.FilePath.Should().Be(path);
            query.IsModified.Should().BeFalse();
            query.Title.Should().Be("daily.sql · orders.db");
            View(window, query).Editor.Text.Should().Be("SELECT $ FROM orders;");

            (await shell.CloseDatabaseAsync(query.Database)).Should().BeTrue();
            shell.Documents.Should().BeEmpty("the script's tab belongs to its database");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_title_marks_unsaved_changes_until_the_text_is_back_to_the_saved_one()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var path = _folder.File("daily.sql");
            File.WriteAllText(path, "SELECT 1;");
            var query = await OpenScriptAsync(shell, path);
            var view = View(window, query);
            var tab = ControlAutomationPeer.CreatePeerForElement(window.GetVisualDescendants().OfType<TabStripItem>().Single());
            tab.GetName().Should().Be("daily.sql · orders.db");
            var titles = new List<string>();
            query.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(SqlEditorViewModel.Title))
                {
                    titles.Add(query.Title);
                }
            };

            view.TextArea.Focus();
            view.Editor.CaretOffset = view.Editor.Document.TextLength;
            window.KeyTextInput("2");
            Dispatcher.UIThread.RunJobs();
            query.Title.Should().Be("daily.sql · orders.db •");

            view.Editor.Undo().Should().BeTrue();
            Dispatcher.UIThread.RunJobs();
            query.Text.Should().Be("SELECT 1;");
            query.IsModified.Should().BeFalse("undoing back to the saved text is no change");
            query.Title.Should().Be("daily.sql · orders.db");
            titles.Should().Contain("daily.sql · orders.db •").And.EndWith("daily.sql · orders.db");

            query.Text = "SELECT 3;";
            Dispatcher.UIThread.RunJobs();
            window.GetVisualDescendants().OfType<TextBlock>()
                .Should().Contain(text => text.Text == "daily.sql · orders.db •", "the tab header follows the title");
            tab.GetName().Should().Be("daily.sql · orders.db •", "so does the name a screen reader reads");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Save_script_writes_the_tab_back_to_its_file_in_the_files_own_form()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var path = _folder.File("daily.sql");
            File.WriteAllBytes(path, [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("SELECT 1;\r\nSELECT 2;")]);
            var query = await OpenScriptAsync(shell, path);
            query.Text += "\nSELECT 3;";

            await Execute(shell, SqlEditorFeature.SaveScriptHeader);

            _picker.Saves.Should().BeEmpty("a tab with a file saves without asking");
            File.ReadAllBytes(path).Should().Equal([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("SELECT 1;\r\nSELECT 2;\r\nSELECT 3;")]);
            query.IsModified.Should().BeFalse();
            query.Title.Should().Be("daily.sql · orders.db");
            shell.ErrorBanner.IsVisible.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Saving_a_new_query_asks_where_and_writes_UTF8_without_a_byte_order_mark()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, shell.Workspace.Databases[0].Node);
            Dispatcher.UIThread.RunJobs();
            query.Text = "SELECT 'ű';";
            query.Title.Should().Be("Query 1 · orders.db •");

            // Cancelled: nothing is written.
            await Execute(shell, SqlEditorFeature.SaveScriptHeader);
            _picker.Saves.Should().Equal("Query 1.sql");
            query.FilePath.Should().BeNull();
            query.IsModified.Should().BeTrue();

            var path = _folder.File("new.sql");
            _picker.SaveTo.Enqueue(path);
            await Execute(shell, SqlEditorFeature.SaveScriptHeader);

            File.ReadAllBytes(path).Should().Equal(Encoding.UTF8.GetBytes("SELECT 'ű';"));
            query.FilePath.Should().Be(path);
            query.Title.Should().Be("new.sql · orders.db");

            // Save as asks again, suggesting the file's own name, and the tab follows the new file.
            var copy = _folder.File("copy.sql");
            _picker.SaveTo.Enqueue(copy);
            query.Text = "SELECT 2;";
            await Execute(shell, SqlEditorFeature.SaveScriptAsHeader);

            _picker.Saves.Should().Equal("Query 1.sql", "Query 1.sql", "new.sql");
            File.ReadAllText(copy).Should().Be("SELECT 2;");
            File.ReadAllText(path).Should().Be("SELECT 'ű';");
            query.FilePath.Should().Be(copy);
            query.Title.Should().Be("copy.sql · orders.db");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_saved_script_opens_again_and_runs()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, shell.Workspace.Databases[0].Node);
            Dispatcher.UIThread.RunJobs();
            query.Text = "INSERT INTO orders VALUES {_id: 7, name: 'saved'};\nSELECT name FROM orders WHERE _id = 7;";
            var path = _folder.File("round.sql");
            _picker.SaveTo.Enqueue(path);
            await Execute(shell, SqlEditorFeature.SaveScriptHeader);
            (await shell.CloseDocumentAsync(query)).Should().BeTrue();

            var reopened = await OpenScriptAsync(shell, path);
            reopened.Should().NotBeSameAs(query);
            reopened.Text.Should().Be(query.Text);
            await reopened.RunAsync();

            reopened.StatementResults.Should().HaveCount(2);
            reopened.StatementResults.Should().NotContain(result => result.IsError);
            reopened.StatementResults[1].Values.Should().ContainSingle().Which["name"].AsString.Should().Be("saved");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Open_script_without_a_database_says_so_and_asks_for_no_file()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            shell.SelectedNode = null;
            var open = Command(shell, SqlEditorFeature.OpenScriptHeader);
            open.CanExecute(null).Should().BeTrue("it says why it can't open rather than being off");

            await open.ExecuteAsync(null);

            shell.ErrorBanner.Message.Should().Be(SqlEditorFeature.NoDatabaseText);
            _picker.OpenCount.Should().Be(0);
            shell.Documents.Should().BeEmpty();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_file_that_is_not_a_script_is_refused_in_words()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var path = _folder.File("photo.sql");
            File.WriteAllBytes(path, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

            _picker.Opens.Enqueue(path);
            await Execute(shell, SqlEditorFeature.OpenScriptHeader);

            shell.ErrorBanner.Message.Should().Be($"photo.sql could not be opened. {SqlScriptFile.NotUtf8Text}");
            shell.Documents.Should().BeEmpty();

            // Cancelling the picker opens nothing and says nothing.
            shell.ErrorBanner.DismissCommand.Execute(null);
            await Execute(shell, SqlEditorFeature.OpenScriptHeader);
            shell.Documents.Should().BeEmpty();
            shell.ErrorBanner.IsVisible.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_save_that_fails_says_why_and_keeps_the_changes_marked()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, shell.Workspace.Databases[0].Node);
            Dispatcher.UIThread.RunJobs();
            query.Text = "SELECT 1;";
            _picker.SaveTo.Enqueue(Path.Combine(_folder.File("missing"), "lost.sql"));

            await Execute(shell, SqlEditorFeature.SaveScriptHeader);

            shell.ErrorBanner.Message.Should().StartWith("The script could not be saved to lost.sql.");
            query.FilePath.Should().BeNull();
            query.IsModified.Should().BeTrue();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Saving_onto_an_open_database_or_its_files_says_why_and_writes_nothing()
    {
        var (shell, window) = await ShowAsync();
        var other = _folder.CreateDatabase("other.db", null, "items");
        await using var second = new DatabaseService(new ConnectionOptions(other));
        await second.OpenAsync();
        try
        {
            var database = _folder.File("orders.db");
            var before = ReadShared(database);
            var otherBefore = ReadShared(other);
            var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, shell.Workspace.Databases[0].Node);
            Dispatcher.UIThread.RunJobs();
            query.Text = "SELECT 1;";

            foreach (var target in new[] { database, Path.Combine(_folder.File("x"), "..", "orders-log.db"), other, _folder.File("other-log.db") })
            {
                _picker.SaveTo.Enqueue(target);

                await Execute(shell, SqlEditorFeature.SaveScriptAsHeader);

                shell.ErrorBanner.Message.Should().Be($"The script could not be saved to {Path.GetFileName(target)}. {FilePaths.DatabaseFileMessage}");
                query.FilePath.Should().BeNull();
                query.IsModified.Should().BeTrue();
            }

            ReadShared(database).Should().Equal(before);
            ReadShared(other).Should().Equal(otherBefore);
            (await second.Worker.RunAsync(db => db.GetCollection("items").Count())).Should().Be(1);

            // Another file saves as before.
            var script = _folder.File("script.sql");
            _picker.SaveTo.Enqueue(script);
            await Execute(shell, SqlEditorFeature.SaveScriptAsHeader);
            File.ReadAllText(script).Should().Be("SELECT 1;");
            query.FilePath.Should().Be(script);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    /// <summary>The file's bytes, read while the engine has it open.</summary>
    private static byte[] ReadShared(string filename)
    {
        using var stream = new FileStream(filename, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    [AvaloniaFact]
    public async Task Saving_to_a_read_only_file_says_so_and_keeps_the_changes()
    {
        var (shell, window) = await ShowAsync();
        var path = _folder.File("locked.sql");
        try
        {
            File.WriteAllText(path, "SELECT 1;");
            var query = await OpenScriptAsync(shell, path);
            File.SetAttributes(path, FileAttributes.ReadOnly);
            query.Text = "SELECT 2;";

            await Execute(shell, SqlEditorFeature.SaveScriptHeader);

            shell.ErrorBanner.Message.Should().Be("The script could not be saved to locked.sql. locked.sql is read-only.");
            File.ReadAllText(path).Should().Be("SELECT 1;");
            query.Text.Should().Be("SELECT 2;");
            query.Title.Should().Be("locked.sql · orders.db •");
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Save_and_save_as_are_on_only_while_a_query_tab_is_active()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var save = Command(shell, SqlEditorFeature.SaveScriptHeader);
            var saveAs = Command(shell, SqlEditorFeature.SaveScriptAsHeader);
            save.CanExecute(null).Should().BeFalse();
            saveAs.CanExecute(null).Should().BeFalse();

            var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, shell.Workspace.Databases[0].Node);
            Dispatcher.UIThread.RunJobs();
            save.CanExecute(null).Should().BeTrue();
            saveAs.CanExecute(null).Should().BeTrue();

            (await shell.CloseDocumentAsync(query)).Should().BeTrue();
            Dispatcher.UIThread.RunJobs();
            save.CanExecute(null).Should().BeFalse();
            saveAs.CanExecute(null).Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Ctrl_S_saves_the_active_tab_even_while_the_editor_has_focus()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var path = _folder.File("keys.sql");
            File.WriteAllText(path, "SELECT 1;");
            var query = await OpenScriptAsync(shell, path);
            var view = View(window, query);
            view.TextArea.Focus();
            view.Editor.CaretOffset = view.Editor.Document.TextLength;
            window.KeyTextInput(" ");
            Dispatcher.UIThread.RunJobs();
            query.IsModified.Should().BeTrue();

            var gesture = SqlEditorFeature.SaveGesture;
            var modifiers = (RawInputModifiers)gesture.KeyModifiers;
            window.KeyPress(gesture.Key, modifiers, PhysicalKey.None, null);
            window.KeyRelease(gesture.Key, modifiers, PhysicalKey.None, null);
            await UiWait.UntilAsync(() => !query.IsModified);

            File.ReadAllText(path).Should().Be("SELECT 1; ");
            view.Editor.Text.Should().Be("SELECT 1; ", "the shortcut types nothing");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    private async Task<SqlEditorViewModel> OpenScriptAsync(MainWindowViewModel shell, string path)
    {
        shell.SelectedNode = shell.Workspace.Databases[0].Node;
        _picker.Opens.Enqueue(path);
        await Execute(shell, SqlEditorFeature.OpenScriptHeader);
        Dispatcher.UIThread.RunJobs();
        return shell.ActiveDocument.Should().BeOfType<SqlEditorViewModel>().Subject;
    }

    private static IAsyncRelayCommand Command(MainWindowViewModel shell, string header) =>
        shell.Menus.Single(menu => menu.Header == SqlEditorFeature.Menu).Items
            .Single(item => item.Header == header).Command
            .Should().BeAssignableTo<IAsyncRelayCommand>().Subject;

    private static async Task Execute(MainWindowViewModel shell, string header)
    {
        await Command(shell, header).ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();
    }

    private static SqlEditorView View(MainWindow window, SqlEditorViewModel query)
    {
        Dispatcher.UIThread.RunJobs();
        return window.GetVisualDescendants().OfType<SqlEditorView>().Single(view => view.DataContext == query);
    }

    private async Task<(MainWindowViewModel Shell, MainWindow Window)> ShowAsync()
    {
        var file = _folder.CreateDatabase("orders.db", null, "orders");
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new SqlEditorFeature(null, picker: _picker, confirmSave: SqlEditorPrompts.DontSave)]);
        var window = new MainWindow { DataContext = shell, RequestedThemeVariant = ThemeVariant.Light };
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file));
            Dispatcher.UIThread.RunJobs();
            return (shell, window);
        }
        catch
        {
            window.Close();
            await shell.ShutdownAsync();
            throw;
        }
    }

    /// <summary>Picks the queued paths, and nothing, as a cancelled dialog does, once they run out.</summary>
    private sealed class FakePicker : ISqlScriptPicker
    {
        public Queue<string> Opens { get; } = new();

        public Queue<string> SaveTo { get; } = new();

        public int OpenCount { get; private set; }

        /// <summary>The names each save dialog suggested.</summary>
        public List<string> Saves { get; } = [];

        public Task<string?> PickOpenAsync()
        {
            OpenCount++;
            return Task.FromResult(Opens.TryDequeue(out var path) ? path : null);
        }

        public Task<string?> PickSaveAsync(string suggestedName)
        {
            Saves.Add(suggestedName);
            return Task.FromResult(SaveTo.TryDequeue(out var path) ? path : null);
        }
    }
}
