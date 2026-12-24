using Avalonia.Input;
using PlainBytes.LiteDB.Studio.Features.OpenDatabase;

namespace PlainBytes.LiteDB.Studio.Features.CloseTab;

/// <summary>
/// File &gt; Close tab: closes the active tab as its close button does, so a document that guards
/// its closing asks first. The button doesn't take the focus, so this is the keyboard's way.
/// </summary>
public sealed class CloseTabFeature : IStudioFeature
{
    public const string Header = "Close tab";
    public const string Group = "tab";

    /// <summary>Ctrl+W, or Cmd+W on macOS.</summary>
    public static KeyGesture Gesture { get; } = new(Key.W, OpenDatabaseFeature.CommandModifier);

    /// <summary>The shortcut as a tooltip shows it, such as "Ctrl W".</summary>
    public static string GestureText { get; } = Gesture.ToString("p", null).Replace('+', ' ');

    public void Register(IStudioRegistrar registrar)
    {
        ArgumentNullException.ThrowIfNull(registrar);

        registrar.AddMenu(
            OpenDatabaseFeature.Menu,
            Header,
            static context => context.Shell.ActiveDocument is { } document
                ? context.Shell.CloseDocumentAsync(document)
                : Task.CompletedTask,
            Gesture,
            Group,
            static context => context.Shell.ActiveDocument is not null);
    }
}
