using System.ComponentModel;
using Avalonia;
using Avalonia.Input;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// SQL editor tabs: File &gt; New query on the selected node's database, and Open SQL editor in
/// the context menu of a database, a collection or a $system collection. On a collection the tab
/// starts with a query for its first documents. Every action opens a new tab. Query &gt; Run and
/// Run current statement run the active tab's SQL; the editor handles their shortcuts itself too,
/// so they work while it has focus. Closing a tab with an open transaction asks first. Every tab
/// records its runs in one <see cref="QueryHistoryStore"/>, which the feature holds.
/// </summary>
public sealed class SqlEditorFeature : IStudioFeature
{
    public const string DocumentKind = "sql-editor";
    public const string Menu = "File";
    public const string Group = "query";
    public const string NewQueryHeader = "New query";
    public const string OpenHeader = "Open SQL editor";
    public const string QueryMenu = "Query";
    public const string RunGroup = "run";
    public const string RunHeader = "Run";
    public const string RunCurrentStatementHeader = "Run current statement";

    private static KeyGesture? _runCurrentStatementGesture;

    private readonly Func<SqlEditorViewModel, Task<bool>>? _confirmClose;
    private readonly QueryHistoryStore? _history;
    private int _count;

    /// <summary>
    /// Asks with the <see cref="ConfirmCloseDialog"/> before a tab with an open transaction closes,
    /// and keeps the query history in <see cref="QueryHistoryStore.DefaultPath"/>.
    /// </summary>
    public SqlEditorFeature()
        : this(null, new QueryHistoryStore())
    {
    }

    /// <param name="confirmClose">
    /// Asks whether to roll back a tab's open transaction and close it, true to close; null shows
    /// the <see cref="ConfirmCloseDialog"/>.
    /// </param>
    /// <param name="history">The query history every tab shares; null keeps none.</param>
    public SqlEditorFeature(Func<SqlEditorViewModel, Task<bool>>? confirmClose, QueryHistoryStore? history = null)
    {
        _confirmClose = confirmClose;
        _history = history;
    }

    /// <summary>The query history every tab of the feature shares, or null.</summary>
    public QueryHistoryStore? History => _history;

    /// <summary>Runs the selection, or everything when nothing is selected.</summary>
    public static KeyGesture RunGesture { get; } = new(Key.F5);

    /// <summary>
    /// Runs the statement at the caret: Enter with the platform's command modifier, Control or
    /// Command on macOS. The platform settings come with the application, so it is read once the
    /// application exists, and kept from then on.
    /// </summary>
    public static KeyGesture RunCurrentStatementGesture
    {
        get
        {
            if (_runCurrentStatementGesture is { } cached)
            {
                return cached;
            }

            var application = Application.Current;
            var gesture = new KeyGesture(Key.Enter, application?.PlatformSettings?.HotkeyConfiguration.CommandModifiers ?? KeyModifiers.Control);
            if (application is not null)
            {
                _runCurrentStatementGesture = gesture;
            }

            return gesture;
        }
    }

    public void Register(IStudioRegistrar registrar)
    {
        ArgumentNullException.ThrowIfNull(registrar);

        registrar.AddDocument(DocumentKind, Create);
        registrar.AddMenu(Menu, NewQueryHeader, NewQueryAsync, group: Group, canExecute: static context => context.Node is not null);
        registrar.AddSidebarContext(AppliesTo, OpenHeader, OpenAsync);
        registrar.AddMenu(QueryMenu, RunHeader, static context => Active(context)?.RunAsync() ?? Task.CompletedTask, RunGesture, RunGroup, CanRun);
        registrar.AddMenu(
            QueryMenu,
            RunCurrentStatementHeader,
            static context => Active(context)?.RunCurrentStatementAsync() ?? Task.CompletedTask,
            RunCurrentStatementGesture,
            RunGroup,
            CanRun);
    }

    /// <summary>
    /// A new tab for the node's database. On a collection or a $system collection it starts with
    /// <see cref="SqlLanguage.SelectFirst"/>; on a database it starts empty.
    /// </summary>
    /// <exception cref="InvalidOperationException">There is no node to take the database from.</exception>
    public SqlEditorViewModel Create(StudioContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var node = context.Node ?? throw new InvalidOperationException("Select a database to open a query on.");
        var text = node.Kind is SidebarNodeKind.Collection or SidebarNodeKind.SystemCollection && node.Collection is { } collection
            ? SqlLanguage.SelectFirst(collection)
            : null;
        var query = new SqlEditorViewModel(node.Database, Interlocked.Increment(ref _count), text, confirmClose: _confirmClose, history: _history);
        var shell = context.Shell;
        query.PropertyChanged += (_, e) => OnQueryPropertyChanged(shell, e);
        return query;
    }

    /// <summary>The active document when it is a SQL editor tab, or null.</summary>
    private static SqlEditorViewModel? Active(StudioContext context) => context.Shell.ActiveDocument as SqlEditorViewModel;

    private static bool CanRun(StudioContext context) => Active(context) is { CanRun: true };

    private static void OnQueryPropertyChanged(IStudioShell shell, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SqlEditorViewModel.CanRun))
        {
            shell.InvalidateCommands();
        }
    }

    private static bool AppliesTo(SidebarNode node) => node.Kind is SidebarNodeKind.Database or SidebarNodeKind.Collection or SidebarNodeKind.SystemCollection;

    private static Task NewQueryAsync(StudioContext context)
    {
        if (context.Node is { } node)
        {
            context.Shell.OpenDocument(DocumentKind, new SidebarNode(SidebarNodeKind.Database, node.Database));
        }

        return Task.CompletedTask;
    }

    private static Task OpenAsync(StudioContext context)
    {
        context.Shell.OpenDocument(DocumentKind, context.Node);
        return Task.CompletedTask;
    }
}
