using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Shell;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Shell;

/// <summary>
/// The splitters draw a 1px rule but take the pointer over 7px: a drag from either outer pixel
/// of that area resizes the panes, and the pointer shows the resize cursor for the direction.
/// </summary>
public class SplitterTests
{
    [AvaloniaTheory]
    [InlineData(0.5)]
    [InlineData(6.5)]
    public void The_sidebar_splitter_drags_from_the_outer_pixels_of_its_grab_area(double offset)
    {
        var window = new MainWindow { DataContext = new MainWindowViewModel([]), Width = 1000, Height = 700 };
        try
        {
            window.Show();
            Settle();
            var splitter = window.GetVisualDescendants().OfType<GridSplitter>()
                .Single(s => s.Parent is Grid grid && grid.ColumnDefinitions.Count == 3 && grid.ColumnDefinitions[0].Width.Value == 260);
            var grid = (Grid)splitter.Parent!;
            var sidebar = grid.ColumnDefinitions[0];
            double before = sidebar.ActualWidth;
            grid.ColumnDefinitions[1].ActualWidth.Should().Be(1);
            splitter.Bounds.Width.Should().Be(7);

            var origin = splitter.TranslatePoint(default, window)!.Value;
            var start = origin + new Point(offset, splitter.Bounds.Height / 2);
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
