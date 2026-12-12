using System.Collections.ObjectModel;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell.Sidebar;

namespace PlainBytes.LiteDB.Studio.Shell;

/// <summary>
/// The open databases, each with its own <see cref="DatabaseService"/>. Use it on the UI thread:
/// the database work runs on each service's workers. Every service it opens is disposed when its
/// database closes, so its file can open again.
/// </summary>
public sealed class Workspace
{
    private readonly List<DatabaseService> _opening = [];
    private readonly HashSet<Task> _disposing = [];

    /// <summary>The open databases, in the order they opened.</summary>
    public ObservableCollection<DatabaseNodeViewModel> Databases { get; } = [];

    /// <summary>Opens the file, reads its collections and adds it to <see cref="Databases"/>.</summary>
    /// <exception cref="DatabaseOpenException">The file could not be opened. Nothing is added.</exception>
    /// <exception cref="ObjectDisposedException">The workspace closed while the file was opening.</exception>
    public async Task<DatabaseNodeViewModel> OpenAsync(ConnectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var service = new DatabaseService(options);
        _opening.Add(service);
        DatabaseNodeViewModel node;
        try
        {
            await service.OpenAsync();
            var collections = await service.GetCollectionsAsync();
            node = new DatabaseNodeViewModel(service, FilePaths.Normalize(options.Filename));
            node.SetCollections(collections);
        }
        catch
        {
            var closedMeanwhile = !_opening.Remove(service);
            await service.DisposeAsync();
            if (closedMeanwhile)
            {
                throw ClosedWhileOpening();
            }

            throw;
        }

        if (!_opening.Remove(service))
        {
            // CloseAllAsync has taken the service and disposes it.
            throw ClosedWhileOpening();
        }

        Databases.Add(node);
        return node;
    }

    /// <summary>The open database of this file, or null.</summary>
    public DatabaseNodeViewModel? Find(string filename)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filename);

        var path = FilePaths.Normalize(filename);
        return Databases.FirstOrDefault(database => FilePaths.Comparer.Equals(database.Path, path));
    }

    /// <summary>The item of this open database, or null.</summary>
    public DatabaseNodeViewModel? Find(DatabaseService database) =>
        Databases.FirstOrDefault(node => ReferenceEquals(node.Database, database));

    /// <summary>The sidebar item that shows this node, or null.</summary>
    public SidebarItemViewModel? Find(SidebarNode node)
    {
        ArgumentNullException.ThrowIfNull(node);

        return Find(node.Database)?.Find(node);
    }

    /// <summary>Reads the database's collections again, on its worker.</summary>
    public async Task RefreshAsync(DatabaseService database)
    {
        ArgumentNullException.ThrowIfNull(database);

        if (Find(database) is null)
        {
            return;
        }

        var collections = await database.GetCollectionsAsync();

        // It may have closed meanwhile.
        Find(database)?.SetCollections(collections);
    }

    /// <summary>Removes the database and disposes its service off the UI thread.</summary>
    public async Task CloseAsync(DatabaseService database)
    {
        ArgumentNullException.ThrowIfNull(database);

        if (Find(database) is { } node)
        {
            Databases.Remove(node);
        }

        var disposing = Task.Run(() => database.DisposeAsync().AsTask());
        _disposing.Add(disposing);
        try
        {
            await disposing;
        }
        finally
        {
            _disposing.Remove(disposing);
        }
    }

    /// <summary>
    /// Removes every database, cancels the ones still opening, and disposes their services off the
    /// UI thread. Also waits for the databases <see cref="CloseAsync"/> is still disposing.
    /// Completes at once when there is nothing to close.
    /// </summary>
    public Task CloseAllAsync()
    {
        var services = Databases.Select(node => node.Database).Concat(_opening).ToList();
        var disposing = _disposing.ToList();
        Databases.Clear();
        _opening.Clear();

        if (services.Count == 0 && disposing.Count == 0)
        {
            return Task.CompletedTask;
        }

        return Task.WhenAll(disposing.Append(Task.Run(() => Task.WhenAll(services.Select(service => service.DisposeAsync().AsTask())))));
    }

    private static ObjectDisposedException ClosedWhileOpening() =>
        new(nameof(Workspace), "The workspace closed while the database was opening.");
}
