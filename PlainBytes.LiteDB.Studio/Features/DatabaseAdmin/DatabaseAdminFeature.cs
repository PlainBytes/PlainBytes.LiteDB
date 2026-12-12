using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;

/// <summary>
/// Database administration on a database node: "Show properties" opens the database's properties
/// tab, one per database, to edit its pragmas; "Run checkpoint" writes the log into the data file;
/// "Rebuild database…" rebuilds the file, optionally with a new password or collation, through
/// <see cref="DatabaseRebuilder"/>. The checkpoint and the rebuild are disabled on a read-only database.
/// </summary>
public sealed class DatabaseAdminFeature : IStudioFeature
{
    public const string PropertiesHeader = "Show properties";

    public const string CheckpointHeader = "Run checkpoint";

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

        registrar.AddSidebarContext(IsDatabase, PropertiesHeader, ShowPropertiesAsync, IsOpenDatabase);
        registrar.AddSidebarContext(IsDatabase, CheckpointHeader, CheckpointAsync, CanWrite);
        registrar.AddSidebarContext(IsDatabase, RebuildHeader, RebuildAsync, CanRebuild);
    }

    /// <summary>
    /// Activates the database's properties tab if one is open; otherwise opens one and reads the
    /// pragmas. The shell opens a new tab for every document, so the open one is found first.
    /// </summary>
    public static async Task ShowPropertiesAsync(StudioContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!IsOpenDatabase(context))
        {
            return;
        }

        var shell = context.Shell;
        var database = context.Node!.Database;
        if (shell.Documents.OfType<DatabasePropertiesViewModel>().FirstOrDefault(open => ReferenceEquals(open.Database, database)) is { } open)
        {
            shell.OpenDocument(open);

            // Read again, as another tab may have changed them, unless that would drop edits.
            if (!open.IsBusy && !open.HasUnsavedEdits)
            {
                await open.LoadAsync();
            }

            return;
        }

        var properties = new DatabasePropertiesViewModel(database);
        shell.OpenDocument(properties);
        if (!shell.Documents.Contains(properties))
        {
            // The shell refused, for example while the database closes, and has shown why.
            return;
        }

        await properties.LoadAsync();
    }

    /// <summary>Writes the log into the data file, on the database's worker.</summary>
    /// <exception cref="InvalidOperationException">The checkpoint failed; the message says why, in words.</exception>
    public static async Task CheckpointAsync(StudioContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CanWrite(context))
        {
            return;
        }

        try
        {
            await context.Node!.Database.Worker.RunAsync(database => database.Checkpoint());
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(DatabasePropertiesViewModel.DescribeCheckpointFailure(ex), ex);
        }
    }

    /// <summary>Whether the node is an open database.</summary>
    public static bool IsOpenDatabase(StudioContext context) =>
        context?.Node is { Kind: SidebarNodeKind.Database, Database.IsOpen: true };

    /// <summary>Whether the node is an open database that can be written.</summary>
    public static bool CanWrite(StudioContext context) =>
        IsOpenDatabase(context) && !context.Node!.Database.Options.ReadOnly;

    /// <summary>Whether the node is an open database that can be written, in the main window, which rebuilds it.</summary>
    public bool CanRebuild(StudioContext context) => CanWrite(context) && _rebuilderFor(context) is not null;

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
