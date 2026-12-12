using System.Windows.Input;
using Avalonia.Input;

namespace PlainBytes.LiteDB.Studio.Shell;

/// <summary>A menu or menu item built from the feature registrations.</summary>
public sealed class MenuItemViewModel(string header, ICommand? command = null, KeyGesture? gesture = null)
{
    public string Header { get; } = header;

    public ICommand? Command { get; } = command;

    public KeyGesture? Gesture { get; } = gesture;

    public List<MenuItemViewModel> Items { get; } = [];
}
