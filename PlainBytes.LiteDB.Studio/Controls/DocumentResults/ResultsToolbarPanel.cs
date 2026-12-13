using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;

namespace PlainBytes.LiteDB.Studio.Controls.DocumentResults;

/// <summary>
/// Lays out the results toolbar. It takes exactly three children, in this order: the count, the
/// owner's content and the Grid/JSON switch. Any other number fails a debug assertion; in a release
/// build the missing ones are treated as hidden, and any past the third take no room. A hidden
/// child takes no room and no spacing. When all three fit, they share one row: the count on the left,
/// the content and the switch on the right. When they don't, the count and the switch keep the
/// first row and the content takes a second row of its own, across the full width, where it can
/// wrap if it is a wrapping panel. So the owner's buttons never shrink under the switch.
/// </summary>
public sealed class ResultsToolbarPanel : Panel
{
    /// <summary>The space between the items on a row.</summary>
    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<ResultsToolbarPanel, double>(nameof(Spacing));

    /// <summary>The space between the two rows.</summary>
    public static readonly StyledProperty<double> RowSpacingProperty =
        AvaloniaProperty.Register<ResultsToolbarPanel, double>(nameof(RowSpacing));

    static ResultsToolbarPanel()
    {
        AffectsMeasure<ResultsToolbarPanel>(SpacingProperty, RowSpacingProperty);
    }

    /// <inheritdoc cref="SpacingProperty"/>
    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    /// <inheritdoc cref="RowSpacingProperty"/>
    public double RowSpacing
    {
        get => GetValue(RowSpacingProperty);
        set => SetValue(RowSpacingProperty, value);
    }

    /// <summary>Whether the content has a row of its own, as of the last measure.</summary>
    public bool IsWrapped { get; private set; }

    private Control? CountItem => Shown(0);

    private Control? ContentItem => Shown(1);

    private Control? SwitchItem => Shown(2);

    protected override Size MeasureOverride(Size availableSize)
    {
        Debug.Assert(
            Children.Count == 3,
            $"The results toolbar panel takes exactly three children, the count, the owner's content and the switch, but has {Children.Count}.");

        var count = CountItem;
        var content = ContentItem;
        var modes = SwitchItem;

        modes?.Measure(Size.Infinity);
        content?.Measure(Size.Infinity);
        count?.Measure(Size.Infinity);
        var switchSize = Desired(modes);
        var contentSize = Desired(content);
        var countSize = Desired(count);

        var oneRow = countSize.Width + contentSize.Width + switchSize.Width + Gaps(count, content, modes);
        IsWrapped = content is not null && oneRow > availableSize.Width;
        if (!IsWrapped)
        {
            // Leaves the count whatever the others don't take, as it gets when arranged.
            count?.Measure(availableSize.WithWidth(Math.Max(0, availableSize.Width - (oneRow - countSize.Width))));
            return new Size(Math.Min(oneRow, availableSize.Width), Math.Max(Desired(count).Height, Math.Max(contentSize.Height, switchSize.Height)));
        }

        count?.Measure(availableSize.WithWidth(Math.Max(0, availableSize.Width - switchSize.Width - Gaps(count, modes))));
        content!.Measure(availableSize.WithHeight(double.PositiveInfinity));
        var firstHeight = Math.Max(Desired(count).Height, switchSize.Height);
        return new Size(availableSize.Width, firstHeight + (firstHeight > 0 ? RowSpacing : 0) + content.DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        for (var index = 3; index < Children.Count; index++)
        {
            Children[index].Arrange(default);
        }

        var count = CountItem;
        var content = ContentItem;
        var modes = SwitchItem;

        if (!IsWrapped)
        {
            var right = ArrangeFromRight(new Rect(0, 0, finalSize.Width, finalSize.Height), modes, content);
            count?.Arrange(new Rect(0, 0, Math.Max(0, right), finalSize.Height));
            return finalSize;
        }

        var firstHeight = Math.Max(Desired(count).Height, Desired(modes).Height);
        var firstRight = ArrangeFromRight(new Rect(0, 0, finalSize.Width, firstHeight), modes);
        count?.Arrange(new Rect(0, 0, Math.Max(0, firstRight), firstHeight));
        var top = firstHeight + (firstHeight > 0 ? RowSpacing : 0);
        content!.Arrange(new Rect(0, top, finalSize.Width, Math.Max(0, finalSize.Height - top)));
        return finalSize;
    }

    /// <summary>
    /// Arranges <paramref name="items"/> at their desired widths from the right of <paramref name="row"/>,
    /// the first rightmost, and returns where the room left of them, less a gap, ends.
    /// </summary>
    private double ArrangeFromRight(Rect row, params Control?[] items)
    {
        var right = row.Right;
        foreach (var item in items)
        {
            if (item is null)
            {
                continue;
            }

            right -= item.DesiredSize.Width;
            item.Arrange(row.WithX(right).WithWidth(item.DesiredSize.Width));
            right -= Spacing;
        }

        return right;
    }

    /// <summary>The spacing between the shown ones of <paramref name="items"/>: one less than there are.</summary>
    private double Gaps(params Control?[] items) => Math.Max(0, items.Count(item => item is not null) - 1) * Spacing;

    private Control? Shown(int index) => index < Children.Count && Children[index].IsVisible ? Children[index] : null;

    private static Size Desired(Control? control) => control?.DesiredSize ?? default;
}
