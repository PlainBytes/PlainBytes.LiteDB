using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio.Features.SystemCollections;

/// <summary>
/// Opens a $system collection in a read-only tab, from the sidebar context menu or by
/// double-clicking it: the default action of a system collection node. A collection already open
/// activates its tab.
/// </summary>
public sealed class SystemCollectionsFeature : IStudioFeature
{
    public const string OpenHeader = "Open system collection";

    public void Register(IStudioRegistrar registrar)
    {
        ArgumentNullException.ThrowIfNull(registrar);

        registrar.AddSidebarContext(IsSystemCollection, OpenHeader, OpenAsync, CanOpen, isDefault: true);
    }

    /// <summary>
    /// Activates the node's tab if one is open; otherwise opens one and loads it, unless the
    /// collection needs a parameter, which the tab asks for. The shell opens a new tab for every
    /// document, so the open one is found first.
    /// </summary>
    public static async Task OpenAsync(StudioContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CanOpen(context))
        {
            return;
        }

        var node = context.Node!;
        var shell = context.Shell;
        // System collection names ignore letter case, as in the engine.
        if (shell.Documents.OfType<SystemCollectionViewModel>().FirstOrDefault(open =>
                ReferenceEquals(open.Database, node.Database)
                && string.Equals(open.Name, node.Collection, StringComparison.OrdinalIgnoreCase)) is { } open)
        {
            shell.OpenDocument(open);
            return;
        }

        var tab = new SystemCollectionViewModel(node);
        shell.OpenDocument(tab);
        if (!shell.Documents.Contains(tab))
        {
            // The shell refused, for example while the database closes, and has shown why.
            return;
        }

        await tab.OpenAsync();
    }

    /// <summary>Whether the node is a system collection of an open database.</summary>
    public static bool CanOpen(StudioContext context) =>
        context?.Node is { Kind: SidebarNodeKind.SystemCollection, Collection: not null, Database.IsOpen: true };

    private static bool IsSystemCollection(SidebarNode node) => node.Kind == SidebarNodeKind.SystemCollection;
}
