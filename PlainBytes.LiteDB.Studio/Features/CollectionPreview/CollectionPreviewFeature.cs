using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio.Features.CollectionPreview;

/// <summary>
/// Opens the first documents of a collection or a $system collection in a read-only tab, from the
/// sidebar context menu or by double-clicking the node. A collection already open activates its tab.
/// </summary>
public sealed class CollectionPreviewFeature : IStudioFeature
{
    public const string OpenHeader = "Open first 100 documents";

    public void Register(IStudioRegistrar registrar)
    {
        ArgumentNullException.ThrowIfNull(registrar);

        registrar.AddSidebarContext(IsCollection, OpenHeader, OpenAsync, isDefault: true);
    }

    /// <summary>Activates the node's preview tab if it is open; otherwise opens one and loads it.</summary>
    public static async Task OpenAsync(StudioContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Node is not { } node || !IsCollection(node))
        {
            return;
        }

        var shell = context.Shell;
        if (shell.Documents.OfType<CollectionPreviewViewModel>().FirstOrDefault(document => document.Node == node) is { } open)
        {
            shell.OpenDocument(open);
            return;
        }

        var preview = new CollectionPreviewViewModel(node);
        shell.OpenDocument(preview);
        if (!shell.Documents.Contains(preview))
        {
            // The shell refused, for example while the database closes, and has shown why.
            return;
        }

        await preview.LoadAsync();
    }

    private static bool IsCollection(SidebarNode node) =>
        node.Kind is SidebarNodeKind.Collection or SidebarNodeKind.SystemCollection;
}
