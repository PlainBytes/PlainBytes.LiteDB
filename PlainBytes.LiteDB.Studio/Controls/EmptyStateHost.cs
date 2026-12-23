using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;

namespace PlainBytes.LiteDB.Studio.Controls;

/// <summary>
/// Holds a data grid, first, and what shows over it, such as its empty state, which gets the room
/// below the grid's column heads.
/// </summary>
public sealed class EmptyStateHost : Panel
{
    protected override Size MeasureOverride(Size availableSize)
    {
        var desired = default(Size);
        foreach (var child in Children)
        {
            var heads = HeadsHeight(child);
            child.Measure(availableSize.Deflate(new Thickness(0, heads, 0, 0)));
            desired = new Size(Math.Max(desired.Width, child.DesiredSize.Width), Math.Max(desired.Height, child.DesiredSize.Height + heads));
        }

        return desired;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var child in Children)
        {
            child.Arrange(new Rect(finalSize).Deflate(new Thickness(0, HeadsHeight(child), 0, 0)));
        }

        return finalSize;
    }

    // The height to leave free above a child: only an empty state stays clear of the heads.
    private double HeadsHeight(Control child) =>
        child.Classes.Contains("empty") && Children.OfType<DataGrid>().FirstOrDefault() is { IsVisible: true, Columns.Count: > 0 } grid
            ? grid.GetVisualDescendants().OfType<DataGridColumnHeadersPresenter>().FirstOrDefault()?.DesiredSize.Height ?? 0
            : 0;
}
