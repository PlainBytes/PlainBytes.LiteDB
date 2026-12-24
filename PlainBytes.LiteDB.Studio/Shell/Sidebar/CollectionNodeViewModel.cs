using PlainBytes.LiteDB.Studio.Features;

namespace PlainBytes.LiteDB.Studio.Shell.Sidebar;

/// <summary>A collection or a $system collection of an open database.</summary>
public sealed class CollectionNodeViewModel(SidebarNode node) : SidebarItemViewModel
{
    public override SidebarNode Node { get; } = node;

    public string Name => Node.Collection ?? string.Empty;

    public override string AccessibleName => Name;
}
