using Avalonia.Input;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio.Features;

/// <summary>
/// A Studio feature, such as the SQL editor. Each feature lives in <c>Features/&lt;Name&gt;/</c>
/// and is listed once in <see cref="FeatureRegistrations"/>. Its document view models get their
/// views by the <see cref="ViewLocator"/> convention: <c>FooViewModel</c> shows <c>FooView</c>.
/// </summary>
public interface IStudioFeature
{
    /// <summary>Adds the feature's menu items, sidebar context items and documents. Called once at startup.</summary>
    void Register(IStudioRegistrar registrar);
}

/// <summary>What a feature can add to the shell.</summary>
public interface IStudioRegistrar
{
    /// <summary>
    /// Adds an item to a top-level menu. The shell orders the menus as <see cref="StudioRegistry.MenuOrder"/>,
    /// then any other menu in registration order. Within a menu, items keep registration order,
    /// grouped by <paramref name="group"/> in the order each group first appears, with a separator
    /// between groups. <see cref="StudioContext.Node"/> is the sidebar node selected when the item runs, if any.
    /// </summary>
    /// <param name="menu">The top-level menu header, such as <c>File</c> or <c>Tools</c>.</param>
    /// <param name="header">The item header, verb first, such as <c>New query</c>.</param>
    /// <param name="execute">Runs on the UI thread; database work belongs on the service's workers.</param>
    /// <param name="gesture">An optional keyboard shortcut, shown in the menu and bound on the main window. Each gesture registers once.</param>
    /// <param name="group">An optional group name within the menu. Null is a group of its own.</param>
    /// <param name="canExecute">
    /// Whether the item is enabled. Checked again when the selected node or the active document changes,
    /// and when a feature calls <see cref="IStudioShell.InvalidateCommands"/>. Null means always.
    /// </param>
    /// <exception cref="InvalidOperationException">Another item already uses <paramref name="gesture"/>.</exception>
    void AddMenu(
        string menu,
        string header,
        Func<StudioContext, Task> execute,
        KeyGesture? gesture = null,
        string? group = null,
        Func<StudioContext, bool>? canExecute = null);

    /// <summary>
    /// Adds an item to the context menu of the sidebar nodes that <paramref name="appliesTo"/> accepts.
    /// <see cref="StudioContext.Node"/> is the node the menu was opened on, never null.
    /// </summary>
    /// <param name="canExecute">
    /// Whether the item is enabled for the node, for example not on a read-only database. Checked when
    /// the context menu opens. Null means always.
    /// </param>
    /// <param name="isDefault">
    /// Whether the item is also the node's default action, run when the node is double-clicked or
    /// Enter is pressed on it. Of the default items that apply to a node and can execute, the first
    /// registered runs. A node without one keeps the tree's own behaviour.
    /// </param>
    void AddSidebarContext(
        Func<SidebarNode, bool> appliesTo,
        string header,
        Func<StudioContext, Task> execute,
        Func<StudioContext, bool>? canExecute = null,
        bool isDefault = false);

    /// <summary>
    /// Adds a kind of document that any feature can open by name with
    /// <see cref="IStudioShell.OpenDocument(string, SidebarNode?)"/>.
    /// </summary>
    /// <param name="kind">A unique name, such as <c>sql-editor</c>.</param>
    /// <param name="create">Creates the document for the node it is opened on, if any.</param>
    void AddDocument(string kind, Func<StudioContext, IDocument> create);
}

/// <summary>The shell as features see it.</summary>
public interface IStudioShell
{
    /// <summary>The node selected in the sidebar, or null.</summary>
    SidebarNode? SelectedNode { get; }

    /// <summary>The open documents, in tab order.</summary>
    IReadOnlyList<IDocument> Documents { get; }

    IDocument? ActiveDocument { get; }

    /// <summary>
    /// Shows the document in a new tab, or activates its tab if it is already open. A document that
    /// works on a database implements <see cref="IDatabaseDocument"/>, so it closes with that
    /// database. While its database or the window is closing, the document doesn't open and the
    /// shell shows why.
    /// </summary>
    void OpenDocument(IDocument document);

    /// <summary>
    /// Creates a document of a registered kind and shows it. Opened on a node, the document belongs
    /// to the node's database and closes with it, as does an <see cref="IDatabaseDocument"/>.
    /// </summary>
    /// <exception cref="KeyNotFoundException">No feature registered <paramref name="kind"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// The document's database or the window is closing. The shell has shown why.
    /// </exception>
    IDocument OpenDocument(string kind, SidebarNode? node = null);

    /// <summary>
    /// Closes the document's tab and disposes the document if it is disposable. A document that
    /// implements <see cref="ICloseGuard"/> can refuse.
    /// </summary>
    /// <returns>False if the document refused to close; true otherwise.</returns>
    Task<bool> CloseDocumentAsync(IDocument document);

    /// <summary>
    /// Checks every menu item's <c>canExecute</c> again. The shell does this itself when the selected
    /// node or the active document changes; call it after a feature's own state changes.
    /// </summary>
    void InvalidateCommands();

    /// <summary>
    /// Shows an error to the user in the shell's error banner, replacing the one shown, if any.
    /// The shell already shows what a registered menu or sidebar context item throws.
    /// </summary>
    /// <param name="message">A sentence or two written for people.</param>
    void ShowError(string message);
}

/// <summary>Where a feature's action runs: the shell, and the sidebar node it applies to, if any.</summary>
public sealed record StudioContext(IStudioShell Shell, SidebarNode? Node);

public enum SidebarNodeKind
{
    Database,
    Collection,
    SystemCollection,
}

/// <summary>A node in the sidebar: an open database, or one of its collections.</summary>
/// <param name="Kind">What the node is.</param>
/// <param name="Database">The open database the node belongs to.</param>
/// <param name="Collection">The collection name, or null for a database node.</param>
public sealed record SidebarNode(SidebarNodeKind Kind, DatabaseService Database, string? Collection = null);

public sealed record MenuRegistration(
    string Menu,
    string Header,
    Func<StudioContext, Task> Execute,
    KeyGesture? Gesture,
    string? Group,
    Func<StudioContext, bool>? CanExecute);

public sealed record SidebarContextRegistration(
    Func<SidebarNode, bool> AppliesTo,
    string Header,
    Func<StudioContext, Task> Execute,
    Func<StudioContext, bool>? CanExecute,
    bool IsDefault = false);

public sealed record DocumentRegistration(string Kind, Func<StudioContext, IDocument> Create);

/// <summary>Collects what the features register, in registration order.</summary>
public sealed class StudioRegistry : IStudioRegistrar
{
    private readonly List<MenuRegistration> _menus = [];
    private readonly List<SidebarContextRegistration> _sidebarContexts = [];
    private readonly Dictionary<string, DocumentRegistration> _documents = new(StringComparer.Ordinal);

    /// <summary>The fixed order of the well-known top-level menus. Other menus follow in registration order.</summary>
    public static IReadOnlyList<string> MenuOrder { get; } = ["File", "Edit", "View", "Query", "Tools", "Help"];

    /// <summary>Registers the features in order. A feature that throws stops the registration.</summary>
    public StudioRegistry(IEnumerable<IStudioFeature> features)
        : this(features, null)
    {
    }

    /// <summary>
    /// Registers the features in order. When <paramref name="onError"/> is given, a feature whose
    /// <see cref="IStudioFeature.Register"/> throws is reported to it, what it registered is
    /// removed, and the next feature registers.
    /// </summary>
    public StudioRegistry(IEnumerable<IStudioFeature> features, Action<IStudioFeature, Exception>? onError)
    {
        ArgumentNullException.ThrowIfNull(features);

        foreach (var feature in features)
        {
            if (onError is null)
            {
                feature.Register(this);
                continue;
            }

            var menus = _menus.Count;
            var sidebarContexts = _sidebarContexts.Count;
            var documents = _documents.Keys.ToHashSet(StringComparer.Ordinal);
            try
            {
                feature.Register(this);
            }
            catch (Exception ex)
            {
                _menus.RemoveRange(menus, _menus.Count - menus);
                _sidebarContexts.RemoveRange(sidebarContexts, _sidebarContexts.Count - sidebarContexts);
                foreach (var kind in _documents.Keys.Where(kind => !documents.Contains(kind)).ToList())
                {
                    _documents.Remove(kind);
                }

                onError(feature, ex);
            }
        }
    }

    public IReadOnlyList<MenuRegistration> Menus => _menus;

    public IReadOnlyList<SidebarContextRegistration> SidebarContexts => _sidebarContexts;

    public IReadOnlyDictionary<string, DocumentRegistration> Documents => _documents;

    public void AddMenu(
        string menu,
        string header,
        Func<StudioContext, Task> execute,
        KeyGesture? gesture = null,
        string? group = null,
        Func<StudioContext, bool>? canExecute = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(menu);
        ArgumentException.ThrowIfNullOrWhiteSpace(header);
        ArgumentNullException.ThrowIfNull(execute);

        if (gesture is not null && _menus.Find(m => gesture.Equals(m.Gesture)) is { } taken)
        {
            throw new InvalidOperationException($"The shortcut {gesture} is already used by {taken.Menu} > {taken.Header}.");
        }

        _menus.Add(new MenuRegistration(menu, header, execute, gesture, group, canExecute));
    }

    public void AddSidebarContext(
        Func<SidebarNode, bool> appliesTo,
        string header,
        Func<StudioContext, Task> execute,
        Func<StudioContext, bool>? canExecute = null,
        bool isDefault = false)
    {
        ArgumentNullException.ThrowIfNull(appliesTo);
        ArgumentException.ThrowIfNullOrWhiteSpace(header);
        ArgumentNullException.ThrowIfNull(execute);

        _sidebarContexts.Add(new SidebarContextRegistration(appliesTo, header, execute, canExecute, isDefault));
    }

    public void AddDocument(string kind, Func<StudioContext, IDocument> create)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        ArgumentNullException.ThrowIfNull(create);

        if (!_documents.TryAdd(kind, new DocumentRegistration(kind, create)))
        {
            throw new InvalidOperationException($"A document kind named '{kind}' is already registered.");
        }
    }
}
