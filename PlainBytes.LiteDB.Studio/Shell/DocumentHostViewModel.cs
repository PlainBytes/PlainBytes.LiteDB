using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PlainBytes.LiteDB.Studio.Shell;

/// <summary>The open documents, shown as tabs.</summary>
public sealed partial class DocumentHostViewModel : ObservableObject
{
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

        switch (document)
        {
            case IAsyncDisposable asyncDisposable:
                await asyncDisposable.DisposeAsync();
                break;
            case IDisposable disposable:
                disposable.Dispose();
                break;
        }

        return true;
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
    private Task Close(IDocument document) => CloseAsync(document);
}
