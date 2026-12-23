using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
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

            var json = view.GetVisualDescendants().OfType<TabStripItem>().Single(option => option.Content as string == "JSON");
            json.FindAncestorOfType<TabStrip>()!.Classes.Should().Contain("segmented");
            json.Click();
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

    // A row holds the whole document as text, so its name is only its number.
    [AvaloniaFact]
    public void A_json_row_is_named_by_its_number_which_follows_inserts_and_removals()
    {
        var results = new DocumentResultsViewModel { Mode = DocumentResultsMode.Json };
        results.Show([new BsonDocument { ["_id"] = 1 }, new BsonDocument { ["_id"] = 2 }]);
        var view = new DocumentResultsView { DataContext = results };
        var window = new Window { Content = view, Width = 600, Height = 400 };
        window.Show();
        try
        {
            Names().Should().Equal("Document 1", "Document 2");

            results.Insert(0, new BsonDocument { ["_id"] = 0 });
            Names().Should().Equal("Document 1", "Document 2", "Document 3");

            results.Remove(1);
            Names().Should().Equal("Document 1", "Document 2");

            results.Show([3, 4]);
            Names().Should().Equal("Value 1", "Value 2");
        }
        finally
        {
            window.Close();
        }

        IEnumerable<string> Names()
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var list = view.GetVisualDescendants().OfType<ListBox>().Single();
            return Enumerable.Range(0, list.ItemCount).Select(index => ControlAutomationPeer.CreatePeerForElement(list.ContainerFromIndex(index)!).GetName());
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
            header.FontSize.Should().Be((double)Avalonia.Application.Current!.FindResource("TypeAppLabelSize")!);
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
            results.Mode = DocumentResultsMode.Json;
            Dispatcher.UIThread.RunJobs();
            list.Selection.SelectedIndexes.Should().Equal(4);
            results.Mode = DocumentResultsMode.Grid;
            Dispatcher.UIThread.RunJobs();

            results.ClipboardWriter.Should().NotBeNull("the view writes to its window's clipboard");
            var copied = new List<string>();
            results.ClipboardWriter = text =>
            {
                copied.Add(text);
                return Task.CompletedTask;
            };

            grid.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.C, KeyModifiers = KeyModifiers.Control, Source = grid });
            results.Mode = DocumentResultsMode.Json;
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
    public void Selected_rows_take_the_selection_fill()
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
            window.TryFindResource("SurfaceSelectedBrush", window.ActualThemeVariant, out var tint).Should().BeTrue();
            var expected = (ISolidColorBrush)tint!;
            var actual = fill.Should().BeAssignableTo<ISolidColorBrush>().Subject;
            actual.Color.Should().Be(expected.Color);
            actual.Opacity.Should().Be(expected.Opacity);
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

            results.Mode = DocumentResultsMode.Json;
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
                .Should().BeLessThan(3_000, "every other value, which the list stores as 5,000 ranges");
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

    [AvaloniaFact]
    public void Columns_fit_a_sample_of_their_cells_and_keep_text_apart()
    {
        const int Long = 5_000;
        var longText = string.Join(' ', Enumerable.Repeat("a value much wider than the cap", 12));
        var values = Enumerable.Range(0, 10_000).Select(i => (BsonValue)new BsonDocument
        {
            ["_id"] = i,
            ["name"] = i switch
            {
                0 => "a",
                1 => "a longer name",
                700 => "the longest name in the sample",
                Long => longText,
                _ => $"n{i}",
            },
            ["note"] = i % 3 == 0 ? BsonValue.Null : "note",
        }).ToList();
        var results = new DocumentResultsViewModel();
        var view = new DocumentResultsView { DataContext = results };
        var window = new Window { RequestedThemeVariant = ThemeVariant.Light, Content = view, Width = 900, Height = 400 };
        window.Show();
        try
        {
            Fastest(() => results.Show([]), () =>
            {
                results.Show(values);
                window.UpdateLayout();
            }).Should().BeLessThan(3_000, "showing 10,000 rows and sizing their columns");
            var grid = view.GetVisualDescendants().OfType<DataGrid>().Single();
            grid.Columns.Select(column => column.Header).Should().Equal("_id", "name", "note");
            var padding = (Avalonia.Thickness)Avalonia.Application.Current!.FindResource("GridCellPadding")!;
            padding.Left.Should().BeGreaterThan(0);
            var header = grid.GetVisualDescendants().OfType<DataGridColumnHeader>().First(header => header.Content as string == "name");
            header.Padding.Should().Be(padding);

            ShouldKeepTextInsideCells(grid, padding);

            // The name column fits the longest name in the sample, not the longer one past it.
            var name = grid.Columns[1];
            var nameCell = CellText(grid, results.Rows[0], 1);
            name.Width.IsAbsolute.Should().BeTrue();
            name.CanUserResize.Should().BeTrue();
            name.ActualWidth.Should().BeGreaterThanOrEqualTo(TextWidth(nameCell, "the longest name in the sample") + padding.Left + padding.Right)
                .And.BeLessThanOrEqualTo(DocumentResultsView.MaxColumnWidth);
            var id = CellText(grid, results.Rows[0], 0);
            id.Classes.Should().Contain("mono");
            grid.Columns[0].ActualWidth.Should().BeGreaterThanOrEqualTo(TextWidth(id, "999") + padding.Left + padding.Right);

            // No room is kept for a sort icon: the _id column is about its content and padding wide.
            var idHeader = grid.GetVisualDescendants().OfType<DataGridColumnHeader>().First(header => header.Content as string == "_id")
                .GetVisualDescendants().OfType<TextBlock>().First();
            var idContent = Math.Max(TextWidth(id, "999"), TextWidth(idHeader, "_id"));
            grid.Columns[0].ActualWidth.Should().BeApproximately(idContent + padding.Left + padding.Right, 3);
            var widths = grid.Columns.Select(column => column.ActualWidth).ToList();

            grid.ScrollIntoView(results.Rows[700], name);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            CellText(grid, results.Rows[700], 1).TextLayout.TextLines[0].HasCollapsed.Should().BeFalse("the sample measured it");

            grid.ScrollIntoView(results.Rows[Long], name);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            grid.Columns.Select(column => column.ActualWidth).Should().Equal(widths, "columns don't grow as rows scroll in");
            var cut = CellText(grid, results.Rows[Long], 1);
            cut.Text.Should().Be(longText);
            cut.TextLayout.TextLines[0].HasCollapsed.Should().BeTrue("text wider than the cap is cut with an ellipsis");
            ShouldKeepTextInsideCells(grid, padding);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void A_wide_nested_result_sizes_quickly_and_the_same_columns_keep_their_widths()
    {
        var keys = Enumerable.Range(0, 200).Select(i => $"c{i:000}").ToList();

        // One array in every cell: the cost is in formatting it, not in building the test data.
        var items = new BsonArray(Enumerable.Range(0, 30).Select(n => (BsonValue)new BsonDocument { ["n"] = n, ["s"] = "ab" }));
        List<BsonValue> Page(int offset) => Enumerable.Range(offset, 1_200).Select(i =>
        {
            var document = new BsonDocument { ["_id"] = i };
            foreach (var key in keys)
            {
                document[key] = items;
            }

            return (BsonValue)document;
        }).ToList();
        var first = Page(0);
        var next = Page(1_200);
        var results = new DocumentResultsViewModel();
        var view = new DocumentResultsView { DataContext = results };
        var window = new Window { Content = view, Width = 900, Height = 400 };
        window.Show();
        try
        {
            Fastest(() => results.Show([]), () =>
            {
                results.Show(first);
                window.UpdateLayout();
            }).Should().BeLessThan(3_000, "showing and sizing 200 columns of nested arrays");
            var grid = view.GetVisualDescendants().OfType<DataGrid>().Single();
            grid.Columns.Should().HaveCount(201);
            grid.Columns[1].ActualWidth.Should().Be(DocumentResultsView.MaxColumnWidth, "the arrays are wider than the cap");

            grid.Columns[2].Width = new DataGridLength(123);
            var columns = grid.Columns.ToList();
            results.Show(next);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            // Sizing sets every column's width, so a kept width shows it didn't run.
            grid.Columns.Should().Equal(columns, "the same columns are not rebuilt");
            grid.Columns[2].ActualWidth.Should().Be(123, "the same columns are not sized again, so a dragged width survives");
            results.Rows[0].Value["_id"].AsInt32.Should().Be(1_200);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Each_column_is_at_least_as_wide_as_its_header()
    {
        // The headers differ in length and the values are short, so the headers set the widths.
        // The short header comes first: the probe measuring the long one after it must not keep
        // the short one's width.
        string[] headers = ["n", "a much longer header than the values"];
        var results = new DocumentResultsViewModel();
        results.Show(Enumerable.Range(0, 5).Select(i => (BsonValue)new BsonDocument { [headers[0]] = i, [headers[1]] = "x" }));
        var view = new DocumentResultsView { DataContext = results };
        var window = new Window { RequestedThemeVariant = ThemeVariant.Light, Content = view, Width = 900, Height = 400 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var grid = view.GetVisualDescendants().OfType<DataGrid>().Single();
            var padding = (Avalonia.Thickness)Avalonia.Application.Current!.FindResource("GridCellPadding")!;
            grid.Columns.Select(column => column.Header).Should().Equal(headers);
            foreach (var (header, index) in headers.Select((header, index) => (header, index)))
            {
                var text = HeaderText(grid, header);
                grid.Columns[index].ActualWidth.Should().BeGreaterThanOrEqualTo(
                    TextWidth(text, header) + padding.Left + padding.Right - 0.5, $"the {header} column shows its header in full");
            }

            grid.Columns[1].ActualWidth.Should().BeGreaterThan(grid.Columns[0].ActualWidth + 100, "the long header's column is the wider");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_grid_sized_while_empty_sizes_again_to_its_first_rows(bool insert)
    {
        // An empty page with known columns, such as a file storage before its first upload, then
        // rows: a next page of the same columns, or one document inserted, as when the first
        // document is added to an empty collection.
        const string Value = "a value much wider than its header";
        IReadOnlyList<string> columns = ["_id", "name"];
        var results = new DocumentResultsViewModel();
        results.Show([], columns);
        var view = new DocumentResultsView { DataContext = results };
        var window = new Window { RequestedThemeVariant = ThemeVariant.Light, Content = view, Width = 900, Height = 400 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var grid = view.GetVisualDescendants().OfType<DataGrid>().Single();
            grid.Columns.Select(column => column.Header).Should().Equal(columns);
            var empty = grid.Columns[1].ActualWidth;

            var rows = Enumerable.Range(0, 3).Select(i => (BsonValue)new BsonDocument { ["_id"] = i, ["name"] = i == 1 ? Value : "n" }).ToList();
            if (insert)
            {
                rows = [rows[1]];
                results.Insert(0, rows[0]);
            }
            else
            {
                results.Show(rows, columns);
            }

            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var padding = (Avalonia.Thickness)Avalonia.Application.Current!.FindResource("GridCellPadding")!;
            var wide = results.Rows.Single(row => row.Value["name"] == Value);
            var cell = CellText(grid, wide, 1);
            grid.Columns[1].ActualWidth.Should().BeGreaterThan(empty, "the rows are wider than the header alone")
                .And.BeGreaterThanOrEqualTo(TextWidth(cell, Value) + padding.Left + padding.Right - 0.5, "the column fits its widest value");
            cell.TextLayout.TextLines[0].HasCollapsed.Should().BeFalse();

            // Sized on its rows, the grid keeps a dragged width over the next page.
            grid.Columns[1].Width = new DataGridLength(123);
            results.Show(rows.Take(1).ToList(), columns);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            grid.Columns[1].ActualWidth.Should().Be(123, "a grid sized on rows is not sized again");
        }
        finally
        {
            window.Close();
        }
    }

    private static TextBlock HeaderText(DataGrid grid, string header) =>
        grid.GetVisualDescendants().OfType<DataGridColumnHeader>().First(shown => shown.Content as string == header)
            .GetVisualDescendants().OfType<TextBlock>().First();

    private static TextBlock CellText(DataGrid grid, DocumentRow row, int column) =>
        grid.GetVisualDescendants().OfType<DataGridRow>().Single(shown => shown.DataContext == row && shown.IsVisible)
            .GetVisualDescendants().OfType<DataGridCell>().Select(cell => cell.Content).OfType<TextBlock>()
            .Single(text => text.IsEffectivelyVisible && grid.Columns.IndexOf(DataGridColumn.GetColumnContainingElement(text)) == column);

    private static double TextWidth(TextBlock text, string value) =>
        new TextLayout(value, new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch), text.FontSize, null,
            letterSpacing: text.LetterSpacing).WidthIncludingTrailingWhitespace;

    /// <summary>
    /// Every shown cell's text lies inside its cell less the padding, and the texts of neighbouring
    /// cells are at least the padding apart.
    /// </summary>
    private static void ShouldKeepTextInsideCells(DataGrid grid, Avalonia.Thickness padding)
    {
        var rows = grid.GetVisualDescendants().OfType<DataGridRow>().Where(row => row.IsEffectivelyVisible).ToList();
        rows.Should().NotBeEmpty();
        foreach (var row in rows)
        {
            var texts = new List<(double Left, double Right)>();
            // A recycled cell can keep text that is no longer drawn.
            foreach (var cell in row.GetVisualDescendants().OfType<DataGridCell>()
                         .Where(cell => cell.IsEffectivelyVisible && cell.Bounds.Width > 0 && cell.Content is TextBlock { IsEffectivelyVisible: true } text && text.GetVisualParent() is not null))
            {
                var text = (TextBlock)cell.Content!;
                var cellLeft = cell.TranslatePoint(default, grid)!.Value.X;
                var textLeft = text.TranslatePoint(default, grid)!.Value.X;
                var textRight = textLeft + Math.Max(text.Bounds.Width, text.TextLayout.WidthIncludingTrailingWhitespace);
                textLeft.Should().BeGreaterThanOrEqualTo(cellLeft + padding.Left - 0.5, "text starts after the cell's padding");
                textRight.Should().BeLessThanOrEqualTo(cellLeft + cell.Bounds.Width - padding.Right + 0.5, "text ends before the cell's padding");
                texts.Add((textLeft, textRight));
            }

            texts.Should().HaveCount(3, "each row shows its three cells");
            texts.Sort();
            for (var index = 1; index < texts.Count; index++)
            {
                (texts[index].Left - texts[index - 1].Right).Should().BeGreaterThanOrEqualTo(padding.Left + padding.Right - 0.5, "neighbouring texts keep apart");
            }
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
