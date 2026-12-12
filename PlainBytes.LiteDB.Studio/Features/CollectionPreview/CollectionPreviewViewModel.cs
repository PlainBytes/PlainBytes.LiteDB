using CommunityToolkit.Mvvm.ComponentModel;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio.Features.CollectionPreview;

/// <summary>
/// A read-only tab with the first <see cref="Limit"/> documents of a collection or a $system
/// collection. It closes with its database.
/// </summary>
public sealed partial class CollectionPreviewViewModel : ObservableObject, IDocument, IDatabaseDocument
{
    /// <summary>How many documents the preview loads.</summary>
    public const int Limit = 100;

    /// <param name="node">A collection or $system collection node.</param>
    public CollectionPreviewViewModel(SidebarNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.Kind is not (SidebarNodeKind.Collection or SidebarNodeKind.SystemCollection) || string.IsNullOrEmpty(node.Collection))
        {
            throw new ArgumentException("A preview shows a collection or a $system collection.", nameof(node));
        }

        Node = node;
        Collection = node.Collection;
    }

    /// <summary>The sidebar node the preview shows.</summary>
    public SidebarNode Node { get; }

    public DatabaseService Database => Node.Database;

    public string Collection { get; }

    public string Title => Collection;

    public DocumentResultsViewModel Results { get; } = new();

    /// <summary>The loading state in words.</summary>
    public static string LoadingText { get; } = $"Loading the first {Limit} documents";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoaded))]
    public partial bool IsLoading { get; private set; }

    /// <summary>Why the documents could not be loaded, in words, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(IsLoaded))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>Whether the results show: not loading and no error.</summary>
    public bool IsLoaded => !IsLoading && Error is null;

    /// <summary>
    /// Loads the first <see cref="Limit"/> documents on the database's worker, off the UI thread,
    /// and shows them. A failure shows in <see cref="Error"/>; it is not thrown.
    /// </summary>
    public async Task LoadAsync()
    {
        IsLoading = true;
        Error = null;
        var collection = Collection;
        try
        {
            var documents = await Database.Worker.RunAsync(database =>
                database.GetCollection(collection).Find(Query.All(), limit: Limit).ToList());
            // A full page may not be all of them.
            Results.Show(documents, caption: documents.Count == Limit ? $"First {Limit} documents" : null);
        }
        catch (Exception ex)
        {
            Results.Clear();
            Error = $"The documents of {collection} could not be loaded. {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }
}
