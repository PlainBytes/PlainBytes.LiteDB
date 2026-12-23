using Avalonia;
using Avalonia.Controls;

namespace PlainBytes.LiteDB.Studio.Controls;

/// <summary>
/// A field of PlainBytesTheme whose <see cref="TextBox"/> takes the height that its label, hint and
/// error leave, for an editor in a window that resizes. The theme's field class works on a
/// <see cref="StackPanel"/> alone, which gives each child only the height it asks for.
/// </summary>
public sealed class FillField : StackPanel
{
    public FillField() => Classes.Add("field");

    protected override Type StyleKeyOverride => typeof(StackPanel);

    protected override Size MeasureOverride(Size availableSize)
    {
        if (double.IsInfinity(availableSize.Height))
        {
            return base.MeasureOverride(availableSize);
        }

        var others = Children.Where(child => child is not TextBox).ToList();
        others.ForEach(child => child.Measure(new Size(availableSize.Width, double.PositiveInfinity)));
        var left = Math.Max(0, availableSize.Height - Taken());
        foreach (var box in Children.OfType<TextBox>())
        {
            box.Measure(new Size(availableSize.Width, left));
        }

        return new Size(
            Children.Max(child => child.DesiredSize.Width),
            Taken() + Children.OfType<TextBox>().Sum(box => box.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var left = Math.Max(0, finalSize.Height - Taken());
        var top = 0d;
        foreach (var child in Children.Where(child => child.IsVisible))
        {
            var height = child is TextBox ? left : child.DesiredSize.Height;
            child.Arrange(new Rect(0, top, finalSize.Width, height));
            top += height + Spacing;
        }

        return finalSize;
    }

    /// <summary>The height of everything but the text box, with the gaps.</summary>
    private double Taken() =>
        Children.Where(child => child is not TextBox).Sum(child => child.DesiredSize.Height)
        + (Spacing * Math.Max(0, Children.Count(child => child.IsVisible) - 1));
}
