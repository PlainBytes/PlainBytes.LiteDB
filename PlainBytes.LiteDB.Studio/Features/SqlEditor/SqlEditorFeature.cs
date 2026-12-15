using System.ComponentModel;
using Avalonia;
using Avalonia.Input;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// SQL editor tabs: File &gt; New query on the selected node's database, and Open SQL editor in
/// the context menu of a database, a collection or a $system collection. On a collection the tab
/// starts with a query for its first documents. Every action opens a new tab. Query &gt; Run and
/// Run current statement run the active tab's SQL; the editor handles their shortcuts itself too,
/// so they work while it has focus. Closing a tab with unsaved changes asks whether to save them,
/// then, with an open transaction, whether to roll it back. Every tab
/// records its runs in one <see cref="QueryHistoryStore"/>, which the feature holds. File &gt;
/// Open script opens a <c>.sql</c> file into a new tab on the selected node's database; Save
/// script and Save script as write the active tab's text to its file or a new one.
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
    public const string ScriptGroup = "script";
    public const string OpenScriptHeader = "Open script…";
    public const string SaveScriptHeader = "Save script";
    public const string SaveScriptAsHeader = "Save script as…";

    /// <summary>Why Open script opens nothing without a database.</summary>
    public const string NoDatabaseText = "Open or select a database first: a script opens into the selected database.";

    /// <summary>Why Open script opens nothing when the database closed while the user picked the file.</summary>
    public const string DatabaseClosedText = "The database closed before the script could open. Open it again, then open the script.";

    private static KeyGesture? _runCurrentStatementGesture;
    private static KeyGesture? _saveGesture;
    private static KeyGesture? _saveAsGesture;

    private readonly Func<SqlEditorViewModel, Task<bool>>? _confirmClose;
    private readonly Func<SqlEditorViewModel, Task<UnsavedChoice>>? _confirmSave;
    private readonly QueryHistoryStore? _history;
    private readonly ISqlScriptPicker _picker;
    private SqlScriptOpening? _opening;
    private int _count;

    /// <summary>
    /// Asks with the <see cref="ConfirmCloseDialog"/> before a tab with an open transaction closes,
    /// keeps the query history in <see cref="QueryHistoryStore.DefaultPath"/>, and picks scripts
    /// with the platform's file dialogs.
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
    /// <param name="picker">Picks the script files to open and save; null uses the platform's file dialogs.</param>
    /// <param name="confirmSave">
    /// Asks what to do with a tab's unsaved changes when it closes; null shows the
    /// <see cref="ConfirmSaveDialog"/>.
    /// </param>
    public SqlEditorFeature(
        Func<SqlEditorViewModel, Task<bool>>? confirmClose,
        QueryHistoryStore? history = null,
        ISqlScriptPicker? picker = null,
        Func<SqlEditorViewModel, Task<UnsavedChoice>>? confirmSave = null)
    {
        _confirmClose = confirmClose;
        _confirmSave = confirmSave;
        _history = history;
        _picker = picker ?? new StorageSqlScriptPicker();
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
    public static KeyGesture RunCurrentStatementGesture => CommandGesture(ref _runCurrentStatementGesture, Key.Enter);

    /// <summary>Saves the active tab's script: S with the platform's command modifier.</summary>
    public static KeyGesture SaveGesture => CommandGesture(ref _saveGesture, Key.S);

    /// <summary>Saves the active tab's script to a new file: Shift+S with the platform's command modifier.</summary>
    public static KeyGesture SaveAsGesture => CommandGesture(ref _saveAsGesture, Key.S, KeyModifiers.Shift);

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
        registrar.AddMenu(Menu, OpenScriptHeader, OpenScriptAsync, group: ScriptGroup);
        registrar.AddMenu(Menu, SaveScriptHeader, SaveScriptAsync, SaveGesture, ScriptGroup, HasActive);
        registrar.AddMenu(Menu, SaveScriptAsHeader, SaveScriptAsAsync, SaveAsGesture, ScriptGroup, HasActive);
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
        var opening = _opening;
        _opening = null;
        var text = opening?.Content.Text
            ?? (node.Kind is SidebarNodeKind.Collection or SidebarNodeKind.SystemCollection && node.Collection is { } collection
                ? SqlLanguage.SelectFirst(collection)
                : null);
        var shell = context.Shell;
        var query = new SqlEditorViewModel(
            node.Database,
            Interlocked.Increment(ref _count),
            text,
            opening?.Path,
            _confirmClose,
            _history,
            opening?.Content.Format,
            _confirmSave,
            tab => SaveToCloseAsync(shell, tab));
        query.PropertyChanged += (_, e) => OnQueryPropertyChanged(shell, e);
        return query;
    }

    /// <summary>The active document when it is a SQL editor tab, or null.</summary>
    private static SqlEditorViewModel? Active(StudioContext context) => context.Shell.ActiveDocument as SqlEditorViewModel;

    private static bool CanRun(StudioContext context) => Active(context) is { CanRun: true };

    private static bool HasActive(StudioContext context) => Active(context) is not null;

    /// <summary>
    /// A shortcut with the platform's command modifier, Control or Command on macOS. The platform
    /// settings come with the application, so it is read once the application exists, and kept
    /// from then on.
    /// </summary>
    private static KeyGesture CommandGesture(ref KeyGesture? cache, Key key, KeyModifiers more = KeyModifiers.None)
    {
        if (cache is { } cached)
        {
            return cached;
        }

        var application = Application.Current;
        var gesture = new KeyGesture(key, (application?.PlatformSettings?.HotkeyConfiguration.CommandModifiers ?? KeyModifiers.Control) | more);
        if (application is not null)
        {
            cache = gesture;
        }

        return gesture;
    }

    /// <summary>
    /// Picks a script and opens it in a new tab on the selected node's database. A file that
    /// can't be read, or isn't a script, is refused in words.
    /// </summary>
    private async Task OpenScriptAsync(StudioContext context)
    {
        if (context.Node is not { } node)
        {
            context.Shell.ShowError(NoDatabaseText);
            return;
        }

        if (await _picker.PickOpenAsync() is not { } path)
        {
            return;
        }

        SqlScriptContent content;
        try
        {
            content = await SqlScriptFile.ReadAsync(path);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            context.Shell.ShowError($"{Path.GetFileName(path)} could not be opened. {ex.Message}");
            return;
        }

        if (!node.Database.IsOpen)
        {
            context.Shell.ShowError(DatabaseClosedText);
            return;
        }

        // Through the registered kind, so the shell refuses a closing database before the tab exists.
        _opening = new SqlScriptOpening(path, content);
        try
        {
            context.Shell.OpenDocument(DocumentKind, new SidebarNode(SidebarNodeKind.Database, node.Database));
        }
        catch (InvalidOperationException)
        {
            // The shell has shown why the tab did not open.
        }
        finally
        {
            _opening = null;
        }
    }

    /// <summary>Saves the active tab to its file, or asks for one when it has none yet.</summary>
    private Task SaveScriptAsync(StudioContext context) =>
        Active(context) is { } query
            ? query.FilePath is { } path ? SaveAsync(context.Shell, query, path) : SaveScriptAsAsync(context)
            : Task.CompletedTask;

    /// <summary>Asks where to save the active tab's script, then saves it there.</summary>
    private async Task SaveScriptAsAsync(StudioContext context)
    {
        if (Active(context) is not { } query)
        {
            return;
        }

        if (await _picker.PickSaveAsync(query.SuggestedFileName) is { } path)
        {
            await SaveAsync(context.Shell, query, path);
        }
    }

    /// <summary>
    /// Saves a closing tab, as Save script would: to its file, or where the user picks for a tab
    /// without one. False when the user cancels the pick or the save fails, which keeps the tab.
    /// </summary>
    private async Task<bool> SaveToCloseAsync(IStudioShell shell, SqlEditorViewModel query) =>
        (query.FilePath ?? await _picker.PickSaveAsync(query.SuggestedFileName)) is { } path
        && await SaveAsync(shell, query, path);

    /// <summary>Saves the tab to the path; a failure shows in the error banner and returns false.</summary>
    private static async Task<bool> SaveAsync(IStudioShell shell, SqlEditorViewModel query, string path)
    {
        try
        {
            await query.SaveAsync(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            shell.ShowError($"The script could not be saved to {Path.GetFileName(path)}. {ex.Message}");
            return false;
        }
    }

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

/// <summary>The script a tab is about to open with, while the shell creates the tab.</summary>
internal sealed record SqlScriptOpening(string Path, SqlScriptContent Content);
