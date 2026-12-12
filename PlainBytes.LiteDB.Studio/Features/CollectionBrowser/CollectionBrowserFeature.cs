using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio.Features.CollectionBrowser;

/// <summary>
/// Opens a collection in a browser tab, from the sidebar context menu or by double-clicking the
/// collection. A collection already open activates its tab.
/// </summary>
public sealed class CollectionBrowserFeature : IStudioFeature
{
    public const string OpenHeader = "Open collection";

    public void Register(IStudioRegistrar registrar)
    {
        ArgumentNullException.ThrowIfNull(registrar);

        registrar.AddSidebarContext(IsCollection, OpenHeader, OpenAsync, isDefault: true);
    }

    /// <summary>Activates the node's browser tab if it is open; otherwise opens one and loads its first page.</summary>
    public static async Task OpenAsync(StudioContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Node is not { } node || !IsCollection(node))
        {
            return;
        }

        var shell = context.Shell;
        if (shell.Documents.OfType<CollectionBrowserViewModel>().FirstOrDefault(document => document.Node == node) is { } open)
        {
            shell.OpenDocument(open);
            return;
        }

        var browser = new CollectionBrowserViewModel(node);
        shell.OpenDocument(browser);
        if (!shell.Documents.Contains(browser))
        {
            // The shell refused, for example while the database closes, and has shown why.
            return;
        }

        await browser.LoadAsync();
    }

    private static bool IsCollection(SidebarNode node) => node.Kind == SidebarNodeKind.Collection;
}
