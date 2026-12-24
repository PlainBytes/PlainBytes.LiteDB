using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;

namespace PlainBytes.LiteDB.Studio.Features.CollectionBrowser;

/// <summary>The rows the collection browser's toolbar lays its parts out in.</summary>
public enum BrowserToolbarLayout
{
    /// <summary>The view switch, the filter, the sort and the order switch on one row.</summary>
    OneRow,

    /// <summary>The view switch on the first row; the filter, the sort and the order switch on the second.</summary>
    TwoRows,

    /// <summary>The view switch, the filter, the sort and the order switch each on a row of their own.</summary>
    Stacked,
}

/// <summary>
/// Lays out the collection browser's toolbar. It takes exactly four children, in this order: the
/// Documents/Indexes switch, the filter box, the sort box and the order switch. Any other number
/// fails a debug assertion; in a release build the missing ones are treated as hidden, and any
/// past the fourth take no room. A hidden child takes no room and no spacing.
/// <para>
/// It picks the widest layout that fits the width it is measured with, from its children's own
/// sizes: the view switch and the order switch at their desired widths, the boxes at their MinWidths.
/// It keeps that layout for the arrange, so its height always holds every row it arranges. Beside
/// each other, the filter and the sort share the room left two to one, and neither gets less than
/// its MinWidth. Stacked, the boxes take the full width. The narrowest it fits is its widest
/// single part, the order switch, about 172px (196px of toolbar) today; narrower, that part
/// overflows.
/// </para>
/// </summary>
public sealed class BrowserToolbarPanel : Panel
{
    /// <summary>The space between the parts on a row.</summary>
    public static readonly StyledProperty<double> ColumnSpacingProperty =
        AvaloniaProperty.Register<BrowserToolbarPanel, double>(nameof(ColumnSpacing));

    /// <summary>The space between the rows.</summary>
    public static readonly StyledProperty<double> RowSpacingProperty =
        AvaloniaProperty.Register<BrowserToolbarPanel, double>(nameof(RowSpacing));

    static BrowserToolbarPanel()
    {
        AffectsMeasure<BrowserToolbarPanel>(ColumnSpacingProperty, RowSpacingProperty);
    }

    /// <inheritdoc cref="ColumnSpacingProperty"/>
    public double ColumnSpacing
    {
        get => GetValue(ColumnSpacingProperty);
        set => SetValue(ColumnSpacingProperty, value);
    }

    /// <inheritdoc cref="RowSpacingProperty"/>
    public double RowSpacing
    {
        get => GetValue(RowSpacingProperty);
        set => SetValue(RowSpacingProperty, value);
    }

    /// <summary>The layout of the last measure.</summary>
    public BrowserToolbarLayout Layout { get; private set; }

    /// <summary>The least width the one-row layout needs, as of the last measure.</summary>
    public double OneRowWidth { get; private set; }

    /// <summary>The least width the two-row layout needs, as of the last measure.</summary>
    public double TwoRowsWidth { get; private set; }

    // The finite width the last measure shared the boxes from, which the arrange shares them from
    // too; infinity when it was measured without a limit, so the arrange shares its own width.
    private double _measuredWidth = double.PositiveInfinity;

    private Control? SwitchItem => Shown(0);

    private Control? FilterItem => Shown(1);

    private Control? SortItem => Shown(2);

    private Control? OrderItem => Shown(3);

    protected override Size MeasureOverride(Size availableSize)
    {
        Debug.Assert(
            Children.Count == 4,
            $"The browser toolbar panel takes exactly four children, the view switch, the filter, the sort and the order switch, but has {Children.Count}.");

        var modes = SwitchItem;
        var filter = FilterItem;
        var sort = SortItem;
        var order = OrderItem;

        modes?.Measure(Size.Infinity);
        order?.Measure(Size.Infinity);
        var query = Gaps(filter, sort, order) + LeastWidth(filter) + LeastWidth(sort) + Desired(order).Width;
        TwoRowsWidth = query;
        OneRowWidth = Desired(modes).Width + query + Gaps(modes, filter ?? sort ?? order);

        var width = availableSize.Width;
        Layout = filter is null && sort is null && order is null ? BrowserToolbarLayout.OneRow
            : OneRowWidth <= width ? BrowserToolbarLayout.OneRow
            : TwoRowsWidth <= width ? BrowserToolbarLayout.TwoRows
            : BrowserToolbarLayout.Stacked;

        _measuredWidth = width;
        var rows = Rows(double.IsInfinity(width) ? OneRowWidth : width);
        foreach (var (item, itemWidth) in rows.SelectMany(row => row))
        {
            if (item == filter || item == sort)
            {
                item.Measure(new Size(itemWidth, double.PositiveInfinity));
            }
        }

        var height = rows.Sum(RowHeight) + (Math.Max(0, rows.Count - 1) * RowSpacing);
        return new Size(double.IsInfinity(width) ? OneRowWidth : width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        for (var index = 4; index < Children.Count; index++)
        {
            Children[index].Arrange(default);
        }

        // Never wider than a finite measure shared: an arrange width rounded up by a fraction of
        // a pixel would otherwise widen the boxes past the room they were measured in. After an
        // unlimited measure, the arrange width is the only width there is.
        var top = 0.0;
        foreach (var row in Rows(Math.Min(finalSize.Width, _measuredWidth)))
        {
            var height = RowHeight(row);
            var left = 0.0;
            foreach (var (item, width) in row)
            {
                item.Arrange(new Rect(left, top, width, height));
                left += width + ColumnSpacing;
            }

            top += height + RowSpacing;
        }

        return finalSize;
    }

    /// <summary>The rows of the current layout at <paramref name="width"/>: each part and the width it takes.</summary>
    private List<List<(Control Item, double Width)>> Rows(double width)
    {
        var modes = SwitchItem;
        var filter = FilterItem;
        var sort = SortItem;
        var order = OrderItem;
        var rows = new List<List<(Control, double)>>();

        void AddRow(params (Control? Item, double Width)[] parts)
        {
            var row = parts.Where(part => part.Item is not null).Select(part => (part.Item!, part.Width)).ToList();
            if (row.Count > 0)
            {
                rows.Add(row);
            }
        }

        if (Layout == BrowserToolbarLayout.Stacked)
        {
            AddRow((modes, Desired(modes).Width));
            AddRow((filter, width));
            AddRow((sort, width));
            AddRow((order, Desired(order).Width));
            return rows;
        }

        // The room the boxes share: what the row leaves after its fixed parts and gaps.
        var fixedParts = Layout == BrowserToolbarLayout.OneRow
            ? Desired(modes).Width + Gaps(modes, filter, sort, order)
            : Gaps(filter, sort, order);
        var (filterWidth, sortWidth) = Share(width - fixedParts - Desired(order).Width, filter, sort);
        if (Layout == BrowserToolbarLayout.OneRow)
        {
            AddRow((modes, Desired(modes).Width), (filter, filterWidth), (sort, sortWidth), (order, Desired(order).Width));
        }
        else
        {
            AddRow((modes, Desired(modes).Width));
            AddRow((filter, filterWidth), (sort, sortWidth), (order, Desired(order).Width));
        }

        return rows;
    }

    /// <summary>Shares <paramref name="room"/> two to one between the filter and the sort, each at least its MinWidth.</summary>
    private static (double Filter, double Sort) Share(double room, Control? filter, Control? sort)
    {
        if (filter is null || sort is null)
        {
            return (Math.Max(room, LeastWidth(filter)), Math.Max(room, LeastWidth(sort)));
        }

        var filterWidth = Math.Max(LeastWidth(filter), room * 2 / 3);
        var sortWidth = room - filterWidth;
        if (sortWidth < LeastWidth(sort))
        {
            sortWidth = LeastWidth(sort);
            filterWidth = Math.Max(LeastWidth(filter), room - sortWidth);
        }

        return (filterWidth, sortWidth);
    }

    private static double RowHeight(List<(Control Item, double Width)> row) => row.Max(part => part.Item.DesiredSize.Height);

    /// <summary>The spacing between the shown ones of <paramref name="items"/>: one less than there are.</summary>
    private double Gaps(params Control?[] items) => Math.Max(0, items.Count(item => item is not null) - 1) * ColumnSpacing;

    // A box's least width: its MinWidth and its margins.
    private static double LeastWidth(Control? control) =>
        control is null ? 0 : control.MinWidth + control.Margin.Left + control.Margin.Right;

    private Control? Shown(int index) => index < Children.Count && Children[index].IsVisible ? Children[index] : null;

    private static Size Desired(Control? control) => control?.DesiredSize ?? default;
}
