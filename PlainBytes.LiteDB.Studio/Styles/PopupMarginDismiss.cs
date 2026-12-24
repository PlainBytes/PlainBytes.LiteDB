using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using AvaloniaEdit.CodeCompletion;

namespace PlainBytes.LiteDB.Studio.Styles;

/// <summary>
/// Closes the completion list and the suggestions of an auto-complete box on a press in the
/// transparent margin their shadow stands in (Popups.axaml), as a press outside them does. On the
/// desktop a popup is a window of its own, margin included, so the press goes to the popup's
/// window rather than to the window under it. PlainBytesTheme does this for its own panels. Popups
/// in the window's overlay layer don't take the pointer in the margin at all.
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

    private static void OnPressed(PopupRoot root, PointerPressedEventArgs e)
    {
        if (root.Parent is Popup popup
            && root.Content is Control panel
            && (panel is CompletionList || popup.TemplatedParent is AutoCompleteBox)
            && !new Rect(panel.Bounds.Size).Contains(e.GetPosition(panel)))
        {
            e.Handled = true;
            popup.Close();
        }
    }
}
