using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.OpenDatabase;

/// <summary>
/// Opens a database file and adds it to the open databases. The open and new database dialog
/// calls it with the options the user chose, and stays open with the error if it fails.
/// The shell provides it: <see cref="OpenDatabaseFeature"/> finds it as the
/// <see cref="StudioContext.Shell"/> unless it is given another way.
/// </summary>
public interface IDatabaseOpener
{
    /// <summary>
    /// Opens the file off the UI thread and adds it to the open databases. Called on the UI thread.
    /// </summary>
    /// <exception cref="DatabaseOpenException">
    /// The file could not be opened, for example the password is wrong or the file is already open.
    /// Its message is shown to the user as it is.
    /// </exception>
    Task OpenAsync(ConnectionOptions options);
}
