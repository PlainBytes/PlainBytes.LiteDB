using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;

namespace PlainBytes.LiteDB.Studio.Tests;

/// <summary>Uses a segmented switch as a person does.</summary>
internal static class SwitchInput
{
    /// <summary>Clicks an option, at its place in the window.</summary>
    public static void Click(this TabStripItem option, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        Dispatcher.UIThread.RunJobs();
        var window = TopLevel.GetTopLevel(option).Should().BeAssignableTo<Window>().Subject;
        // The pointer finds what the last frame drew.
        for (int i = 0; i < 3; i++)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }

        var at = option.TranslatePoint(new Point(option.Bounds.Width / 2, option.Bounds.Height / 2), window)!.Value;
        var hit = window.InputHitTest(at) as Visual;
        ReferenceEquals(hit?.FindAncestorOfType<TabStripItem>(includeSelf: true), option).Should().BeTrue($"the pointer at {at} reaches {option.Content}, not {hit}");
        window.MouseDown(at, MouseButton.Left, modifiers);
        window.MouseUp(at, MouseButton.Left, modifiers);
        Dispatcher.UIThread.RunJobs();
    }
}
