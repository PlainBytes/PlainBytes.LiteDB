namespace PlainBytes.LiteDB.Studio.Services;

/// <summary>Why a database file could not be opened.</summary>
public enum DatabaseOpenError
{
    Unknown,
    PasswordRequired,
    WrongPassword,
    NotEncrypted,
    NotADatabase,
    FileNotFound,
    FolderNotFound,
    AccessDenied,
    FileInUse,
    InvalidOption,
    InvalidState,
    AlreadyOpen,
}

/// <summary>A database file could not be opened. The message is written for people.</summary>
public sealed class DatabaseOpenException : Exception
{
    public DatabaseOpenException(string filename, DatabaseOpenError error, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Filename = filename;
        Error = error;
    }

    public string Filename { get; }

    public DatabaseOpenError Error { get; }

    /// <summary>Turns what the engine threw while opening a file into a readable error.</summary>
    public static DatabaseOpenException From(Exception exception, ConnectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(exception);
        ArgumentNullException.ThrowIfNull(options);

        var (error, message) = exception switch
        {
            LiteException { ErrorCode: LiteException.INVALID_PASSWORD } =>
                (DatabaseOpenError.WrongPassword, "The password is wrong."),
            // The engine reports a missing password with error code 0.
            LiteException { ErrorCode: 0 } when !options.HasPassword && exception.Message.Contains("encrypted", StringComparison.OrdinalIgnoreCase) =>
                (DatabaseOpenError.PasswordRequired, "This file is encrypted. Enter its password to open it."),
            LiteException { ErrorCode: LiteException.NOT_ENCRYPTED } =>
                (DatabaseOpenError.NotEncrypted, "This file is not encrypted. Open it without a password."),
            LiteException { ErrorCode: LiteException.INVALID_DATABASE } =>
                (DatabaseOpenError.NotADatabase, "This file is not a LiteDB database, or it is damaged."),
            LiteException { ErrorCode: LiteException.ALREADY_OPEN_DATAFILE } =>
                (DatabaseOpenError.FileInUse, "This file is open in another program."),
            LiteException { ErrorCode: LiteException.INITIALSIZE_CRYPTO_NOT_SUPPORTED } =>
                (DatabaseOpenError.InvalidOption, "An initial size cannot be set for an encrypted file."),
            LiteException { ErrorCode: LiteException.INVALID_INITIALSIZE } =>
                (DatabaseOpenError.InvalidOption, $"The initial size is not valid. {exception.Message}"),
            LiteException { ErrorCode: LiteException.INVALID_DATAFILE_STATE } =>
                (DatabaseOpenError.InvalidState, "This file is in an invalid state. Try opening it with auto-rebuild."),
            FileNotFoundException when options.ReadOnly =>
                (DatabaseOpenError.FileNotFound, "The file does not exist. A read-only connection cannot create it."),
            FileNotFoundException =>
                (DatabaseOpenError.FileNotFound, "The file does not exist."),
            DirectoryNotFoundException =>
                (DatabaseOpenError.FolderNotFound, "The folder of this file does not exist."),
            UnauthorizedAccessException =>
                (DatabaseOpenError.AccessDenied, "You do not have permission to open this file."),
            IOException =>
                (DatabaseOpenError.FileInUse, $"The file could not be opened. It may be open in another program. {exception.Message}"),
            // Includes CultureNotFoundException for an unknown collation.
            ArgumentException =>
                (DatabaseOpenError.InvalidOption, $"An option is not valid. {exception.Message}"),
            _ =>
                (DatabaseOpenError.Unknown, exception.Message),
        };

        return new DatabaseOpenException(options.Filename, error, message, exception);
    }
}
