using CommunityToolkit.Mvvm.ComponentModel;
using PlainBytes.LiteDB.Studio.Features;

namespace PlainBytes.LiteDB.Studio.Shell.Sidebar;

/// <summary>An item in the sidebar tree: a database, a group of its collections, or a collection.</summary>
public abstract partial class SidebarItemViewModel : ObservableObject
{
    /// <summary>The node features see for this item, or null for an item that is not one, such as a group.</summary>
    public abstract SidebarNode? Node { get; }

    /// <summary>What a screen reader calls the item: all that it shows.</summary>
    public abstract string AccessibleName { get; }

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }
}
