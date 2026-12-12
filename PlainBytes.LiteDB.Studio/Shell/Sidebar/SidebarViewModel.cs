using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Features;

namespace PlainBytes.LiteDB.Studio.Shell.Sidebar;

/// <summary>The sidebar column: the open databases and their collections.</summary>
public sealed partial class SidebarViewModel : ObservableObject
{
    private readonly Workspace _workspace;
    private readonly Func<SidebarNode, IReadOnlyList<MenuItemViewModel>> _contextFor;
    private readonly Func<SidebarNode, IAsyncRelayCommand?> _defaultFor;

    /// <param name="workspace">The open databases.</param>
    /// <param name="contextFor">The context menu items for a node.</param>
    /// <param name="defaultFor">The default action for a node, or null if it has none. Without it no node has one.</param>
    public SidebarViewModel(
        Workspace workspace,
        Func<SidebarNode, IReadOnlyList<MenuItemViewModel>> contextFor,
        Func<SidebarNode, IAsyncRelayCommand?>? defaultFor = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(contextFor);

        _workspace = workspace;
        _contextFor = contextFor;
        _defaultFor = defaultFor ?? (_ => null);
    }

    public string Header => "Databases";

    public ObservableCollection<DatabaseNodeViewModel> Databases => _workspace.Databases;

    /// <summary>The item selected in the tree: a <see cref="SidebarItemViewModel"/>, or null.</summary>
    [ObservableProperty]
    public partial object? SelectedItem { get; set; }

    /// <summary>The context menu items for the node, built when the menu opens.</summary>
    public IReadOnlyList<MenuItemViewModel> GetContext(SidebarNode node) => _contextFor(node);

    /// <summary>The node's default action, run by a double-click or Enter on the node, or null.</summary>
    public IAsyncRelayCommand? GetDefault(SidebarNode node)
    {
        ArgumentNullException.ThrowIfNull(node);

        return _defaultFor(node);
    }

    /// <summary>Runs the node's default action, as a double-click or Enter on the node does.</summary>
    /// <returns>False if the node has no default action; true once the action has run.</returns>
    public async Task<bool> RunDefaultAsync(SidebarNode node)
    {
        if (GetDefault(node) is not { } command)
        {
            return false;
        }

        await command.ExecuteAsync(null);
        return true;
    }
}
