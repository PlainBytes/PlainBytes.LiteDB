using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit.CodeCompletion;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;

public sealed class SqlCompletionViewTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private SqlEditorView? _view;

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task Ctrl_Space_offers_the_words_of_the_prefix_and_Enter_writes_the_picked_one()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (_, view) = OpenQuery(shell, window, string.Empty);
            view.TextArea.Focus().Should().BeTrue();
            window.KeyTextInput("SEL");
            Dispatcher.UIThread.RunJobs();
            view.Completion.Should().BeNull("only a character that starts a word opens the window");

            Press(window, Key.Space, RawInputModifiers.Control);

            var completion = view.Completion.Should().NotBeNull().And.Subject.As<CompletionWindow>();
            completion.IsOpen.Should().BeTrue();
            completion.StartOffset.Should().Be(0);
            Words(completion).Should().Contain("SELECT").And.OnlyContain(word => word.StartsWith("SEL", StringComparison.Ordinal));
            completion.CompletionList.ListBox.Should().NotBeNull("the list takes its template from the view's styles");
            completion.CompletionList.ListBox!.ItemCount.Should().BeGreaterThan(0);
            completion.CompletionList.SelectedItem!.Text.Should().Be("SELECT");

            Press(window, Key.Enter);

            view.Editor.Text.Should().Be("SELECT");
            view.Completion.Should().BeNull();
        }
        finally
        {
            _view?.Completion?.Close();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Typing_the_first_character_of_a_word_offers_keywords_and_functions_and_Tab_writes_one()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (_, view) = OpenQuery(shell, window, "SELECT ");
            view.TextArea.Focus();
            view.Editor.CaretOffset = view.Editor.Document.TextLength;

            window.KeyTextInput("u");
            Dispatcher.UIThread.RunJobs();

            var completion = view.Completion.Should().NotBeNull().And.Subject.As<CompletionWindow>();
            completion.StartOffset.Should().Be("SELECT ".Length);
            Words(completion).Should().Contain(["UPDATE", "UPPER", "UNIQUE"]);
            completion.CompletionList.CompletionData.OfType<SqlCompletionData>()
                .Single(item => item.Text == "UPPER").Kind.Should().Be(SqlCompletionKind.Function);

            window.KeyTextInput("p");
            window.KeyTextInput("p");
            Dispatcher.UIThread.RunJobs();
            Press(window, Key.Tab);

            view.Editor.Text.Should().Be("SELECT UPPER");

            // Inside a word a typed character opens nothing.
            window.KeyTextInput("x");
            Dispatcher.UIThread.RunJobs();
            view.Completion.Should().BeNull();
        }
        finally
        {
            _view?.Completion?.Close();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Escape_closes_the_window_and_leaves_the_text()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (_, view) = OpenQuery(shell, window, string.Empty);
            view.TextArea.Focus();
            window.KeyTextInput("f");
            Dispatcher.UIThread.RunJobs();
            view.Completion.Should().NotBeNull();

            Press(window, Key.Escape);

            view.Completion.Should().BeNull();
            view.Editor.Text.Should().Be("f");
        }
        finally
        {
            _view?.Completion?.Close();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Nothing_opens_inside_strings_and_comments()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (_, view) = OpenQuery(shell, window, "SELECT 'a' -- note\n");
            view.TextArea.Focus();

            view.Editor.CaretOffset = "SELECT 'a".Length;
            window.KeyTextInput("s");
            Dispatcher.UIThread.RunJobs();
            view.Completion.Should().BeNull("the caret is in a string");

            view.Editor.CaretOffset = "SELECT 'as' -- ".Length;
            window.KeyTextInput("s");
            Press(window, Key.Space, RawInputModifiers.Control);
            view.Completion.Should().BeNull("the caret is in a comment");

            view.Editor.CaretOffset = view.Editor.Document.TextLength;
            window.KeyTextInput("s");
            Dispatcher.UIThread.RunJobs();
            view.Completion.Should().NotBeNull("the comment ended with its line");
        }
        finally
        {
            _view?.Completion?.Close();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Nothing_opens_after_a_parameter_sign_or_a_field_dot_and_Enter_breaks_the_line()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (_, view) = OpenQuery(shell, window, "SELECT $ FROM orders WHERE $.name = ");
            view.TextArea.Focus();
            view.Editor.CaretOffset = view.Editor.Document.TextLength;

            window.KeyTextInput("@");
            window.KeyTextInput("i");
            Dispatcher.UIThread.RunJobs();
            view.Completion.Should().BeNull("a parameter follows the @");
            Press(window, Key.Space, RawInputModifiers.Control);
            view.Completion.Should().BeNull("Ctrl+Space follows the same rule");
            window.KeyTextInput("n");
            Press(window, Key.Enter);
            view.Editor.Text.Should().Be("SELECT $ FROM orders WHERE $.name = @in\n");

            window.KeyTextInput("a");
            window.KeyTextInput(".");
            window.KeyTextInput("c");
            Dispatcher.UIThread.RunJobs();
            view.Completion.Should().BeNull("a dot that ends no field path offers nothing");
            Press(window, Key.Space, RawInputModifiers.Control);
            view.Completion.Should().BeNull();
            window.KeyTextInput("o");
            Press(window, Key.Enter);
            view.Editor.Text.Should().Be("SELECT $ FROM orders WHERE $.name = @in\na.co\n");
        }
        finally
        {
            _view?.Completion?.Close();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_run_shortcuts_close_an_open_window_and_run()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window, "SELECT 1;\n");
            view.TextArea.Focus();
            view.Editor.CaretOffset = view.Editor.Document.TextLength;
            window.KeyTextInput("s");
            Dispatcher.UIThread.RunJobs();
            view.Completion.Should().NotBeNull();

            Press(window, SqlEditorFeature.RunGesture.Key, (RawInputModifiers)SqlEditorFeature.RunGesture.KeyModifiers);
            await UiWait.UntilAsync(() => !query.IsRunning);

            view.Completion.Should().BeNull();
            view.Editor.Text.Should().Be("SELECT 1;\ns");
            query.StatementResults.Should().NotBeEmpty("the key ran the text");

            window.KeyTextInput(" ");
            window.KeyTextInput("f");
            Dispatcher.UIThread.RunJobs();
            view.Completion.Should().NotBeNull();
            Press(window, SqlEditorFeature.RunCurrentStatementGesture.Key, (RawInputModifiers)SqlEditorFeature.RunCurrentStatementGesture.KeyModifiers);
            await UiWait.UntilAsync(() => !query.IsRunning);

            view.Completion.Should().BeNull();
            view.Editor.Text.Should().Be("SELECT 1;\ns f", "the run shortcut did not reach the window as Enter");
        }
        finally
        {
            _view?.Completion?.Close();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_space_after_FROM_offers_exactly_the_collections_and_the_picked_one_runs()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window, string.Empty);
            await query.LoadingCollections;
            var collections = await query.Database.GetCollectionsAsync();
            view.TextArea.Focus();

            window.KeyTextInput("SELECT * FROM ");
            Dispatcher.UIThread.RunJobs();

            var completion = view.Completion.Should().NotBeNull().And.Subject.As<CompletionWindow>();
            completion.StartOffset.Should().Be("SELECT * FROM ".Length);
            Words(completion).Should().Equal(collections.User.Concat(collections.System));
            collections.User.Should().Equal("café_2", "orders");
            collections.System.Should().Contain("$cols");

            Press(window, Key.Enter);
            view.Editor.Text.Should().Be("SELECT * FROM café_2");

            await query.RunAsync();
            query.StatementResults.Should().ContainSingle().Which.IsError.Should().BeFalse("the engine reads the name as it was written");
        }
        finally
        {
            _view?.Completion?.Close();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_dollar_after_FROM_offers_the_system_collections_and_an_at_sign_nothing()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window, "SELECT * FROM ");
            await query.LoadingCollections;
            var collections = await query.Database.GetCollectionsAsync();
            view.TextArea.Focus();
            view.Editor.CaretOffset = view.Editor.Document.TextLength;

            window.KeyTextInput("$");
            Dispatcher.UIThread.RunJobs();

            var completion = view.Completion.Should().NotBeNull().And.Subject.As<CompletionWindow>();
            Words(completion).Should().Equal(collections.System);
            window.KeyTextInput("c");
            window.KeyTextInput("o");
            Dispatcher.UIThread.RunJobs();
            Press(window, Key.Tab);
            view.Editor.Text.Should().Be("SELECT * FROM $cols");

            query.Text = "UPDATE ";
            Dispatcher.UIThread.RunJobs();
            view.Editor.CaretOffset = view.Editor.Document.TextLength;
            window.KeyTextInput("@");
            window.KeyTextInput("o");
            Dispatcher.UIThread.RunJobs();
            view.Completion.Should().BeNull("a parameter follows the @");
            Press(window, Key.Space, RawInputModifiers.Control);
            view.Completion.Should().BeNull();
        }
        finally
        {
            _view?.Completion?.Close();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Collections_load_on_the_tabs_worker_and_again_after_a_write()
    {
        var (shell, window) = await ShowAsync();
        var gate = new ManualResetEventSlim();
        try
        {
            var (query, _) = OpenQuery(shell, window, "INSERT INTO fresh VALUES {a: 1};");
            await query.LoadingCollections;
            Names(query).Should().Contain("orders").And.NotContain("fresh");

            // Held on the tab's worker, a load waits and leaves the UI thread free.
            _ = query.Worker!.RunAsync(gate.Wait);
            await query.Database.Worker.RunAsync(database => database.GetCollection("other").Insert(new BsonDocument { ["a"] = 1 }));
            var loading = query.LoadCollectionsAsync();
            Dispatcher.UIThread.RunJobs();
            loading.IsCompleted.Should().BeFalse();
            Names(query).Should().NotContain("other");
            gate.Set();
            await loading;
            Names(query).Should().Contain("other");

            await query.RunAsync();
            await query.LoadingCollections;
            Names(query).Should().Contain("fresh", "the INSERT created it");
        }
        finally
        {
            gate.Set();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_collections_are_the_committed_ones_not_those_of_an_open_transaction()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (query, _) = OpenQuery(shell, window, "BEGIN;\nINSERT INTO fresh VALUES {a: 1};");
            query.Database.Options.Connection.Should().Be(ConnectionType.Direct);
            await query.LoadingCollections;

            await query.RunAsync();
            await query.LoadingCollections;
            query.IsInTransaction.Should().BeTrue();
            Names(query).Should().NotContain("fresh", "$cols reads the header, which the create reaches on commit");

            query.Text = "COMMIT;";
            await query.RunAsync();
            await query.LoadingCollections;
            Names(query).Should().Contain("fresh");

            // The committed INSERT proves that the run reloaded the list.
            query.Text = "INSERT INTO kept VALUES {a: 1};\nBEGIN;\nINSERT INTO other VALUES {a: 1};\nROLLBACK;";
            var before = query.LoadingCollections;
            await query.RunAsync();
            query.LoadingCollections.Should().NotBeSameAs(before, "the run loads the collections again");
            await query.LoadingCollections;
            query.IsInTransaction.Should().BeFalse();
            Names(query).Should().Contain("kept").And.NotContain("other");

            query.Text = "BEGIN;\nDROP COLLECTION orders;";
            before = query.LoadingCollections;
            await query.RunAsync();
            query.LoadingCollections.Should().NotBeSameAs(before);
            await query.LoadingCollections;
            query.IsInTransaction.Should().BeTrue();
            Names(query).Should().Contain("orders", "the drop reaches the header on commit");

            query.Text = "ROLLBACK;";
            await query.RunAsync();
            await query.LoadingCollections;
            Names(query).Should().Contain("orders");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_dollar_dot_offers_the_fields_once_sampled_and_a_slow_sample_never_blocks_typing()
    {
        var (shell, window) = await ShowAsync();
        var gate = new ManualResetEventSlim();
        try
        {
            var (query, view) = OpenQuery(shell, window, "SELECT $ FROM orders WHERE ");
            await query.LoadingCollections;
            view.TextArea.Focus();
            view.Editor.CaretOffset = view.Editor.Document.TextLength;

            // The tab's worker is busy, so the sample waits while the typing goes on.
            _ = query.Worker!.RunAsync(gate.Wait);
            window.KeyTextInput("$");
            window.KeyTextInput(".");
            window.KeyTextInput("n");
            Dispatcher.UIThread.RunJobs();
            view.Editor.Text.Should().Be("SELECT $ FROM orders WHERE $.n");
            view.Completion.Should().BeNull("the sample has not come yet");

            gate.Set();
            await query.Completions.FieldsAsync("orders");
            await UiWait.UntilAsync(() => view.Completion is not null);

            var completion = view.Completion!;
            completion.StartOffset.Should().Be("SELECT $ FROM orders WHERE $.".Length);
            Words(completion).Should().Equal("name");
            Press(window, Key.Enter);
            view.Editor.Text.Should().Be("SELECT $ FROM orders WHERE $.name");

            window.KeyTextInput(" ");
            window.KeyTextInput("=");
            window.KeyTextInput(" ");
            window.KeyTextInput("$");
            window.KeyTextInput(".");
            Dispatcher.UIThread.RunJobs();
            Words(view.Completion.Should().NotBeNull().And.Subject.As<CompletionWindow>()).Should().Equal("_id", "name");
        }
        finally
        {
            gate.Set();
            _view?.Completion?.Close();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Fields_come_from_a_FROM_after_the_caret_both_after_a_dollar_dot_and_bare()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window, "SELECT  FROM orders");
            await query.LoadingCollections;
            view.TextArea.Focus();
            view.Editor.CaretOffset = "SELECT ".Length;

            window.KeyTextInput("$");
            window.KeyTextInput(".");
            Dispatcher.UIThread.RunJobs();
            await query.Completions.FieldsAsync("orders");
            await UiWait.UntilAsync(() => view.Completion is not null);
            Words(view.Completion!).Should().Equal("_id", "name");
            window.KeyTextInput("n");
            Dispatcher.UIThread.RunJobs();
            Press(window, Key.Enter);
            view.Editor.Text.Should().Be("SELECT $.name FROM orders");

            query.Text = "SELECT  FROM orders";
            Dispatcher.UIThread.RunJobs();
            view.Editor.CaretOffset = "SELECT ".Length;
            window.KeyTextInput("n");
            Dispatcher.UIThread.RunJobs();

            var completion = view.Completion.Should().NotBeNull().And.Subject.As<CompletionWindow>();
            var first = completion.CompletionList.CompletionData.OfType<SqlCompletionData>().First();
            (first.Text, first.Kind).Should().Be(("name", SqlCompletionKind.Field));
            Words(completion).Should().Contain("NOW", "the functions come after the fields");
            Press(window, Key.Enter);
            view.Editor.Text.Should().Be("SELECT name FROM orders");

            await query.RunAsync();
            query.StatementResults.Should().ContainSingle().Which.IsError.Should().BeFalse();
        }
        finally
        {
            _view?.Completion?.Close();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_FROM_name_across_the_look_ahead_limit_is_read_whole()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            // After $. the caret is at 9; the name starts 5 before caret + LookAhead and ends past it.
            const int caret = 9;
            var padding = new string('\n', caret + SqlCompletion.LookAhead - 5 - caret - "FROM ".Length);
            var (query, view) = OpenQuery(shell, window, "SELECT " + padding + "FROM orders_archive");
            await query.Database.Worker.RunAsync(database => database.GetCollection("orders_archive").Insert(new BsonDocument { ["archived"] = true }));
            await query.LoadCollectionsAsync();
            view.TextArea.Focus();
            view.Editor.CaretOffset = "SELECT ".Length;

            window.KeyTextInput("$");
            window.KeyTextInput(".");
            Dispatcher.UIThread.RunJobs();
            view.Editor.Text.IndexOf("orders_archive", StringComparison.Ordinal).Should().BeInRange(caret + SqlCompletion.LookAhead - 13, caret + SqlCompletion.LookAhead);
            SqlCompletion.At(view.Editor.Text, caret)!.Value.Collection.Should().Be("orders_archive");

            await query.Completions.FieldsAsync("orders_archive");
            await UiWait.UntilAsync(() => view.Completion is not null);
            Words(view.Completion!).Should().Equal("_id", "archived");
        }
        finally
        {
            _view?.Completion?.Close();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_field_sample_is_taken_once_on_the_tabs_worker_and_dropped_after_a_write()
    {
        var (shell, window) = await ShowAsync();
        var gate = new ManualResetEventSlim();
        try
        {
            var (query, _) = OpenQuery(shell, window, "INSERT INTO orders VALUES {fresh: 1};");
            await query.LoadingCollections;

            _ = query.Worker!.RunAsync(gate.Wait);
            var sample = query.Completions.FieldsAsync("orders");
            Dispatcher.UIThread.RunJobs();
            sample.IsCompleted.Should().BeFalse("the sample waits for the tab's worker");
            gate.Set();
            (await sample).Fields.Should().Equal("_id", "name");
            query.Completions.FieldsAsync("ORDERS").Should().BeSameAs(sample, "the sample is kept per tab");

            await query.RunAsync();
            await query.LoadingCollections;
            var after = query.Completions.FieldsAsync("orders");
            after.Should().NotBeSameAs(sample, "the write dropped the sample");
            (await after).Fields.Should().Contain("fresh");

            (await query.Completions.FieldsAsync("$cols")).Should().BeSameAs(SqlFieldSample.Empty, "system collections are never sampled");
        }
        finally
        {
            gate.Set();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Thousands_of_collections_open_with_only_the_rows_in_view_built()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window, string.Empty);
            await query.LoadingCollections;
            var names = Enumerable.Range(0, 5000).Select(i => $"c{i:D4}").ToList();
            query.Completions.SetCollections(SqlCompletionSource.Items(new DatabaseCollections(names, [])));
            view.TextArea.Focus();

            window.KeyTextInput("SELECT * FROM ");
            Dispatcher.UIThread.RunJobs();

            var completion = view.Completion.Should().NotBeNull().And.Subject.As<CompletionWindow>();
            completion.CompletionList.CompletionData.Should().HaveCount(5000);
            completion.CompletionList.ListBox!.GetRealizedContainers().Count().Should().BeInRange(1, 99);
        }
        finally
        {
            _view?.Completion?.Close();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    private static IEnumerable<string> Names(SqlEditorViewModel query) =>
        query.Completions.Collections.Select(item => item.Text);

    private static IEnumerable<string> Words(CompletionWindow completion) =>
        completion.CompletionList.CurrentList.Select(item => item.Text);

    private async Task<(MainWindowViewModel Shell, MainWindow Window)> ShowAsync()
    {
        var file = _folder.CreateDatabase("orders.db", null, "orders", "café_2");
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new SqlEditorFeature(null, confirmSave: SqlEditorPrompts.DontSave)]);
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

    /// <summary>Opens a SQL tab with the text on the open database, activates it and returns its view, whose completion window each test closes.</summary>
    private (SqlEditorViewModel Query, SqlEditorView View) OpenQuery(MainWindowViewModel shell, MainWindow window, string text)
    {
        var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, shell.Workspace.Databases[0].Node);
        query.Text = text;
        Dispatcher.UIThread.RunJobs();
        _view = window.GetVisualDescendants().OfType<SqlEditorView>().Single(view => view.DataContext == query);
        return (query, _view);
    }

    private static void Press(MainWindow window, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPress(key, modifiers, PhysicalKey.None, null);
        window.KeyRelease(key, modifiers, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }
}
