using AwesomeAssertions;

namespace PlainBytes.LiteDB.Studio.Tests.Shell.Gallery;

/// <summary>The groups of style rules, by the restyle step that brings the Studio up to them.</summary>
public enum RuleGroup
{
    /// <summary>
    /// Rules the Studio meets and must keep meeting: the system accent, no Fluent blue and no
    /// Indigo, text colours, contrast, scroll bars and the splitter's layout.
    /// </summary>
    Holds,

    /// <summary>Step 12: buttons, inputs, choices, lists, tabs, type and focus.</summary>
    Controls,

    /// <summary>Step 13: popups, menus, dialogs, shadows and splitters.</summary>
    Overlays,
}

/// <summary>A broken style rule: the group it belongs to, and where and how it breaks.</summary>
public sealed record StyleViolation(RuleGroup Group, string Message)
{
    public override string ToString() => $"[{Group}] {Message}";
}

/// <summary>
/// The gallery families, screens and style rules that don't meet the PlainBytes.Ui guide yet, by
/// the step that brings them up to it. The set is strict: a pending entry must still fail, so an
/// entry can't outlive the work that meets it. Remove a step's entries as it lands.
/// </summary>
public static class StylePending
{
    // Step 12: buttons, inputs, choices, lists, tabs, type and focus.
    private static readonly HashSet<string> Controls =
    [
        "family Buttons",
        "family Choices",
        "family Lists",
        "screen main",
        "screen browser-grid",
        "screen browser-json",
        "screen browser-indexes",
        "screen sql",
        "screen files",
        "screen properties",
        "screen open-database",
        "screen create-database",
        "screen rebuild",
        "screen import",
        "screen export",
        "screen sql-plan",
        "screen system-collection",
        "screen files-image",
        "screen browser-confirm",
        "screen create-index",
        "screen json-insert",
        "screen json-edit",
        "screen name",
        "screen file-confirm",
        "screen metadata",
        "screen open-file-storage",
        "screen confirm-replace",
        "screen confirm-close",
        "screen confirm-save",
        "rule control corners",
        "rule focus ring corners",
        "rule type title",
        "rule type heading",
        "rule type subheading",
        "rule type body",
        "rule type code",
    ];

    // Step 13: popups, menus, dialogs, shadows and splitters.
    private static readonly HashSet<string> Overlays =
    [
        "family Lists",
        "family Popups",
        "family Splitters",
        "screen main",
        "screen browser-grid",
        "screen browser-json",
        "screen browser-indexes",
        "screen sql",
        "screen files",
        "screen properties",
        "screen files-image",
        "screen sql-plan",
        "screen system-collection",
        "rule overlay corners",
        "rule menu padding",
    ];

    /// <summary>Whether the target doesn't meet the group's rules yet.</summary>
    public static bool IsPending(string target, RuleGroup group) => group switch
    {
        RuleGroup.Controls => Controls.Contains(target),
        RuleGroup.Overlays => Overlays.Contains(target),
        _ => false,
    };

    /// <summary>
    /// Fails when the target breaks a rule of a group it isn't pending in, or meets every rule of
    /// a group it is pending in.
    /// </summary>
    public static void Verify(string target, IReadOnlyCollection<StyleViolation> violations)
    {
        var problems = new List<string>();
        foreach (var group in Enum.GetValues<RuleGroup>())
        {
            int found = violations.Count(v => v.Group == group);
            if (IsPending(target, group) && found == 0)
            {
                problems.Add($"{target} is pending {group} but meets its rules: remove it from StylePending");
            }
            else if (!IsPending(target, group) && found > 0)
            {
                problems.Add($"{target}: {found} {group} violations");
            }
        }

        problems.Should().BeEmpty();
    }

    /// <summary>Runs a rule's assertions; for a pending rule, asserts that they still fail.</summary>
    public static void Check(string target, RuleGroup group, Action rule)
    {
        if (!IsPending(target, group))
        {
            rule();
            return;
        }

        Exception? failure = null;
        try
        {
            rule();
        }
        catch (Exception e)
        {
            failure = e;
        }

        failure.Should().NotBeNull($"{target} is pending {group}, so it must still fail; it passes, so remove it from StylePending");
    }
}
