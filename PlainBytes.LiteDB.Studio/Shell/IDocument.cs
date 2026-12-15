namespace PlainBytes.LiteDB.Studio.Shell;

/// <summary>
/// A document view model, shown as a tab in the document host. Its view is found by the
/// <see cref="ViewLocator"/> convention. Raise <see cref="System.ComponentModel.INotifyPropertyChanged"/>
/// to update the tab header. When the tab closes, the host disposes the document if it implements
/// <see cref="IAsyncDisposable"/> or <see cref="IDisposable"/>.
/// </summary>
public interface IDocument
{
    /// <summary>The tab header.</summary>
    string Title { get; }
}

/// <summary>
/// A document that can refuse to close, for example to keep unsaved changes. The host asks
/// before it closes the tab and before the main window closes.
/// </summary>
public interface ICloseGuard
{
    /// <summary>Returns false to keep the document open. Runs on the UI thread and may ask the user.</summary>
    Task<bool> CanCloseAsync();

    /// <summary>
    /// Tells the document that a close it may have agreed to was cancelled, by itself or by
    /// another document, so it forgets what it was told for that close, such as Don't save, and
    /// asks again next time. The host calls it on the UI thread, on every guard still open, when
    /// closing a tab, a database or the window stops. Does nothing unless the document remembers
    /// such answers.
    /// </summary>
    void CloseCancelled()
    {
    }
}

/// <summary>
/// A document that works on one open database. When that database closes, the shell closes the
/// document first, however it was opened.
/// </summary>
public interface IDatabaseDocument
{
    /// <summary>The open database the document works on.</summary>
    Services.DatabaseService Database { get; }
}
