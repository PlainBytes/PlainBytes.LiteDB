using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.Workspace;

/// <summary>
/// Refreshes and closes the open databases. The shell provides it: <see cref="WorkspaceFeature"/>
/// finds it as the <see cref="StudioContext.Shell"/>.
/// </summary>
public interface IDatabaseWorkspace
{
    /// <summary>Reads the database's collections again, off the UI thread, and updates the sidebar.</summary>
    Task RefreshDatabaseAsync(DatabaseService database);

    /// <summary>
    /// Closes the database's documents through the shell, then the database. Its documents are the
    /// <see cref="Shell.IDatabaseDocument"/>s of this database and the documents opened by kind on
    /// one of its nodes. A document that refuses to close cancels it. While it closes, no document
    /// of the database opens, and a second call returns the running close. A document that throws
    /// while it closes doesn't stop the others; the first error is thrown at the end.
    /// </summary>
    /// <returns>False if a document refused and the database stays open; true otherwise.</returns>
    Task<bool> CloseDatabaseAsync(DatabaseService database);
}
