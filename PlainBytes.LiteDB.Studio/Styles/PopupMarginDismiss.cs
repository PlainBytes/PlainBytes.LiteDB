using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;

namespace PlainBytes.LiteDB.Studio.Styles;

/// <summary>
/// Closes a popup on a press in the transparent margin its panel's shadow stands in
/// (Popups.axaml), as a press outside it does. On the desktop a popup is a window of its own,
/// margin included, so the press goes to the popup's window rather than to the window under it,
/// and Fluent's light dismiss never sees it. Popups in the window's overlay layer don't take the
/// pointer in the margin at all, so the press reaches the light-dismiss layer under them.
/// </summary>
public static class PopupMarginDismiss
{
    private static bool s_registered;

    /// <summary>Starts closing popups on a press in their margin; once for the app.</summary>
    public static void Register()
    {
        if (s_registered)
        {
            return;
        }

        s_registered = true;
        InputElement.PointerPressedEvent.AddClassHandler<PopupRoot>(OnPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    /// <summary>Whether a point in the popup host is in its panel's margin: outside the panel.</summary>
    public static bool IsInMargin(Control panel, Visual host, Point point) =>
        host.TranslatePoint(point, panel) is not { } inPanel || !new Rect(panel.Bounds.Size).Contains(inPanel);

    /// <summary>
    /// Closes the popup as a press outside it would: a menu's popup closes its whole menu, a
    /// context menu closes, and another popup closes when it closes on a press outside it.
    /// </summary>
    public static void Dismiss(Popup popup)
    {
        ArgumentNullException.ThrowIfNull(popup);
        if (popup.Child is ContextMenu contextMenu)
        {
            contextMenu.Close();
        }
        else if (popup.TemplatedParent is MenuItem item && item.GetLogicalAncestors().OfType<MenuBase>().LastOrDefault() is { } menu)
        {
            menu.Close();
        }
        else if (popup.IsLightDismissEnabled)
        {
            popup.Close();
        }
    }

    private static void OnPressed(PopupRoot root, PointerPressedEventArgs e)
    {
        if (root.Parent is Popup popup && root.Content is Control panel && IsInMargin(panel, root, e.GetPosition(root)))
        {
            e.Handled = true;
            Dismiss(popup);
        }
    }
}
