using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.VisualTree;
using AwesomeAssertions;

namespace PlainBytes.LiteDB.Studio.Tests;

/// <summary>Finds the spinners and empty states on show.</summary>
internal static class Waits
{
    public static List<PathIcon> Spinners(Visual root) =>
        root.GetVisualDescendants().OfType<PathIcon>().Where(icon => icon.Classes.Contains("spinner") && icon.IsEffectivelyVisible && icon.Opacity > 0).ToList();

    /// <summary>The titles of the empty states on show.</summary>
    public static List<string?> EmptyTitles(Visual root) =>
        root.GetVisualDescendants().OfType<StackPanel>().Where(panel => panel.Classes.Contains("empty") && panel.IsEffectivelyVisible)
            .Select(panel => panel.Children.OfType<TextBlock>().First().Text).ToList();

    /// <summary>
    /// Waits for the one spinner on show and checks that these words are beside it, and that a
    /// screen reader hears them once: from the text, not from the spinner.
    /// </summary>
    public static async Task SpinnerAsync(Visual root, string words)
    {
        await UiWait.UntilAsync(() => Spinners(root).Count > 0);
        var spinner = Spinners(root).Should().ContainSingle().Subject;
        var text = spinner.GetVisualParent()!.GetVisualDescendants().OfType<TextBlock>().Should().ContainSingle(t => t.IsEffectivelyVisible).Subject;
        (string.IsNullOrEmpty(text.Text) ? text.Inlines?.Text : text.Text).Should().Be(words);
        AutomationProperties.GetAccessibilityView(spinner).Should().Be(AccessibilityView.Raw);
        ControlAutomationPeer.CreatePeerForElement(text).IsControlElement().Should().BeTrue();
        ControlAutomationPeer.CreatePeerForElement(spinner).IsControlElement().Should().BeFalse();
    }
}
