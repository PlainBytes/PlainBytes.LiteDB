using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Controls.DocumentResults;

public class DocumentResultsViewTests
{
    [AvaloniaFact]
    public void It_renders_100_documents_and_switches_to_json()
    {
        var results = new DocumentResultsViewModel();
        results.Show(Enumerable.Range(1, 100).Select(i => (BsonValue)new BsonDocument
        {
            ["name"] = $"item {i}",
            ["_id"] = i,
            ["tags"] = new BsonArray { "a", i },
        }));
        var window = new Window
        {
            RequestedThemeVariant = ThemeVariant.Light,
            Width = 900,
            Height = 600,
            Content = new ContentControl { Content = results },
        };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var view = window.GetVisualDescendants().OfType<DocumentResultsView>().Single();
            var grid = view.GetVisualDescendants().OfType<DataGrid>().Single();
            grid.IsVisible.Should().BeTrue();
            grid.IsReadOnly.Should().BeTrue();
            grid.Columns.Select(column => column.Header).Should().Equal("_id", "name", "tags");
            grid.GetVisualDescendants().OfType<DataGridColumnHeader>()
                .Select(header => header.Content as string).Where(text => !string.IsNullOrEmpty(text))
                .Should().Equal("_id", "name", "tags");
            view.GetVisualDescendants().OfType<TextBlock>().Should().Contain(text => text.Text == "100 documents");

            // Only the visible rows are realized.
            var rows = grid.GetVisualDescendants().OfType<DataGridRow>().ToList();
            rows.Should().NotBeEmpty().And.HaveCountLessThan(100);
            var cells = grid.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).ToList();
            var id = cells.First(text => text.Text == "1");
            id.Classes.Should().Contain("mono");
            id.FontFamily.Name.Should().Contain("JetBrains Mono");
            cells.Single(text => text.Text == "item 1").Classes.Should().NotContain("mono");
            cells.Should().Contain(text => text.Text == "[\"a\",1]");

            var json = view.GetVisualDescendants().OfType<RadioButton>().Single(button => button.Content as string == "JSON");
            json.Classes.Should().Contain("segment");
            json.IsChecked = true;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            results.Mode.Should().Be(DocumentResultsMode.Json);
            grid.IsVisible.Should().BeFalse();
            var list = view.GetVisualDescendants().OfType<ListBox>().Single();
            list.IsVisible.Should().BeTrue();
            var blocks = list.GetVisualDescendants().OfType<SelectableTextBlock>().ToList();
            blocks.Should().NotBeEmpty().And.HaveCountLessThan(100);
            blocks[0].FontFamily.Name.Should().Contain("JetBrains Mono");
            JsonSerializer.Deserialize(blocks[0].Text!).Should().Be(results.Values[0]);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void New_results_replace_the_columns()
    {
        var results = new DocumentResultsViewModel();
        results.Show([new BsonDocument { ["_id"] = 1, ["a"] = 1 }]);
        var view = new DocumentResultsView { DataContext = results };
        var window = new Window { Content = view, Width = 600, Height = 400 };
        window.Show();
        try
        {
            var grid = view.GetVisualDescendants().OfType<DataGrid>().Single();
            grid.Columns.Select(column => column.Header).Should().Equal("_id", "a");

            results.Show([3, 4]);
            Dispatcher.UIThread.RunJobs();

            grid.Columns.Select(column => column.Header).Should().Equal(DocumentResultsViewModel.ValueColumn);
            view.GetVisualDescendants().OfType<TextBlock>().Should().Contain(text => text.Text == "2 values");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void The_table_has_no_box_and_no_zebra()
    {
        var results = new DocumentResultsViewModel();
        results.Show([new BsonDocument { ["_id"] = 1 }]);
        var view = new DocumentResultsView { DataContext = results };
        var window = new Window { RequestedThemeVariant = ThemeVariant.Light, Content = view, Width = 600, Height = 400 };
        window.Show();
        try
        {
            var grid = view.GetVisualDescendants().OfType<DataGrid>().Single();
            grid.BorderThickness.Should().Be(new Avalonia.Thickness(0));
            grid.GridLinesVisibility.Should().Be(DataGridGridLinesVisibility.Horizontal);
            grid.RowBackground.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.A.Should().Be(0);
            var header = grid.GetVisualDescendants().OfType<DataGridColumnHeader>().First(header => header.Content as string == "_id");
            header.FontSize.Should().Be((double)Avalonia.Application.Current!.FindResource("TypeLabelSize")!);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Selection_follows_both_modes_and_ctrl_c_copies_it()
    {
        var results = new DocumentResultsViewModel();
        results.Show(Enumerable.Range(1, 5).Select(i => (BsonValue)new BsonDocument { ["_id"] = i }));
        var view = new DocumentResultsView { DataContext = results };
        var window = new Window { Content = view, Width = 600, Height = 400 };
        window.Show();
        try
        {
            var grid = view.GetVisualDescendants().OfType<DataGrid>().Single();
            var list = view.GetVisualDescendants().OfType<ListBox>().Single();

            grid.SelectedItems.Add(results.Rows[1]);
            grid.SelectedItems.Add(results.Rows[3]);
            Dispatcher.UIThread.RunJobs();

            results.SelectedIndexes.Should().Equal(1, 3);

            results.Select([4]);
            Dispatcher.UIThread.RunJobs();
            grid.SelectedItems.Cast<DocumentRow>().Should().ContainSingle().Which.Index.Should().Be(4);
            results.IsJsonMode = true;
            Dispatcher.UIThread.RunJobs();
            list.Selection.SelectedIndexes.Should().Equal(4);
            results.IsGridMode = true;
            Dispatcher.UIThread.RunJobs();

            results.ClipboardWriter.Should().NotBeNull("the view writes to its window's clipboard");
            var copied = new List<string>();
            results.ClipboardWriter = text =>
            {
                copied.Add(text);
                return Task.CompletedTask;
            };

            grid.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.C, KeyModifiers = KeyModifiers.Control, Source = grid });
            results.IsJsonMode = true;
            Dispatcher.UIThread.RunJobs();
            list.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.C, KeyModifiers = KeyModifiers.Control, Source = list });
            await UiWait.UntilAsync(() => copied.Count == 2);

            copied.Should().AllSatisfy(text => JsonSerializer.Deserialize(text).Should().Be(results.Values[4]));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Double_clicking_a_cell_asks_to_edit_it_when_editable()
    {
        var results = new DocumentResultsViewModel();
        results.Show([new BsonDocument { ["_id"] = 1, ["name"] = "a" }]);
        var requests = new List<DocumentEditRequestedEventArgs>();
        results.EditRequested += (_, e) => requests.Add(e);
        var view = new DocumentResultsView { DataContext = results };
        var window = new Window { Content = view, Width = 600, Height = 400 };
        window.Show();
        try
        {
            var text = view.GetVisualDescendants().OfType<TextBlock>().First(block => block.Text == "a");
            DoubleTap(window, text);
            requests.Should().BeEmpty();

            results.IsReadOnly = false;
            DoubleTap(window, text);

            requests.Should().ContainSingle();
            requests[0].Column.Should().Be("name");
            requests[0].Row.Should().BeSameAs(results.Rows[0]);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Selected_rows_take_an_indigo_tint()
    {
        var results = new DocumentResultsViewModel();
        results.Show([new BsonDocument { ["_id"] = 1 }, new BsonDocument { ["_id"] = 2 }]);
        var view = new DocumentResultsView { DataContext = results };
        var window = new Window { RequestedThemeVariant = ThemeVariant.Light, Content = view, Width = 600, Height = 400 };
        window.Show();
        try
        {
            results.Select([0]);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var row = view.GetVisualDescendants().OfType<DataGridRow>().Single(row => row.DataContext == results.Rows[0]);
            var fill = row.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Rectangle>().Single(shape => shape.Name == "BackgroundRectangle").Fill;
            fill.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(Color.Parse("#5039F2"));
        }
        finally
        {
            window.Close();
        }
    }

    private static void DoubleTap(Window window, Control target)
    {
        var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, isPrimary: true);
        var press = new PointerEventArgs(InputElement.PointerPressedEvent, target, pointer, window, default, 0, PointerPointProperties.None, KeyModifiers.None);
        target.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, press));
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaTheory]
    [InlineData(DocumentResultsMode.Grid)]
    [InlineData(DocumentResultsMode.Json)]
    public void Replace_insert_and_remove_keep_the_selection_in_the_controls(DocumentResultsMode mode)
    {
        var (results, window, grid, list) = ShowDocuments(6, mode);
        try
        {
            SelectInControl(results, grid, list, 2, 3);
            results.SelectedIndexes.Should().Equal(2, 3);

            results.Replace(2, new BsonDocument { ["_id"] = 2, ["name"] = "changed" });
            Dispatcher.UIThread.RunJobs();
            ShouldSelect(results, grid, list, 2, 3);
            results.SelectedValues[0]["name"].AsString.Should().Be("changed");

            results.Replace(3, new BsonDocument { ["_id"] = 3, ["name"] = "again" });
            Dispatcher.UIThread.RunJobs();
            ShouldSelect(results, grid, list, 2, 3);

            // A new key shows everything again, and keeps the selection.
            results.Replace(2, new BsonDocument { ["_id"] = 2, ["extra"] = true });
            Dispatcher.UIThread.RunJobs();
            results.Columns.Should().Equal("_id", "name", "extra");
            ShouldSelect(results, grid, list, 2, 3);

            results.Insert(0, new BsonDocument { ["_id"] = 0, ["name"] = "first" });
            Dispatcher.UIThread.RunJobs();
            ShouldSelect(results, grid, list, 3, 4);
            results.Rows.Select(row => row.Index).Should().Equal(Enumerable.Range(0, 7));
            results.JsonEntries.Select(entry => entry.Index).Should().Equal(Enumerable.Range(0, 7));

            results.Remove(3);
            Dispatcher.UIThread.RunJobs();
            ShouldSelect(results, grid, list, 3);
            results.Count.Should().Be(6);
            results.Rows.Select(row => row.Index).Should().Equal(Enumerable.Range(0, 6));
            results.CountText.Should().Be("6 documents");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void The_hidden_control_takes_the_selection_when_the_mode_switches()
    {
        var (results, window, grid, list) = ShowDocuments(5, DocumentResultsMode.Grid);
        try
        {
            SelectInControl(results, grid, list, 1, 4);
            list.Selection.SelectedIndexes.Should().BeEmpty("only the visible control syncs");

            results.IsJsonMode = true;
            Dispatcher.UIThread.RunJobs();

            list.Selection.SelectedIndexes.Should().BeEquivalentTo([1, 4]);
            results.SelectedIndexes.Should().Equal(1, 4);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Selecting_5000_of_10000_values_in_the_json_list_is_quick()
    {
        var (results, window, _, list) = ShowDocuments(10_000, DocumentResultsMode.Json);
        try
        {
            Fastest(() => results.Select([]), () => results.Select(Enumerable.Range(0, 5_000)))
                .Should().BeLessThan(200, "selecting 5,000 from the view model");
            list.Selection.SelectedIndexes.Should().HaveCount(5_000);

            Fastest(() => results.Select([]), () => results.Select(Enumerable.Range(0, 5_000).Select(i => i * 2)))
                .Should().BeLessThan(1_000, "every other value, which the list stores as 5,000 ranges");
            list.Selection.SelectedIndexes.Should().HaveCount(5_000);

            Fastest(() => results.Select([]), () => list.Selection.SelectAll())
                .Should().BeLessThan(200, "selecting all in the list");
            results.SelectedIndexes.Should().HaveCount(10_000);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Selecting_all_10000_rows_in_the_grid_is_quick()
    {
        var (results, window, grid, _) = ShowDocuments(10_000, DocumentResultsMode.Grid);
        try
        {
            // Ctrl+A in the grid reaches the view model.
            Fastest(() => results.Select([]), grid.SelectAll).Should().BeLessThan(200, "selecting all in the grid");
            results.SelectedIndexes.Should().HaveCount(10_000);

            // A replace restores only the row the grid dropped.
            var round = 0;
            Fastest(() => { }, () => results.Replace(5_000, new BsonDocument { ["_id"] = 5_000, ["name"] = $"changed {round++}" }))
                .Should().BeLessThan(200, "restoring the selection after a replace");
            grid.SelectedItems.Count.Should().Be(10_000);

            results.Select([]);
            Dispatcher.UIThread.RunJobs();
            grid.SelectedItems.Count.Should().Be(0);

            // Selecting everything from the view model uses the grid's own select-all.
            Fastest(() => results.Select([]), () => results.Select(Enumerable.Range(0, 10_000)))
                .Should().BeLessThan(200, "selecting all from the view model");
            grid.SelectedItems.Count.Should().Be(10_000);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// The fastest of three runs of <paramref name="act"/> and the UI jobs it queues, in
    /// milliseconds, each after <paramref name="reset"/>, so JIT and machine load don't count.
    /// </summary>
    private static long Fastest(Action reset, Action act)
    {
        var fastest = long.MaxValue;
        for (var run = 0; run < 3; run++)
        {
            reset();
            Dispatcher.UIThread.RunJobs();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            act();
            Dispatcher.UIThread.RunJobs();
            fastest = Math.Min(fastest, watch.ElapsedMilliseconds);
        }

        return fastest;
    }

    [AvaloniaFact]
    public void F2_edits_the_current_row_not_the_first_selected()
    {
        var (results, window, grid, _) = ShowDocuments(5, DocumentResultsMode.Grid);
        var requests = new List<DocumentEditRequestedEventArgs>();
        results.EditRequested += (_, e) => requests.Add(e);
        results.IsReadOnly = false;
        try
        {
            grid.SelectedIndex = 3;
            Dispatcher.UIThread.RunJobs();
            grid.SelectedItems.Add(results.Rows[1]);
            Dispatcher.UIThread.RunJobs();
            results.SelectedIndexes.Should().Equal(1, 3);

            grid.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.F2, Source = grid });

            requests.Should().ContainSingle().Which.Row.Index.Should().Be(3);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void The_owner_can_add_toolbar_content()
    {
        var (results, window, _, _) = ShowDocuments(1, DocumentResultsMode.Grid);
        try
        {
            var view = window.GetVisualDescendants().OfType<DocumentResultsView>().Single();
            view.GetVisualDescendants().OfType<Button>().Where(button => button.GetType() == typeof(Button)).Should().BeEmpty();

            results.ToolbarContent = new Button { Content = "Refresh" };
            Dispatcher.UIThread.RunJobs();

            view.GetVisualDescendants().OfType<Button>().Should().ContainSingle(button => button.Content as string == "Refresh" && button.IsEffectivelyVisible);
        }
        finally
        {
            window.Close();
        }
    }

    private static (DocumentResultsViewModel Results, Window Window, DataGrid Grid, ListBox List) ShowDocuments(int count, DocumentResultsMode mode)
    {
        var results = new DocumentResultsViewModel { Mode = mode };
        results.Show(Enumerable.Range(0, count).Select(i => (BsonValue)new BsonDocument { ["_id"] = i, ["name"] = $"item {i}" }));
        var view = new DocumentResultsView { DataContext = results };
        var window = new Window { Content = view, Width = 600, Height = 400 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (results, window, view.GetVisualDescendants().OfType<DataGrid>().Single(), view.GetVisualDescendants().OfType<ListBox>().Single());
    }

    /// <summary>Selects in the visible control, as the user would.</summary>
    private static void SelectInControl(DocumentResultsViewModel results, DataGrid grid, ListBox list, params int[] indexes)
    {
        foreach (var index in indexes)
        {
            if (results.IsGridMode)
            {
                grid.SelectedItems.Add(results.Rows[index]);
            }
            else
            {
                list.Selection.Select(index);
            }
        }

        Dispatcher.UIThread.RunJobs();
    }

    private static void ShouldSelect(DocumentResultsViewModel results, DataGrid grid, ListBox list, params int[] indexes)
    {
        results.SelectedIndexes.Should().Equal(indexes);
        if (results.IsGridMode)
        {
            grid.SelectedItems.Cast<DocumentRow>().Select(row => row.Index).Should().BeEquivalentTo(indexes);
            grid.SelectedItems.Cast<DocumentRow>().Should().OnlyContain(row => results.Rows.Contains(row));
        }
        else
        {
            list.Selection.SelectedIndexes.Should().BeEquivalentTo(indexes);
        }
    }

}
