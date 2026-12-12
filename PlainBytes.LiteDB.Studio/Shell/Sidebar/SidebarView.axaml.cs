using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace PlainBytes.LiteDB.Studio.Shell.Sidebar;

public partial class SidebarView : UserControl
{
    public SidebarView()
    {
        InitializeComponent();
        Tree.ContextRequested += OnContextRequested;
    }

    /// <summary>
    /// Selects the item and opens its context menu, built from the registered sidebar context
    /// items when it opens, so each item's canExecute is checked then.
    /// </summary>
    private void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (DataContext is not SidebarViewModel sidebar
            || (e.Source as Visual)?.FindAncestorOfType<TreeViewItem>(includeSelf: true) is not { } item
            || item.DataContext is not SidebarItemViewModel { Node: { } node } model)
        {
            return;
        }

        var entries = sidebar.GetContext(node);
        if (entries.Count == 0)
        {
            return;
        }

        sidebar.SelectedItem = model;
        var menu = new ContextMenu();
        foreach (var entry in entries)
        {
            menu.Items.Add(new MenuItem { Header = entry.Header, Command = entry.Command });
        }

        e.Handled = true;
        menu.Open(item);
    }
}
