using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace PlainBytes.LiteDB.Studio.Shell.Sidebar;

public partial class SidebarView : UserControl
{
    public SidebarView()
    {
        InitializeComponent();
        Tree.ContextRequested += OnContextRequested;
        Tree.DoubleTapped += OnDoubleTapped;
        Tree.AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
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

    /// <summary>Runs the double-clicked node's default action, if it has one.</summary>
    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if ((e.Source as Visual)?.FindAncestorOfType<TreeViewItem>(includeSelf: true) is { DataContext: SidebarItemViewModel model }
            && RunDefault(model))
        {
            e.Handled = true;
        }
    }

    /// <summary>Runs the selected node's default action on Enter, if it has one, before the tree handles the key.</summary>
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter
            && e.KeyModifiers == KeyModifiers.None
            && DataContext is SidebarViewModel { SelectedItem: SidebarItemViewModel model }
            && RunDefault(model))
        {
            e.Handled = true;
        }
    }

    private bool RunDefault(SidebarItemViewModel model)
    {
        if (DataContext is not SidebarViewModel sidebar
            || model.Node is not { } node
            || sidebar.GetDefault(node) is not { } command)
        {
            return false;
        }

        sidebar.SelectedItem = model;

        // The shell's command shows what the action throws in the error banner.
        command.Execute(null);
        return true;
    }
}
