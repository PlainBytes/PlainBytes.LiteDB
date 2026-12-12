using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio.Features.CollectionBrowser;

/// <summary>
/// Opens a collection in a browser tab, from the sidebar context menu or by double-clicking the
/// collection. A collection already open activates its tab. Also the <see cref="CollectionCommands"/>:
/// create a collection on a database node, rename or drop one on a collection node.
/// </summary>
public sealed class CollectionBrowserFeature : IStudioFeature
{
    public const string OpenHeader = "Open collection";

    private readonly IBrowserDialogs _dialogs;

    public CollectionBrowserFeature()
        : this(WindowBrowserDialogs.Instance)
    {
    }

    /// <param name="dialogs">The dialogs its commands and browsers show. Tests pass a fake.</param>
    public CollectionBrowserFeature(IBrowserDialogs dialogs)
    {
        ArgumentNullException.ThrowIfNull(dialogs);

        _dialogs = dialogs;
    }

    public void Register(IStudioRegistrar registrar)
    {
        ArgumentNullException.ThrowIfNull(registrar);

        var commands = new CollectionCommands(_dialogs);
        registrar.AddSidebarContext(IsCollection, OpenHeader, context => OpenAsync(context, _dialogs), isDefault: true);
        registrar.AddSidebarContext(IsCollection, CollectionCommands.RenameHeader, commands.RenameAsync, CollectionCommands.CanWrite);
        registrar.AddSidebarContext(IsCollection, CollectionCommands.DropHeader, commands.DropAsync, CollectionCommands.CanWrite);
        registrar.AddSidebarContext(IsDatabase, CollectionCommands.CreateHeader, commands.CreateAsync, CollectionCommands.CanWrite);
    }

    /// <summary>Activates the node's browser tab if it is open; otherwise opens one and loads its first page.</summary>
    public static Task OpenAsync(StudioContext context) => OpenAsync(context, WindowBrowserDialogs.Instance);

    /// <summary>Activates the node's browser tab if it is open; otherwise opens one that shows <paramref name="dialogs"/> and loads its first page.</summary>
    public static async Task OpenAsync(StudioContext context, IBrowserDialogs dialogs)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(dialogs);

        if (context.Node is not { } node || !IsCollection(node))
        {
            return;
        }

        var shell = context.Shell;
        // Collection names ignore letter case, as in the engine and the collection commands.
        if (shell.Documents.OfType<CollectionBrowserViewModel>().FirstOrDefault(document =>
                ReferenceEquals(document.Database, node.Database)
                && string.Equals(document.Collection, node.Collection, StringComparison.OrdinalIgnoreCase)) is { } open)
        {
            shell.OpenDocument(open);
            return;
        }

        var browser = new CollectionBrowserViewModel(node) { Dialogs = dialogs };
        shell.OpenDocument(browser);
        if (!shell.Documents.Contains(browser))
        {
            // The shell refused, for example while the database closes, and has shown why.
            return;
        }

        await browser.LoadAsync();
    }

    private static bool IsCollection(SidebarNode node) => node.Kind == SidebarNodeKind.Collection;

    private static bool IsDatabase(SidebarNode node) => node.Kind == SidebarNodeKind.Database;
}
