using System.Collections.ObjectModel;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Shell.Sidebar;

/// <summary>A group of one database's collections, such as "Collections" or "System collections".</summary>
public sealed class GroupNodeViewModel(string header, SidebarNodeKind itemKind, DatabaseService database) : SidebarItemViewModel
{
    public string Header { get; } = header;

    public override string AccessibleName => Header;

    /// <summary>A group is not a node features act on.</summary>
    public override SidebarNode? Node => null;

    /// <summary>The collections, in the order given to <see cref="SetNames"/>.</summary>
    public ObservableCollection<CollectionNodeViewModel> Items { get; } = [];

    /// <summary>
    /// Shows these collection names, in this order. Items whose name stays keep their view model,
    /// so a selected collection stays selected.
    /// </summary>
    public void SetNames(IReadOnlyList<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);

        for (var index = 0; index < names.Count; index++)
        {
            var name = names[index];
            if (index < Items.Count && Items[index].Name == name)
            {
                continue;
            }

            var existing = -1;
            for (var later = index + 1; later < Items.Count; later++)
            {
                if (Items[later].Name == name)
                {
                    existing = later;
                    break;
                }
            }

            if (existing >= 0)
            {
                Items.Move(existing, index);
            }
            else
            {
                Items.Insert(index, new CollectionNodeViewModel(new SidebarNode(itemKind, database, name)));
            }
        }

        while (Items.Count > names.Count)
        {
            Items.RemoveAt(Items.Count - 1);
        }
    }
}
