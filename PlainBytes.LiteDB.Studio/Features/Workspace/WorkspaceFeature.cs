namespace PlainBytes.LiteDB.Studio.Features.Workspace;

/// <summary>The built-in context menu items of an open database: Refresh and Close database.</summary>
public sealed class WorkspaceFeature : IStudioFeature
{
    public const string RefreshHeader = "Refresh";
    public const string CloseHeader = "Close database";

    public void Register(IStudioRegistrar registrar)
    {
        ArgumentNullException.ThrowIfNull(registrar);

        registrar.AddSidebarContext(IsDatabase, RefreshHeader, context =>
            context.Shell is IDatabaseWorkspace workspace && context.Node is { } node
                ? workspace.RefreshDatabaseAsync(node.Database)
                : Task.CompletedTask,
            HasWorkspace);
        registrar.AddSidebarContext(IsDatabase, CloseHeader, context =>
            context.Shell is IDatabaseWorkspace workspace && context.Node is { } node
                ? workspace.CloseDatabaseAsync(node.Database)
                : Task.CompletedTask,
            HasWorkspace);
    }

    private static bool IsDatabase(SidebarNode node) => node.Kind == SidebarNodeKind.Database;

    private static bool HasWorkspace(StudioContext context) => context.Shell is IDatabaseWorkspace;
}
