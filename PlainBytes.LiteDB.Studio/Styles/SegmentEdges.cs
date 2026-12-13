using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace PlainBytes.LiteDB.Studio.Styles;

/// <summary>
/// Lets neighbouring segments share their 1px edge: each shown segment in a panel pulls the next
/// one over its right edge, except the last shown one, which keeps its own width. It counts shown
/// segments only, so hiding the last one, such as Plan beside Text, leaves no stray edge. A style
/// can't do this: :nth-last-child counts hidden children too.
/// </summary>
public static class SegmentEdges
{
    private static readonly Thickness Shared = new(0, 0, -1, 0);
    private static bool s_registered;

    /// <summary>Starts keeping every segment's margin; once for the app.</summary>
    public static void Register()
    {
        if (s_registered)
        {
            return;
        }

        s_registered = true;
        Visual.IsVisibleProperty.Changed.AddClassHandler<RadioButton>((segment, _) => Update(segment));
        Control.LoadedEvent.AddClassHandler<RadioButton>((segment, _) => Update(segment));
    }

    private static void Update(RadioButton changed)
    {
        if (!changed.Classes.Contains("segment") || changed.GetVisualParent() is not Panel panel)
        {
            return;
        }

        var segments = panel.Children.OfType<RadioButton>().Where(child => child.Classes.Contains("segment")).ToList();
        var last = segments.LastOrDefault(segment => segment.IsVisible);
        foreach (var segment in segments)
        {
            segment.SetCurrentValue(Layoutable.MarginProperty, segment == last ? default : Shared);
        }
    }
}
