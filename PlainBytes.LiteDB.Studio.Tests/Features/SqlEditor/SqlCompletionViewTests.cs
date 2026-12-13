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

            window.KeyTextInput("$");
            window.KeyTextInput(".");
            window.KeyTextInput("c");
            Dispatcher.UIThread.RunJobs();
            view.Completion.Should().BeNull("a field follows the dot");
            Press(window, Key.Space, RawInputModifiers.Control);
            view.Completion.Should().BeNull();
            window.KeyTextInput("o");
            Press(window, Key.Enter);
            view.Editor.Text.Should().Be("SELECT $ FROM orders WHERE $.name = @in\n$.co\n");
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

    [Theory]
    [InlineData("SELECT 'abc", 9, true)]
    [InlineData("SELECT 'abc'", 12, false)]
    [InlineData("SELECT 'abc'", 7, false)]
    [InlineData("SELECT \"a b\" x", 10, true)]
    [InlineData("SELECT 1 -- a", 13, true)]
    [InlineData("SELECT 1 -- a\n", 14, false)]
    [InlineData("SELECT 1 -- a\nFROM x", 18, false)]
    [InlineData("SELECT 1 - 2", 12, false)]
    [InlineData("SEL", 3, false)]
    [InlineData("", 0, false)]
    public void Strings_and_comments_are_read_as_the_tokenizer_reads_them(string text, int caret, bool inside) =>
        SqlCompletion.IsInStringOrComment(text, caret).Should().Be(inside);

    [Fact]
    public void The_words_of_a_prefix_are_keywords_then_functions_in_any_case()
    {
        SqlCompletion.For("sel").Select(item => item.Text).Should().Equal("SELECT");
        SqlCompletion.For("co").Select(item => (item.Text, item.Kind)).Should().Equal(
            ("COLLECTION", SqlCompletionKind.Keyword),
            ("COMMIT", SqlCompletionKind.Keyword),
            ("COALESCE", SqlCompletionKind.Function),
            ("CONCAT", SqlCompletionKind.Function),
            ("COUNT", SqlCompletionKind.Function));
        SqlCompletion.For("$x").Should().BeEmpty();
        SqlCompletion.WordStart("SELECT ab", 9).Should().Be(7);
        SqlCompletion.WordStart("SELECT ", 7).Should().Be(7);
    }

    private static IEnumerable<string> Words(CompletionWindow completion) =>
        completion.CompletionList.CurrentList.Select(item => item.Text);

    private async Task<(MainWindowViewModel Shell, MainWindow Window)> ShowAsync()
    {
        var file = _folder.CreateDatabase("orders.db", null, "orders");
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new SqlEditorFeature()]);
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
