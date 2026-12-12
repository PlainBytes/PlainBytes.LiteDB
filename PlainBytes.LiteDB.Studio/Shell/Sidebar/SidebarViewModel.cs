using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PlainBytes.LiteDB.Studio.Features;

namespace PlainBytes.LiteDB.Studio.Shell.Sidebar;

/// <summary>The sidebar column: the open databases and their collections.</summary>
public sealed partial class SidebarViewModel : ObservableObject
{
    private readonly Workspace _workspace;
    private readonly Func<SidebarNode, IReadOnlyList<MenuItemViewModel>> _contextFor;

    /// <param name="workspace">The open databases.</param>
    /// <param name="contextFor">The context menu items for a node.</param>
    public SidebarViewModel(Workspace workspace, Func<SidebarNode, IReadOnlyList<MenuItemViewModel>> contextFor)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(contextFor);

        _workspace = workspace;
        _contextFor = contextFor;
    }

    public string Header => "Databases";

    public ObservableCollection<DatabaseNodeViewModel> Databases => _workspace.Databases;

    /// <summary>The item selected in the tree: a <see cref="SidebarItemViewModel"/>, or null.</summary>
    [ObservableProperty]
    public partial object? SelectedItem { get; set; }

    /// <summary>The context menu items for the node, built when the menu opens.</summary>
    public IReadOnlyList<MenuItemViewModel> GetContext(SidebarNode node) => _contextFor(node);
}
