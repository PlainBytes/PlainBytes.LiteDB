using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;

/// <summary>
/// Database administration on a database node: "Rebuild database…" rebuilds the file, optionally
/// with a new password or collation, through <see cref="DatabaseRebuilder"/>. It is disabled on a
/// read-only database.
/// </summary>
public sealed class DatabaseAdminFeature : IStudioFeature
{
    public const string RebuildHeader = "Rebuild database…";

    private readonly IDatabaseAdminDialogs _dialogs;
    private readonly Func<StudioContext, DatabaseRebuilder?> _rebuilderFor;

    /// <summary>Shows the dialogs over the main window and keeps the recent files in the app data folder.</summary>
    public DatabaseAdminFeature()
        : this(WindowDatabaseAdminDialogs.Instance, new RecentFilesStore())
    {
    }

    /// <param name="dialogs">The dialogs it shows. Tests pass a fake.</param>
    /// <param name="recentFiles">Where a rebuilt file is recorded, without its password; null records nothing.</param>
    public DatabaseAdminFeature(IDatabaseAdminDialogs dialogs, RecentFilesStore? recentFiles)
    {
        ArgumentNullException.ThrowIfNull(dialogs);

        _dialogs = dialogs;
        _rebuilderFor = context => context.Shell is MainWindowViewModel shell ? new DatabaseRebuilder(shell, recentFiles) : null;
    }

    public void Register(IStudioRegistrar registrar)
    {
        ArgumentNullException.ThrowIfNull(registrar);

        registrar.AddSidebarContext(IsDatabase, RebuildHeader, RebuildAsync, CanRebuild);
    }

    /// <summary>Whether the node is an open database that can be written, in the main window, which rebuilds it.</summary>
    public bool CanRebuild(StudioContext context) =>
        context?.Node is { Kind: SidebarNodeKind.Database, Database: { IsOpen: true, Options.ReadOnly: false } }
        && _rebuilderFor(context) is not null;

    /// <summary>Shows the rebuild dialog for the node's database; the dialog runs the rebuild.</summary>
    public async Task RebuildAsync(StudioContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CanRebuild(context) || _rebuilderFor(context) is not { } rebuilder)
        {
            return;
        }

        var database = context.Node!.Database;
        await _dialogs.RebuildAsync(new RebuildViewModel(database, request => rebuilder.RebuildAsync(database, request)));
    }

    private static bool IsDatabase(SidebarNode node) => node.Kind == SidebarNodeKind.Database;
}
