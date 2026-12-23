using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace PlainBytes.LiteDB.Studio.Controls;

/// <summary>
/// What a dialog of PlainBytesTheme leaves to the app. It moves up when its content grows past the
/// bottom of the screen, such as with an error, and stays where it was dragged otherwise. And Enter in a choice, which
/// often has the focus first, activates the default button; Space chooses.
/// </summary>
public static class DialogSupport
{
    /// <summary>Whether a window has this. Controls.axaml turns it on for every dialog.</summary>
    public static readonly AttachedProperty<bool> IsOnProperty =
        AvaloniaProperty.RegisterAttached<Window, bool>("IsOn", typeof(DialogSupport));

    /// <summary>The height and scaling at the last resize, to tell a dialog that grew from one that shrank or changed screens.</summary>
    private static readonly AttachedProperty<(double Height, double Scaling)?> LastProperty =
        AvaloniaProperty.RegisterAttached<Window, (double Height, double Scaling)?>("Last", typeof(DialogSupport));

    static DialogSupport() => IsOnProperty.Changed.AddClassHandler<Window>((window, change) =>
    {
        window.Opened -= OnOpened;
        window.Resized -= OnResized;
        window.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);
        if (change.NewValue is true)
        {
            window.Opened += OnOpened;
            window.Resized += OnResized;
            window.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        }
    });

    public static bool GetIsOn(Window window) => window.GetValue(IsOnProperty);

    public static void SetIsOn(Window window, bool value) => window.SetValue(IsOnProperty, value);

    private static void OnOpened(object? sender, EventArgs e)
    {
        var window = (Window)sender!;
        window.SetValue(LastProperty, (window.ClientSize.Height, window.DesktopScaling));
        Place(window, (at, size, area) => new PixelPoint(
            Math.Max(area.X, Math.Min(at.X, area.Right - size.Width)),
            Math.Max(area.Y, Math.Min(at.Y, area.Bottom - size.Height))));
    }

    private static void OnResized(object? sender, WindowResizedEventArgs e)
    {
        var window = (Window)sender!;
        var last = window.GetValue(LastProperty);
        window.SetValue(LastProperty, (e.ClientSize.Height, window.DesktopScaling));

        // Less than a pixel is rounding, as after a move to a screen with another scaling.
        if (last is { } before && before.Scaling == window.DesktopScaling && e.Reason != WindowResizeReason.DpiChange && e.ClientSize.Height >= before.Height + 1)
        {
            Place(window, (at, size, area) => at.WithY(Math.Min(at.Y, Math.Max(area.Y, area.Bottom - size.Height))));
        }
    }

    private static void Place(Window window, Func<PixelPoint, PixelSize, PixelRect, PixelPoint> choose)
    {
        if (!window.IsVisible || (window.Screens.ScreenFromWindow(window) ?? window.Screens.Primary) is not { } screen)
        {
            return;
        }

        var place = choose(window.Position, PixelSize.FromSize(window.ClientSize, window.DesktopScaling), screen.WorkingArea);
        if (place != window.Position)
        {
            window.Position = place;
        }
    }

    private static void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e is { Key: Key.Enter, KeyModifiers: KeyModifiers.None, Source: RadioButton or CheckBox }
            && ((Window)sender!).GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button is { IsDefault: true, IsEffectivelyVisible: true }) is { } action)
        {
            e.Handled = true;
            if (action.IsEffectivelyEnabled)
            {
                ((IInvokeProvider)ControlAutomationPeer.CreatePeerForElement(action)).Invoke();
            }
        }
    }
}
