using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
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
            VisibleRadios(view).Should().Equal("Text", "Grid", "JSON");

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

                    VisibleRadios(view).Should().Equal(isExplain ? ["Text", "Plan", "Grid", "JSON"] : new[] { "Text", "Grid", "JSON" });
                    VisibleRadios(view, checkedOnly: true).Should().Equal(name);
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

    /// <summary>Checks the visible view button with this name, as a click does.</summary>
    private static void Choose(SqlEditorView view, string name)
    {
        var button = view.GetVisualDescendants().OfType<RadioButton>()
            .Single(radio => radio.IsEffectivelyVisible && Equals(radio.Content, name));
        button.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>The names of the view buttons that show, left to right.</summary>
    private static IEnumerable<string> VisibleRadios(SqlEditorView view, bool checkedOnly = false) =>
        view.GetVisualDescendants().OfType<RadioButton>()
            .Where(radio => radio.IsEffectivelyVisible && (!checkedOnly || radio.IsChecked == true))
            .OrderBy(radio => radio.TranslatePoint(default, view)!.Value.X)
            .Select(radio => (string)radio.Content!)
            .ToList();

    private static T Named<T>(SqlEditorView view, string name)
        where T : Control =>
        view.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);
}
