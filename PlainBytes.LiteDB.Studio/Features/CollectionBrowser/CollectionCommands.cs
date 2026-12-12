using System.Globalization;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.CollectionBrowser;

/// <summary>
/// The sidebar's collection commands: create a collection on a database node, and rename or drop
/// one on a collection node. Each writes on the database's worker, is disabled on a read-only
/// database, and reads the sidebar again when it is done. A name the engine would refuse, or one
/// already taken, keeps the name dialog open with the reason. Dropping a collection closes its
/// browser tabs; renaming one points them at the new name.
/// </summary>
public sealed class CollectionCommands
{
    public const string CreateHeader = "Create collection…";
    public const string RenameHeader = "Rename collection…";
    public const string DropHeader = "Drop collection…";

    private readonly IBrowserDialogs _dialogs;

    public CollectionCommands(IBrowserDialogs dialogs)
    {
        ArgumentNullException.ThrowIfNull(dialogs);

        _dialogs = dialogs;
    }

    /// <summary>The message for a name another collection already has. Names ignore letter case.</summary>
    public static string TakenMessage(string name) =>
        $"A collection named {name} already exists. Collection names ignore letter case.";

    /// <summary>The message for a rename to the same name, or one that differs only in letter case.</summary>
    public static string SameNameMessage(string name) =>
        $"Type a name other than {name}. Collection names ignore letter case, so a change of case alone isn't a new name.";

    /// <summary>The message for a collection that went away while the dialog was open.</summary>
    public static string GoneMessage(string name) => $"The collection {name} is no longer in the database.";

    /// <summary>The drop question, naming the collection and how many documents it holds.</summary>
    public static string DropMessage(string name, long count) => count switch
    {
        0 => $"Drop the collection {name}? It holds no documents. This can't be undone.",
        1 => $"Drop the collection {name} and its 1 document? This can't be undone.",
        _ => string.Create(CultureInfo.InvariantCulture, $"Drop the collection {name} and its {count:N0} documents? This can't be undone."),
    };

    /// <summary>Whether the node's database can be written to: not opened read-only.</summary>
    public static bool CanWrite(StudioContext context) => context?.Node is { } node && !node.Database.Options.ReadOnly;

    /// <summary>Asks for a name and creates an empty collection with it.</summary>
    public async Task CreateAsync(StudioContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Node is not { Kind: SidebarNodeKind.Database } node || !CanWrite(context))
        {
            return;
        }

        var dialog = new NameDialogViewModel("Create collection", "Create collection", "", name => SaveCreateAsync(node.Database, name));
        await _dialogs.EditNameAsync(dialog);
        if (dialog.IsSaved)
        {
            await RefreshAsync(context);
        }
    }

    /// <summary>Asks for a new name, renames the collection and points its browser tabs at the new name.</summary>
    public async Task RenameAsync(StudioContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Node is not { Kind: SidebarNodeKind.Collection, Collection: { } collection } node || !CanWrite(context))
        {
            return;
        }

        // A rename refused because the collection is gone reads the sidebar again too, so it drops the node.
        var gone = false;
        var dialog = new NameDialogViewModel(
            $"Rename collection {collection}",
            "Rename collection",
            collection,
            name => SaveRenameAsync(context.Shell, node.Database, collection, name, () => gone = true));
        await _dialogs.EditNameAsync(dialog);
        if (dialog.IsSaved || gone)
        {
            await RefreshAsync(context);
        }
    }

    /// <summary>
    /// Asks first, naming the collection and its document count, then drops the collection and
    /// closes its browser tabs. What fails shows in the shell's error banner.
    /// </summary>
    public async Task DropAsync(StudioContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Node is not { Kind: SidebarNodeKind.Collection, Collection: { } collection } node || !CanWrite(context))
        {
            return;
        }

        var shell = context.Shell;
        var database = node.Database;
        long count;
        try
        {
            count = await database.Worker.RunAsync(db => db.GetCollection(collection).LongCount());
        }
        catch (Exception ex)
        {
            shell.ShowError($"The collection {collection} could not be read. {ex.Message}");
            return;
        }

        var request = new ConfirmRequest("Drop collection", DropMessage(collection, count), "Drop collection");
        if (!await _dialogs.ConfirmAsync(request))
        {
            return;
        }

        try
        {
            if (!await database.Worker.RunAsync(db => db.DropCollection(collection)))
            {
                shell.ShowError(GoneMessage(collection));
            }
        }
        catch (Exception ex)
        {
            shell.ShowError($"The collection {collection} could not be dropped. {ex.Message}");
            await RefreshAsync(context);
            return;
        }

        foreach (var browser in Browsers(shell, database, collection))
        {
            await shell.CloseDocumentAsync(browser);
        }

        await RefreshAsync(context);
    }

    /// <summary>
    /// Creates the collection with a placeholder document that it deletes in the same transaction,
    /// as the public API has no way to create an empty collection.
    /// </summary>
    private static async Task<string?> SaveCreateAsync(DatabaseService database, string name)
    {
        try
        {
            return await database.Worker.RunAsync(db =>
            {
                if (db.CollectionExists(name))
                {
                    return TakenMessage(name);
                }

                // Transactions are bound to the thread: this all runs on the worker.
                if (!db.BeginTrans())
                {
                    return "The collection could not be created while another transaction is open.";
                }

                try
                {
                    var collection = db.GetCollection(name);
                    var id = collection.Insert(new BsonDocument());
                    collection.Delete(id);
                    db.Commit();
                }
                catch
                {
                    RollbackQuietly(db);
                    throw;
                }

                return null;
            });
        }
        catch (Exception ex)
        {
            return $"The collection {name} could not be created. {ex.Message}";
        }
    }

    /// <param name="onGone">Runs when the rename is refused because the collection is no longer in the database.</param>
    private static async Task<string?> SaveRenameAsync(
        IStudioShell shell,
        DatabaseService database,
        string collection,
        string name,
        Action onGone)
    {
        if (string.Equals(name, collection, StringComparison.OrdinalIgnoreCase))
        {
            return SameNameMessage(collection);
        }

        string? refusal;
        bool isGone;
        try
        {
            (refusal, isGone) = await database.Worker.RunAsync<(string?, bool)>(db =>
                db.CollectionExists(name) ? (TakenMessage(name), false)
                : db.RenameCollection(collection, name) ? (null, false)
                : (GoneMessage(collection), true));
        }
        catch (Exception ex)
        {
            return $"The collection {collection} could not be renamed. {ex.Message}";
        }

        if (isGone)
        {
            onGone();
        }

        if (refusal is null)
        {
            foreach (var browser in Browsers(shell, database, collection))
            {
                browser.Repoint(name);
            }
        }

        return refusal;
    }

    /// <summary>The open browser tabs of the collection. Names ignore letter case, as in the engine.</summary>
    private static List<CollectionBrowserViewModel> Browsers(IStudioShell shell, DatabaseService database, string collection) =>
        shell.Documents
            .OfType<CollectionBrowserViewModel>()
            .Where(browser => ReferenceEquals(browser.Database, database)
                && string.Equals(browser.Collection, collection, StringComparison.OrdinalIgnoreCase))
            .ToList();

    private static Task RefreshAsync(StudioContext context) =>
        context.Shell is IDatabaseWorkspace workspace && context.Node is { } node
            ? workspace.RefreshDatabaseAsync(node.Database)
            : Task.CompletedTask;

    private static void RollbackQuietly(LiteDatabase database)
    {
        try
        {
            database.Rollback();
        }
        catch (Exception)
        {
            // The engine may have ended the transaction itself; the first error is the one to show.
        }
    }
}
