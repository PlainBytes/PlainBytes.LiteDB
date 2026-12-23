using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;

public sealed class SqlEditorResultViewTests : IDisposable
{
    private const string Mono = "JetBrains Mono";

    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task Explain_opens_in_the_plan_view_and_another_result_goes_back_to_the_view_before()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window);

            await RunAsync(query, "SELECT $ FROM orders;\nEXPLAIN SELECT $ FROM orders WHERE name = 'orders';");

            query.SelectedResult.Should().BeSameAs(query.StatementResults[1]);
            query.ResultViews.View.Should().Be(ResultView.Plan);
            query.ResultViews.HasPlan.Should().BeTrue();
            Named<ContentControl>(view, "Results").IsVisible.Should().BeFalse();
            Named<ContentControl>(view, "PlanHost").IsVisible.Should().BeTrue();

            var plan = view.GetVisualDescendants().OfType<ExplainPlanView>().Single();
            plan.IsEffectivelyVisible.Should().BeTrue();
            var lines = query.Plan!.Lines;
            lines.Should().Contain(new ExplainPlanLine(0, "collection", "orders"));
            lines.Should().Contain(new ExplainPlanLine(0, "index", string.Empty));
            lines.Should().Contain(line => line.Depth == 1 && line.Name == "name", "the index's keys sit one level in");
            lines.Should().Contain(line => line.Depth == 0 && line.Name == "filters");
            lines.Should().Contain(new ExplainPlanLine(0, "snapshot", "read"), "the engine's 'snaphost' shows spelt right");
            lines.Should().NotContain(line => line.Name == "snaphost");
            var texts = plan.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).ToList();
            texts.Should().Contain(text => text.Text == "collection").Which.FontFamily.Name.Should().Be(Mono);
            texts.Should().Contain(text => text.Text == "orders").Which.FontFamily.Name.Should().Be(Mono);

            query.SelectedResult = query.StatementResults[0];
            Dispatcher.UIThread.RunJobs();
            query.ResultViews.View.Should().Be(ResultView.Grid, "Plan does not apply to a SELECT, so the view before it returns");
            query.ResultViews.HasPlan.Should().BeFalse();
            query.Plan.Should().BeNull();
            Named<ContentControl>(view, "Results").IsVisible.Should().BeTrue();
            VisibleOptions(view).Should().Equal("Text", "Grid", "JSON");

            query.SelectedResult = query.StatementResults[1];
            Dispatcher.UIThread.RunJobs();
            query.ResultViews.View.Should().Be(ResultView.Plan);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Every_view_is_reachable_for_each_statements_result()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window);
            await RunAsync(query, "SELECT $ FROM orders;\nPRAGMA USER_VERSION;\nEXPLAIN SELECT $ FROM orders;");

            foreach (var result in query.StatementResults)
            {
                query.SelectedResult = result;
                Dispatcher.UIThread.RunJobs();
                var isExplain = result.Statement.Command == SqlCommand.Explain;
                var views = isExplain ? new[] { "Plan", "Grid", "JSON", "Text", "Plan" } : ["Grid", "JSON", "Text", "Grid"];

                foreach (var name in views)
                {
                    Choose(view, name);

                    var expected = name switch
                    {
                        "Grid" => ResultView.Grid,
                        "JSON" => ResultView.Json,
                        "Text" => ResultView.Text,
                        _ => ResultView.Plan,
                    };
                    query.ResultViews.View.Should().Be(expected, $"{name} is reachable for {result.CommandText}");
                    Named<ContentControl>(view, "Results").IsVisible.Should().Be(name is "Grid" or "JSON");
                    Named<TextBox>(view, "ResultText").IsEffectivelyVisible.Should().Be(name == "Text");
                    Named<ContentControl>(view, "PlanHost").IsEffectivelyVisible.Should().Be(name == "Plan");
                    if (name is "Grid" or "JSON")
                    {
                        query.Results.Mode.Should().Be(name == "Grid" ? DocumentResultsMode.Grid : DocumentResultsMode.Json);
                    }

                    VisibleOptions(view).Should().Equal(isExplain ? ["Text", "Plan", "Grid", "JSON"] : new[] { "Text", "Grid", "JSON" });
                    VisibleOptions(view, selectedOnly: true).Should().Equal(name);
                }
            }
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_switches_follow_the_view_models_and_a_tab_switch_changes_none()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window);
            VisibleOptions(view, selectedOnly: true).Should().BeEmpty("there is no result yet, so no switch shows");
            await RunAsync(query, "SELECT $ FROM orders;\nEXPLAIN SELECT $ FROM orders;");

            foreach (var (chosen, name) in new[] { (ResultView.Text, "Text"), (ResultView.Json, "JSON"), (ResultView.Plan, "Plan"), (ResultView.Grid, "Grid") })
            {
                query.ResultViews.View = chosen;
                Dispatcher.UIThread.RunJobs();
                VisibleOptions(view, selectedOnly: true).Should().Equal(name);
            }

            query.Results.Mode = DocumentResultsMode.Json;
            Dispatcher.UIThread.RunJobs();
            VisibleOptions(view, selectedOnly: true).Should().Equal("JSON");

            // Another tab opens on the grid, and each keeps its own view as they are switched.
            var (other, otherView) = OpenQuery(shell, window);
            await RunAsync(other, "SELECT $ FROM orders;");
            VisibleOptions(otherView, selectedOnly: true).Should().Equal("Grid");
            Choose(otherView, "Text");
            foreach (var document in new[] { query, other, query })
            {
                shell.OpenDocument(document);
                Dispatcher.UIThread.RunJobs();
                (query.ResultViews.View, query.Results.Mode).Should().Be((ResultView.Json, DocumentResultsMode.Json));
                (other.ResultViews.View, other.Results.Mode).Should().Be((ResultView.Text, DocumentResultsMode.Grid));
            }

            VisibleOptions(view, selectedOnly: true).Should().Equal("JSON");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    // The splitters can leave the results very narrow. The switches then stand under each other.
    [AvaloniaFact]
    public async Task The_switches_never_overlap_in_a_narrow_window()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window);
            await RunAsync(query, "EXPLAIN SELECT $ FROM orders;");
            foreach (var width in new[] { 1100, 700, 600 })
            {
                window.Width = width;
                foreach (var chosen in new[] { ResultView.Plan, ResultView.Text, ResultView.Grid })
                {
                    query.ResultViews.View = chosen;
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    var options = view.GetVisualDescendants().OfType<TabStripItem>().Where(option => option.IsEffectivelyVisible)
                        .Select(option => (option.Content, Bounds: new Rect(option.TranslatePoint(default, view)!.Value, option.Bounds.Size))).ToList();
                    options.Should().HaveCount(4);
                    foreach (var (name, bounds) in options)
                    {
                        options.Where(other => other.Content != name && other.Bounds.Intersect(bounds) is { Width: > 0.01, Height: > 0.01 })
                            .Should().BeEmpty($"nothing covers {name} with {chosen} at {width}px");
                    }
                }
            }
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    // Choosing a view hides the toolbar of the others. The focus moves to the chosen option in the
    // one that shows, or the keyboard would start again at the menu.
    [AvaloniaFact]
    public async Task The_focus_stays_on_the_chosen_view()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window);
            await RunAsync(query, "EXPLAIN SELECT $ FROM orders;");
            Option(view, "Plan").Focus(NavigationMethod.Tab);

            // The arrows choose as they move.
            foreach (var (key, name) in new[] { (Key.Left, "Text"), (Key.Right, "Plan"), (Key.Left, "Text") })
            {
                Press(window, key);
                ShouldBeOn(name);
            }

            // Tab reaches the first option of the other switch, which has none chosen, and Space chooses it.
            foreach (var (tab, first, choose, name) in new[]
            {
                (RawInputModifiers.None, "Grid", Key.Space, "Grid"),
                (RawInputModifiers.Shift, "Text", Key.Space, "Text"),
                (RawInputModifiers.None, "Grid", Key.Right, "JSON"),
                (RawInputModifiers.Shift, "Text", Key.Right, "Plan"),
                (RawInputModifiers.None, "Grid", Key.Right, "JSON"),
            })
            {
                Press(window, Key.Tab, tab);
                window.FocusManager!.GetFocusedElement().Should().BeSameAs(Option(view, first));
                Press(window, choose);
                ShouldBeOn(name);
            }

            Press(window, Key.Left);
            ShouldBeOn("Grid");

            Option(view, "Text").Click();
            ShouldBeOn("Text", ring: false);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        void ShouldBeOn(string name, bool ring = true)
        {
            var view = window.GetVisualDescendants().OfType<SqlEditorView>().Single();
            VisibleOptions(view, selectedOnly: true).Should().Equal(name);
            var option = Option(view, name);
            window.FocusManager!.GetFocusedElement().Should().BeSameAs(option, $"{name} was chosen");
            option.Classes.Contains(":focus-visible").Should().Be(ring, "the ring shows after a key alone");
        }
    }

    [AvaloniaFact]
    public async Task The_focus_leaves_a_plan_that_goes_away_and_stays_when_it_is_elsewhere()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window);
            await RunAsync(query, "SELECT $ FROM orders;\nEXPLAIN SELECT $ FROM orders;");
            Option(view, "Plan").Focus(NavigationMethod.Tab);
            query.SelectedResult = query.StatementResults[0];
            Dispatcher.UIThread.RunJobs();
            window.FocusManager!.GetFocusedElement().Should().BeSameAs(Option(view, "Grid"));

            await RunAsync(query, "EXPLAIN SELECT $ FROM orders;");
            window.FocusManager.GetFocusedElement().Should().BeSameAs(Option(view, "Plan"), "a run hides the toolbar until its result");

            // Back from Plan to Text, in the same toolbar.
            query.ResultViews.View = ResultView.Text;
            query.ResultViews.View = ResultView.Plan;
            Dispatcher.UIThread.RunJobs();
            Option(view, "Plan").Focus(NavigationMethod.Tab);
            await RunAsync(query, "SELECT $ FROM orders;\nEXPLAIN SELECT $ FROM orders;");
            query.SelectedResult = query.StatementResults[0];
            Dispatcher.UIThread.RunJobs();
            window.FocusManager.GetFocusedElement().Should().BeSameAs(Option(view, "Text"));

            foreach (var elsewhere in new Control[] { view.TextArea, Named<ListBox>(view, "StatementList"), Named<TextBox>(view, "ParametersBox") })
            {
                elsewhere.Focus();
                var focused = window.FocusManager.GetFocusedElement();
                focused.Should().NotBeNull();
                foreach (var chosen in new[] { ResultView.Grid, ResultView.Plan, ResultView.Text, ResultView.Json })
                {
                    query.SelectedResult = query.StatementResults[1];
                    query.ResultViews.View = chosen;
                    Dispatcher.UIThread.RunJobs();
                    window.FocusManager.GetFocusedElement().Should().BeSameAs(focused, $"{chosen} takes no focus from {elsewhere.Name}");
                    query.SelectedResult = query.StatementResults[0];
                    Dispatcher.UIThread.RunJobs();
                    window.FocusManager.GetFocusedElement().Should().BeSameAs(focused);
                }
            }
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_text_view_shows_the_values_as_json_in_mono_one_per_line_or_indented()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window);
            await RunAsync(query, "INSERT INTO orders VALUES {_id: 2, name: 'b'};\nSELECT $ FROM orders;");

            Choose(view, "Text");

            var text = Named<TextBox>(view, "ResultText");
            text.IsEffectivelyVisible.Should().BeTrue();
            text.FontFamily.Name.Should().Be(Mono);
            text.IsReadOnly.Should().BeTrue();
            text.TextWrapping.Should().Be(TextWrapping.NoWrap);
            text.Bounds.Height.Should().Be(((Control)text.GetVisualParent()!).Bounds.Height, "it fills the pane");
            var values = query.SelectedResult!.Values;
            text.Text.Should().Be(string.Join('\n', values.Select(value => JsonSerializer.Serialize(value))));
            text.Text!.Split('\n').Should().HaveCount(2, "one document per line");

            var indent = Named<CheckBox>(view, "IndentText");
            indent.IsEffectivelyVisible.Should().BeTrue();
            indent.IsChecked = true;
            Dispatcher.UIThread.RunJobs();
            query.IsTextIndented.Should().BeTrue();
            text.Text.Should().Be(ResultTextFormatter.Format(values, indented: true));
            text.Text!.Split('\n').Length.Should().BeGreaterThan(2);

            // The text follows the selected result while the Text view shows.
            query.SelectedResult = query.StatementResults[0];
            Dispatcher.UIThread.RunJobs();
            text.IsEffectivelyVisible.Should().BeFalse("an affected count has no values to show");
            query.ResultText.Should().BeEmpty();
            query.SelectedResult = query.StatementResults[1];
            Dispatcher.UIThread.RunJobs();
            query.ResultViews.View.Should().Be(ResultView.Text);
            text.Text.Should().Be(ResultTextFormatter.Format(values, indented: true));
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Parameters_bind_and_invalid_parameter_json_says_where_and_runs_nothing()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window);
            var box = Named<TextBox>(view, "ParametersBox");
            box.FontFamily.Name.Should().Be(Mono);
            box.PlaceholderText.Should().Be(SqlEditorViewModel.ParametersHintText);
            box.TextWrapping.Should().Be(TextWrapping.NoWrap);
            box.Bounds.Height.Should().Be(32, "it is one line tall until it holds more, not a text area");
            box.PlaceholderText.Should().EndWith("(not in INSERT … VALUES)", "INSERT … VALUES reads JSON, not expressions");

            box.Text = "[1]";
            Dispatcher.UIThread.RunJobs();
            query.ParametersText.Should().Be("[1]");
            await RunAsync(query, "SELECT {a: @0} INTO archive FROM orders;\nSELECT $ FROM archive WHERE a = @0;");
            query.RunError.Should().BeNull();
            query.StatementResults[0].AffectedCount.Should().Be(1);
            query.StatementResults[1].Values.Should().ContainSingle().Which["a"].Should().Be(new BsonValue(1));

            box.Text = "{\"name\": \"orders\"}";
            Dispatcher.UIThread.RunJobs();
            await RunAsync(query, "SELECT $ FROM orders WHERE name = @name;");
            query.StatementResults.Single().Values.Should().ContainSingle();

            query.ParametersText = "[1, }";
            await RunAsync(query, "INSERT INTO orders VALUES {a: 1};");

            query.RunError.Should().Be("Parameters are not valid JSON: unexpected `}` at line 1, column 5.");
            query.StatementResults.Should().BeEmpty();
            query.Status.Should().BeNull();
            var error = Named<TextBlock>(view, "RunErrorText");
            error.IsVisible.Should().BeTrue();
            error.Classes.Should().Contain("error");
            (await query.Database.Worker.RunAsync(database => database.GetCollection("orders").Count()))
                .Should().Be(1, "nothing ran");

            query.ParametersText = string.Empty;
            await RunAsync(query, "SELECT $ FROM orders;");
            query.RunError.Should().BeNull("the app stays usable");
            query.StatementResults.Single().Values.Should().ContainSingle();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    private async Task<(MainWindowViewModel Shell, MainWindow Window)> ShowAsync()
    {
        var file = _folder.CreateDatabase("orders.db", null, "orders");
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new SqlEditorFeature(static _ => Task.FromResult(true), confirmSave: SqlEditorPrompts.DontSave)]);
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

    private static (SqlEditorViewModel Query, SqlEditorView View) OpenQuery(MainWindowViewModel shell, MainWindow window)
    {
        var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, shell.Workspace.Databases[0].Node);
        Dispatcher.UIThread.RunJobs();
        var view = window.GetVisualDescendants().OfType<SqlEditorView>().Single(view => view.DataContext == query);
        return (query, view);
    }

    private static async Task RunAsync(SqlEditorViewModel query, string sql)
    {
        query.Text = sql;
        query.SelectionLength = 0;
        await query.RunAsync();
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Clicks the visible view option with this name.</summary>
    private static void Choose(SqlEditorView view, string name) => Option(view, name).Click();

    private static TabStripItem Option(SqlEditorView view, string name) =>
        view.GetVisualDescendants().OfType<TabStripItem>()
            .Single(option => option.IsEffectivelyVisible && Equals(option.Content, name));

    private static void Press(Window window, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPress(key, modifiers, PhysicalKey.None, null);
        window.KeyRelease(key, modifiers, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>The names of the view options that show, left to right.</summary>
    private static IEnumerable<string> VisibleOptions(SqlEditorView view, bool selectedOnly = false) =>
        view.GetVisualDescendants().OfType<TabStripItem>()
            .Where(option => option.IsEffectivelyVisible && (!selectedOnly || option.IsSelected))
            .OrderBy(option => option.TranslatePoint(default, view)!.Value.X)
            .Select(option => (string)option.Content!)
            .ToList();

    private static T Named<T>(SqlEditorView view, string name)
        where T : Control =>
        view.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);
}
