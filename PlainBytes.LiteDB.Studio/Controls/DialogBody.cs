using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace PlainBytes.LiteDB.Studio.Controls;

/// <summary>
/// The body of a dialog of PlainBytesTheme, which scrolls when the dialog is as tall as the screen,
/// with the heading and the actions in view. A focused control comes into view with its focus ring,
/// and so does an error or a preview that appears.
/// </summary>
public sealed class DialogBody : ScrollViewer
{
    static DialogBody() => IsVisibleProperty.Changed.AddClassHandler<Control>(OnShown);

    public DialogBody() => Classes.Add("dialog-body");

    protected override Type StyleKeyOverride => typeof(ScrollViewer);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ContentProperty)
        {
            // On the content, as the presenter round it handles the request.
            (change.OldValue as Control)?.RemoveHandler(RequestBringIntoViewEvent, OnBringIntoView);
            (change.NewValue as Control)?.AddHandler(RequestBringIntoViewEvent, OnBringIntoView);
        }
    }

    private void OnBringIntoView(object? sender, RequestBringIntoViewEventArgs e) => e.TargetRect = e.TargetRect.Inflate(Padding.Top);

    private static void OnShown(Control control, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.NewValue is true
            && (control.Classes.Contains("error") || control.Classes.Contains("preview"))
            && control.FindAncestorOfType<DialogBody>() is not null)
        {
            // Once it has its place.
            Dispatcher.UIThread.Post(control.BringIntoView, DispatcherPriority.Background);
        }
    }
}
