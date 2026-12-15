using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Shell;

/// <summary>
/// The splitters draw a 1px rule but take the pointer over 9px, over the panes either side: a
/// drag from either outer pixel of that area resizes the panes, and the pointer shows the resize
/// cursor for the direction.
/// </summary>
public class SplitterTests
{
    // A query tab fills the document pane, so the pane right of the splitter takes the pointer
    // where the splitter doesn't, as the sidebar's tree does on the left.
    [AvaloniaTheory]
    [InlineData(0.5)]
    [InlineData(8.5)]
    public async Task The_sidebar_splitter_drags_from_the_outer_pixels_of_its_grab_area(double offset)
    {
        using var folder = new TempFolder();
        var file = folder.CreateDatabase("orders.db", null, "orders");
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new SqlEditorFeature(null, confirmSave: SqlEditorPrompts.DontSave)]);
        var window = new MainWindow { DataContext = shell, Width = 1000, Height = 700 };
        try
        {
            window.Show();
            await shell.OpenAsync(new ConnectionOptions(file));
            shell.OpenDocument(SqlEditorFeature.DocumentKind, shell.Workspace.Databases[0].Node);
            Settle();
            var splitter = window.GetVisualDescendants().OfType<GridSplitter>()
                .Single(s => s.Parent is Grid grid && grid.ColumnDefinitions.Count == 3 && grid.ColumnDefinitions[0].Width.Value == 260);
            var grid = (Grid)splitter.Parent!;
            var sidebar = grid.ColumnDefinitions[0];
            double before = sidebar.ActualWidth;
            grid.ColumnDefinitions[1].ActualWidth.Should().Be(1);
            splitter.Bounds.Width.Should().Be(9);

            // The pane under the point takes the pointer once the splitter doesn't.
            var editor = window.GetVisualDescendants().OfType<SqlEditorView>().Single().Editor;
            var origin = splitter.TranslatePoint(default, window)!.Value;
            var start = new Point(origin.X + offset, editor.TranslatePoint(new Point(0, editor.Bounds.Height / 2), window)!.Value.Y);
            var pane = offset < 4.5 ? grid.Children[0] : grid.Children[2];
            splitter.IsHitTestVisible = false;
            Settle();
            window.InputHitTest(start).Should().BeAssignableTo<Visual>()
                .Which.GetSelfAndVisualAncestors().Should().Contain(pane);
            splitter.IsHitTestVisible = true;
            Settle();

            window.InputHitTest(start).Should().BeAssignableTo<Visual>()
                .Which.GetSelfAndVisualAncestors().Should().Contain(splitter);

            window.MouseMove(start);
            splitter.Cursor!.ToString().Should().Be(nameof(StandardCursorType.SizeWestEast));
            window.MouseDown(start, MouseButton.Left);
            window.MouseMove(start + new Point(25, 0));
            window.MouseMove(start + new Point(50, 0));
            window.MouseUp(start + new Point(50, 0), MouseButton.Left);
            Settle();

            sidebar.ActualWidth.Should().BeApproximately(before + 50, 1);
            grid.ColumnDefinitions[1].ActualWidth.Should().Be(1);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaTheory]
    [InlineData(GridResizeDirection.Columns, StandardCursorType.SizeWestEast)]
    [InlineData(GridResizeDirection.Rows, StandardCursorType.SizeNorthSouth)]
    public void A_splitter_shows_the_resize_cursor_for_its_direction(GridResizeDirection direction, StandardCursorType cursor)
    {
        var splitter = new GridSplitter { ResizeDirection = direction };
        var grid = new Grid();
        if (direction == GridResizeDirection.Columns)
        {
            grid.ColumnDefinitions = new ColumnDefinitions("*,1,*");
            Grid.SetColumn(splitter, 1);
        }
        else
        {
            grid.RowDefinitions = new RowDefinitions("*,1,*");
            Grid.SetRow(splitter, 1);
        }

        grid.Children.Add(splitter);
        var window = new Window { Width = 300, Height = 300, Content = grid };
        try
        {
            window.Show();
            Settle();
            var centre = splitter.TranslatePoint(new Point(splitter.Bounds.Width / 2, splitter.Bounds.Height / 2), window)!.Value;

            window.MouseMove(centre);

            splitter.Cursor!.ToString().Should().Be(cursor.ToString());
        }
        finally
        {
            window.Close();
        }
    }

    // Lays the window out and renders it, as hit testing reads the rendered scene.
    private static void Settle()
    {
        for (int i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        Dispatcher.UIThread.RunJobs();
    }
}
