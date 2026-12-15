using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.ExceptionServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.OpenDatabase;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell.Sidebar;

namespace PlainBytes.LiteDB.Studio.Shell;

/// <summary>
/// The main window: the menu built from the feature registrations, the error banner, the sidebar
/// with the open databases and the document host. It opens, refreshes and closes the databases.
/// </summary>
public sealed partial class MainWindowViewModel : ObservableObject, IStudioShell, IDatabaseOpener, IDatabaseWorkspace
{
    /// <summary>The database each document opened by kind on a node belongs to.</summary>
    private readonly Dictionary<IDocument, DatabaseService> _documentDatabases = new(ReferenceEqualityComparer.Instance);

    /// <summary>The databases being closed, so a second close joins the first.</summary>
    private readonly Dictionary<DatabaseService, Task<bool>> _closing = new(ReferenceEqualityComparer.Instance);

    private Task? _shutdown;

    public MainWindowViewModel()
        : this(FeatureRegistrations.All)
    {
    }

    public MainWindowViewModel(IEnumerable<IStudioFeature> features)
    {
        DocumentHost = new DocumentHostViewModel(ReportError);
        Sidebar = new SidebarViewModel(Workspace, GetSidebarContext, GetSidebarDefault);
        Registry = new StudioRegistry(features, (feature, ex) =>
            ShowError($"The {feature.GetType().Name} feature could not be loaded. {ex.Message}"));
        Menus = BuildMenus(Registry.Menus);

        DocumentHost.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DocumentHostViewModel.ActiveDocument))
            {
                InvalidateCommands();
            }
        };
        DocumentHost.Documents.CollectionChanged += OnDocumentsChanged;
        Sidebar.PropertyChanged += OnSidebarPropertyChanged;
    }

    /// <summary>The separator header: a menu item with this header draws as a separator.</summary>
    public const string Separator = "-";

    public StudioRegistry Registry { get; }

    /// <summary>The top-level menus, in the order features first used them.</summary>
    public IReadOnlyList<MenuItemViewModel> Menus { get; }

    public ErrorBannerViewModel ErrorBanner { get; } = new();

    /// <summary>The open databases.</summary>
    public Workspace Workspace { get; } = new();

    public SidebarViewModel Sidebar { get; }

    public DocumentHostViewModel DocumentHost { get; }

    [ObservableProperty]
    public partial SidebarNode? SelectedNode { get; set; }

    public IReadOnlyList<IDocument> Documents => DocumentHost.Documents;

    public IDocument? ActiveDocument => DocumentHost.ActiveDocument;

    /// <summary>The message shown when a document can't open because the window is closing.</summary>
    public const string ShuttingDownMessage = "The Studio is closing.";

    /// <summary>The message shown when a document can't open because its database is closing.</summary>
    public const string DatabaseClosingMessage = "This database is closing.";

    public void OpenDocument(IDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (RefusalFor((document as IDatabaseDocument)?.Database) is { } refusal)
        {
            ShowError(refusal);
            return;
        }

        DocumentHost.Open(document);
    }

    public IDocument OpenDocument(string kind, SidebarNode? node = null)
    {
        if (!Registry.Documents.TryGetValue(kind, out var registration))
        {
            throw new KeyNotFoundException($"No feature registered a document kind named '{kind}'.");
        }

        if (RefusalFor(node?.Database) is { } before)
        {
            ShowError(before);
            throw new InvalidOperationException(before);
        }

        var document = registration.Create(new StudioContext(this, node));
        if (RefusalFor((document as IDatabaseDocument)?.Database) is { } after)
        {
            ShowError(after);
            // Never shown, so the host won't dispose it: what it started, such as a worker, ends here.
            _ = DisposeRefusedAsync(document);
            throw new InvalidOperationException(after);
        }

        if (node is not null)
        {
            _documentDatabases[document] = node.Database;
        }

        DocumentHost.Open(document);
        return document;
    }

    public Task<bool> CloseDocumentAsync(IDocument document) => DocumentHost.CloseAsync(document);

    /// <summary>Disposes a document that was created but refused, reporting what that throws in the error banner.</summary>
    private async Task DisposeRefusedAsync(IDocument document)
    {
        try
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
        catch (Exception ex)
        {
            ReportError(ex);
        }
    }

    public void ShowError(string message) => ErrorBanner.Show(message);

    /// <summary>
    /// Opens the file in a new database service and selects it. A file that is already open is
    /// selected instead. When the window closes while the file opens, nothing happens.
    /// </summary>
    /// <exception cref="DatabaseOpenException">The file could not be opened. Nothing is added.</exception>
    public async Task OpenAsync(ConnectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (_shutdown is not null)
        {
            // The window is closing: as if it closed while the file opened.
            return;
        }

        try
        {
            var node = await Workspace.OpenAsync(options);
            SelectedNode = node.Node;
        }
        catch (DatabaseOpenException ex) when (ex.Error == DatabaseOpenError.AlreadyOpen && Workspace.Find(options.Filename) is { } open)
        {
            SelectedNode = open.Node;
        }
        catch (ObjectDisposedException)
        {
            // Closed while it was opening: the window is closing.
        }
    }

    public Task RefreshDatabaseAsync(DatabaseService database) => Workspace.RefreshAsync(database);

    public Task<bool> CloseDatabaseAsync(DatabaseService database)
    {
        ArgumentNullException.ThrowIfNull(database);

        if (_closing.TryGetValue(database, out var running))
        {
            return running;
        }

        var closing = CloseDatabaseCoreAsync(database);
        if (!closing.IsCompleted)
        {
            _closing[database] = closing;
        }

        return closing;
    }

    /// <summary>
    /// Closes every document every time some are left, since a guard may take a while. A document
    /// that throws while it closes doesn't stop the others: the first error is thrown at the end.
    /// </summary>
    private async Task<bool> CloseDatabaseCoreAsync(DatabaseService database)
    {
        Exception? firstError = null;
        try
        {
            while (DocumentsOf(database) is { Count: > 0 } documents)
            {
                foreach (var document in documents)
                {
                    bool closed;
                    try
                    {
                        closed = await CloseDocumentAsync(document);
                    }
                    catch (Exception ex)
                    {
                        firstError ??= ex;
                        // Removed before its dispose threw, or still open because its guard threw.
                        closed = !DocumentHost.Documents.Contains(document);
                    }

                    if (!closed)
                    {
                        // The tabs of the database that agreed and are still open ask again next time.
                        DocumentHostViewModel.CloseCancelled(DocumentsOf(database));
                        if (firstError is not null)
                        {
                            ExceptionDispatchInfo.Throw(firstError);
                        }

                        return false;
                    }
                }
            }

            if (SelectedNode is { } selected && ReferenceEquals(selected.Database, database))
            {
                SelectedNode = null;
            }

            await Workspace.CloseAsync(database);
        }
        finally
        {
            _closing.Remove(database);
        }

        if (firstError is not null)
        {
            ExceptionDispatchInfo.Throw(firstError);
        }

        return true;
    }

    /// <summary>
    /// Closes every document without asking the close guards again, then disposes every database
    /// service off the UI thread. Call it once the guards have agreed, before the window closes.
    /// From then on, no database or document opens. Calling it again returns the same shutdown,
    /// unless that one failed.
    /// </summary>
    public Task ShutdownAsync()
    {
        if (_shutdown is null || _shutdown.IsFaulted)
        {
            _shutdown = ShutdownCoreAsync();
        }

        return _shutdown;
    }

    private async Task ShutdownCoreAsync()
    {
        SelectedNode = null;
        try
        {
            await DocumentHost.CloseAllAsync();
        }
        finally
        {
            await Workspace.CloseAllAsync();
        }
    }

    /// <summary>The context menu items that apply to a sidebar node, in registration order.</summary>
    public IReadOnlyList<MenuItemViewModel> GetSidebarContext(SidebarNode node)
    {
        ArgumentNullException.ThrowIfNull(node);

        return Registry.SidebarContexts
            .Where(registration => registration.AppliesTo(node))
            .Select(registration =>
            {
                var context = new StudioContext(this, node);
                return new MenuItemViewModel(registration.Header, Command(registration.Execute, registration.CanExecute, () => context));
            })
            .ToList();
    }

    /// <summary>
    /// The node's default action: the first registered default context item that applies to the
    /// node and can execute, or null. What it throws shows in the error banner.
    /// </summary>
    public IAsyncRelayCommand? GetSidebarDefault(SidebarNode node)
    {
        ArgumentNullException.ThrowIfNull(node);

        var context = new StudioContext(this, node);
        var registration = Registry.SidebarContexts.FirstOrDefault(registration =>
            registration.IsDefault
            && registration.AppliesTo(node)
            && (registration.CanExecute?.Invoke(context) ?? true));
        return registration is null ? null : Command(registration.Execute, null, () => context);
    }

    public void InvalidateCommands()
    {
        foreach (var item in Menus.SelectMany(menu => menu.Items))
        {
            (item.Command as IRelayCommand)?.NotifyCanExecuteChanged();
        }
    }

    partial void OnSelectedNodeChanged(SidebarNode? value)
    {
        var item = value is null ? null : Workspace.Find(value);
        if (!ReferenceEquals(Sidebar.SelectedItem, item) && (item is not null || Sidebar.SelectedItem is SidebarItemViewModel { Node: not null }))
        {
            Sidebar.SelectedItem = item;
        }

        InvalidateCommands();
    }

    private void OnSidebarPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SidebarViewModel.SelectedItem))
        {
            SelectedNode = (Sidebar.SelectedItem as SidebarItemViewModel)?.Node;
        }
    }

    private void OnDocumentsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var closed in _documentDatabases.Keys.Where(document => !DocumentHost.Documents.Contains(document)).ToList())
        {
            _documentDatabases.Remove(closed);
        }
    }

    private List<IDocument> DocumentsOf(DatabaseService database) =>
        DocumentHost.Documents
            .Where(document =>
                (document is IDatabaseDocument owned && ReferenceEquals(owned.Database, database))
                || (_documentDatabases.TryGetValue(document, out var owner) && ReferenceEquals(owner, database)))
            .ToList();

    /// <summary>Why a document of this database can't open now, or null if it can.</summary>
    private string? RefusalFor(DatabaseService? database) =>
        _shutdown is not null ? ShuttingDownMessage
        : database is not null && _closing.ContainsKey(database) ? DatabaseClosingMessage
        : null;

    private void ReportError(Exception exception) => ShowError(exception.Message);

    /// <summary>A command for a registered item. What the item throws shows in the error banner.</summary>
    private AsyncRelayCommand Command(
        Func<StudioContext, Task> execute,
        Func<StudioContext, bool>? canExecute,
        Func<StudioContext> context)
    {
        async Task Run()
        {
            try
            {
                await execute(context());
            }
            catch (Exception ex)
            {
                ReportError(ex);
            }
        }

        return canExecute is null
            ? new AsyncRelayCommand(Run)
            : new AsyncRelayCommand(Run, () => canExecute(context()));
    }

    private List<MenuItemViewModel> BuildMenus(IReadOnlyList<MenuRegistration> registrations)
    {
        var menuNames = registrations.Select(r => r.Menu).Distinct(StringComparer.Ordinal).ToList();
        var ordered = StudioRegistry.MenuOrder.Where(menuNames.Contains)
            .Concat(menuNames.Where(name => !StudioRegistry.MenuOrder.Contains(name)));

        var menus = new List<MenuItemViewModel>();
        foreach (var name in ordered)
        {
            var menu = new MenuItemViewModel(name);
            var groups = registrations.Where(r => r.Menu == name).GroupBy(r => r.Group, StringComparer.Ordinal);
            foreach (var group in groups)
            {
                if (menu.Items.Count > 0)
                {
                    menu.Items.Add(new MenuItemViewModel(Separator));
                }

                foreach (var registration in group)
                {
                    var command = Command(registration.Execute, registration.CanExecute, () => new StudioContext(this, SelectedNode));
                    menu.Items.Add(new MenuItemViewModel(registration.Header, command, registration.Gesture));
                }
            }

            menus.Add(menu);
        }

        return menus;
    }
}
