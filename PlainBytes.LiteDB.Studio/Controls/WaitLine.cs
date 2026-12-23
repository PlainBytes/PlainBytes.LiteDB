using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;

namespace PlainBytes.LiteDB.Studio.Controls;

/// <summary>
/// A wait in words, with the spinner of PlainBytesTheme before them. Put the words inside, and bind
/// IsVisible when they only show during the wait, or <see cref="IsWaiting"/> when they stay. The
/// words show at once, beside room for the spinner, which follows after <see cref="SpinnerDelay"/>,
/// so a short wait doesn't flash and the words don't move.
/// </summary>
public sealed class WaitLine : DockPanel
{
    /// <summary>How long a wait lasts before its spinner shows, as the PlainBytes app guide asks.</summary>
    public static readonly TimeSpan SpinnerDelay = TimeSpan.FromMilliseconds(300);

    public static readonly StyledProperty<bool> IsWaitingProperty =
        AvaloniaProperty.Register<WaitLine, bool>(nameof(IsWaiting), defaultValue: true);

    private readonly PathIcon _spinner = new() { Classes = { "spinner" }, IsVisible = false, VerticalAlignment = VerticalAlignment.Top };
    private readonly DispatcherTimer _timer = new() { Interval = SpinnerDelay };
    private bool _isAttached;

    public WaitLine()
    {
        // The words beside it say what runs.
        AutomationProperties.SetAccessibilityView(_spinner, AccessibilityView.Raw);
        Children.Add(_spinner);
        _timer.Tick += (_, _) =>
        {
            _timer.Stop();
            _spinner.Opacity = 1;
        };
    }

    /// <summary>Whether the words tell of a wait now. True by default.</summary>
    public bool IsWaiting
    {
        get => GetValue(IsWaitingProperty);
        set => SetValue(IsWaitingProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isAttached = true;
        Update();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _isAttached = false;
        Update();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsWaitingProperty || change.Property == IsVisibleProperty)
        {
            Update();
        }
    }

    private void Update()
    {
        if (!_isAttached || !IsWaiting || !IsVisible)
        {
            _timer.Stop();
            _spinner.IsVisible = false;
        }
        else if (!_spinner.IsVisible)
        {
            // Transparent, it keeps its room.
            _spinner.Opacity = 0;
            _spinner.IsVisible = true;
            _timer.Start();
        }
    }
}
