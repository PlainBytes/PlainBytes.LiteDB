namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// SQL editor tabs: File &gt; New query on the selected node's database, and Open SQL editor in
/// the context menu of a database, a collection or a $system collection. On a collection the tab
/// starts with a query for its first documents. Every action opens a new tab.
/// </summary>
public sealed class SqlEditorFeature : IStudioFeature
{
    public const string DocumentKind = "sql-editor";
    public const string Menu = "File";
    public const string Group = "query";
    public const string NewQueryHeader = "New query";
    public const string OpenHeader = "Open SQL editor";

    private int _count;

    public void Register(IStudioRegistrar registrar)
    {
        ArgumentNullException.ThrowIfNull(registrar);

        registrar.AddDocument(DocumentKind, Create);
        registrar.AddMenu(Menu, NewQueryHeader, NewQueryAsync, group: Group, canExecute: static context => context.Node is not null);
        registrar.AddSidebarContext(AppliesTo, OpenHeader, OpenAsync);
    }

    /// <summary>
    /// A new tab for the node's database. On a collection or a $system collection it starts with
    /// <see cref="SqlLanguage.SelectFirst"/>; on a database it starts empty.
    /// </summary>
    /// <exception cref="InvalidOperationException">There is no node to take the database from.</exception>
    public SqlEditorViewModel Create(StudioContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var node = context.Node ?? throw new InvalidOperationException("Select a database to open a query on.");
        var text = node.Kind is SidebarNodeKind.Collection or SidebarNodeKind.SystemCollection && node.Collection is { } collection
            ? SqlLanguage.SelectFirst(collection)
            : null;
        return new SqlEditorViewModel(node.Database, Interlocked.Increment(ref _count), text);
    }

    private static bool AppliesTo(SidebarNode node) => node.Kind is SidebarNodeKind.Database or SidebarNodeKind.Collection or SidebarNodeKind.SystemCollection;

    private static Task NewQueryAsync(StudioContext context)
    {
        if (context.Node is { } node)
        {
            context.Shell.OpenDocument(DocumentKind, new SidebarNode(SidebarNodeKind.Database, node.Database));
        }

        return Task.CompletedTask;
    }

    private static Task OpenAsync(StudioContext context)
    {
        context.Shell.OpenDocument(DocumentKind, context.Node);
        return Task.CompletedTask;
    }
}
