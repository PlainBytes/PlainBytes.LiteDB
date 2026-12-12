using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PlainBytes.LiteDB.Studio.Shell;

/// <summary>The open documents, shown as tabs.</summary>
public sealed partial class DocumentHostViewModel : ObservableObject
{
    private readonly Action<Exception>? _onCloseError;

    /// <param name="onCloseError">
    /// Gets what <see cref="CloseCommand"/> throws, for example from a close guard. Without it the
    /// exception is left to the command.
    /// </param>
    public DocumentHostViewModel(Action<Exception>? onCloseError = null) => _onCloseError = onCloseError;

    public ObservableCollection<IDocument> Documents { get; } = [];

    [ObservableProperty]
    public partial IDocument? ActiveDocument { get; set; }

    /// <summary>Shows the document in a new tab, or activates its tab if it is already open.</summary>
    public void Open(IDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (!Documents.Contains(document))
        {
            Documents.Add(document);
        }

        ActiveDocument = document;
    }

    /// <summary>
    /// Closes the document's tab and disposes the document if it is disposable, unless the
    /// document is an <see cref="ICloseGuard"/> that refuses.
    /// </summary>
    /// <returns>False if the document refused to close; true otherwise.</returns>
    public async Task<bool> CloseAsync(IDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (!Documents.Contains(document))
        {
            return true;
        }

        if (document is ICloseGuard guard && !await guard.CanCloseAsync())
        {
            return false;
        }

        // The guard may have closed it meanwhile.
        var index = Documents.IndexOf(document);
        if (index < 0)
        {
            return true;
        }

        Documents.RemoveAt(index);
        if (ReferenceEquals(ActiveDocument, document) || ActiveDocument is null)
        {
            ActiveDocument = Documents.Count == 0 ? null : Documents[Math.Min(index, Documents.Count - 1)];
        }

        await DisposeAsync(document);
        return true;
    }

    /// <summary>
    /// Closes every tab and disposes the documents without asking their close guards, for when
    /// they have already agreed with <see cref="CanCloseAllAsync"/>. Every document is disposed
    /// even if one throws; the first exception is thrown after.
    /// </summary>
    public async Task CloseAllAsync()
    {
        var documents = Documents.ToList();
        Documents.Clear();
        ActiveDocument = null;

        Exception? first = null;
        foreach (var document in documents)
        {
            try
            {
                await DisposeAsync(document);
            }
            catch (Exception ex)
            {
                first ??= ex;
            }
        }

        if (first is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(first);
        }
    }

    /// <summary>Asks every open document that guards its closing; false as soon as one refuses.</summary>
    public async Task<bool> CanCloseAllAsync()
    {
        foreach (var guard in Documents.OfType<ICloseGuard>().ToList())
        {
            if (!await guard.CanCloseAsync())
            {
                return false;
            }
        }

        return true;
    }

    [RelayCommand]
    private async Task Close(IDocument document)
    {
        if (_onCloseError is null)
        {
            await CloseAsync(document);
            return;
        }

        try
        {
            await CloseAsync(document);
        }
        catch (Exception ex)
        {
            _onCloseError(ex);
        }
    }

    private static async Task DisposeAsync(IDocument document)
    {
        switch (document)
        {
            case IAsyncDisposable asyncDisposable:
                await asyncDisposable.DisposeAsync();
                break;
            case IDisposable disposable:
                disposable.Dispose();
                break;
        }
    }
}
