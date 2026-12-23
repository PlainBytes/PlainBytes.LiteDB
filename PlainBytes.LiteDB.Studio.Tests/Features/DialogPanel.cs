using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;

namespace PlainBytes.LiteDB.Studio.Tests.Features;

internal static class DialogPanel
{
    /// <summary>The panel that PlainBytesTheme draws in a window with the dialog class.</summary>
    public static Border Of(Window dialog) =>
        dialog.GetVisualDescendants().OfType<Border>()
            .Single(border => border.TemplatedParent is HeaderedContentControl panel && panel.TemplatedParent == dialog);
}
