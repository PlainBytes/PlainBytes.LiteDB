using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Shell.Sidebar;

/// <summary>An open database: its file name, how it is open, and its collections in two groups.</summary>
public sealed class DatabaseNodeViewModel : SidebarItemViewModel
{
    /// <param name="database">The open database.</param>
    /// <param name="path">The database file's full, normalized path.</param>
    public DatabaseNodeViewModel(DatabaseService database, string path)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        Database = database;
        Path = path;
        Name = System.IO.Path.GetFileName(path);
        Node = new SidebarNode(SidebarNodeKind.Database, database);
        Marker = MarkerFor(database.Options);
        Collections = new GroupNodeViewModel("Collections", SidebarNodeKind.Collection, database) { IsExpanded = true };
        SystemCollections = new GroupNodeViewModel("System collections", SidebarNodeKind.SystemCollection, database);
        Children = [Collections, SystemCollections];
        IsExpanded = true;
    }

    public DatabaseService Database { get; }

    /// <summary>The full, normalized path, shown as the tooltip.</summary>
    public string Path { get; }

    /// <summary>The file name, shown as the item.</summary>
    public string Name { get; }

    public override SidebarNode Node { get; }

    /// <summary>How the database is open, in words, such as "read-only", or null for a plain direct connection.</summary>
    public string? Marker { get; }

    public bool HasMarker => Marker is not null;

    public override string AccessibleName => HasMarker ? $"{Name}, {Marker}" : Name;

    public GroupNodeViewModel Collections { get; }

    public GroupNodeViewModel SystemCollections { get; }

    public IReadOnlyList<GroupNodeViewModel> Children { get; }

    /// <summary>Shows the collections, each group sorted as given.</summary>
    public void SetCollections(DatabaseCollections collections)
    {
        ArgumentNullException.ThrowIfNull(collections);

        Collections.SetNames(collections.User);
        SystemCollections.SetNames(collections.System);
    }

    /// <summary>This item or one of its collections that shows <paramref name="node"/>, or null.</summary>
    public SidebarItemViewModel? Find(SidebarNode node)
    {
        ArgumentNullException.ThrowIfNull(node);

        if (!ReferenceEquals(node.Database, Database))
        {
            return null;
        }

        return node.Kind switch
        {
            SidebarNodeKind.Database => this,
            SidebarNodeKind.Collection => Collections.Items.FirstOrDefault(item => item.Node == node),
            SidebarNodeKind.SystemCollection => SystemCollections.Items.FirstOrDefault(item => item.Node == node),
            _ => null,
        };
    }

    private static string? MarkerFor(ConnectionOptions options)
    {
        var markers = new List<string>(2);
        if (options.ReadOnly)
        {
            markers.Add("read-only");
        }

        if (options.Connection == ConnectionType.Shared)
        {
            markers.Add("shared");
        }

        return markers.Count == 0 ? null : string.Join(", ", markers);
    }
}
