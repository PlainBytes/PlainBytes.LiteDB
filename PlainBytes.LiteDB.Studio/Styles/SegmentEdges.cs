using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace PlainBytes.LiteDB.Studio.Styles;

/// <summary>
/// Marks the ends of each segmented switch: in a panel of segments, the first shown segment takes
/// the segment-first class and the last shown one segment-last, so their pieces of the track draw
/// its outer edges and corners. It counts shown segments only, so hiding the last one, such as
/// Plan beside Text, leaves the track closed. A style can't do this: :nth-child and
/// :nth-last-child count hidden children too.
/// </summary>
public static class SegmentEdges
{
    /// <summary>The class of the first shown segment of a panel.</summary>
    public const string First = "segment-first";

    /// <summary>The class of the last shown segment of a panel.</summary>
    public const string Last = "segment-last";

    private static bool s_registered;

    /// <summary>Starts keeping every segment's classes; once for the app.</summary>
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
        var first = segments.FirstOrDefault(segment => segment.IsVisible);
        var last = segments.LastOrDefault(segment => segment.IsVisible);
        foreach (var segment in segments)
        {
            Mark(segment, First, segment == first);
            Mark(segment, Last, segment == last);
        }
    }

    private static void Mark(RadioButton segment, string name, bool on)
    {
        if (on)
        {
            if (!segment.Classes.Contains(name))
            {
                segment.Classes.Add(name);
            }
        }
        else
        {
            segment.Classes.Remove(name);
        }
    }
}
