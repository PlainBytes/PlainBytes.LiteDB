using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>The editor of a SQL tab, which changes its text as edits the user can undo.</summary>
public interface ISqlTextEditor
{
    /// <summary>Replaces the whole text in one edit, with nothing selected after it.</summary>
    void ReplaceAll(string text);

    /// <summary>Puts the text at the caret.</summary>
    void InsertAtCaret(string text);
}

/// <summary>
/// A SQL editor tab on one open database. It runs the whole script, the selection or the statement
/// at the caret on its own worker, one statement at a time, and keeps one result per statement.
/// It closes with its database. On a direct connection BEGIN, COMMIT and ROLLBACK run as plain
/// statements on the tab's own worker, so each tab has its own transaction, and closing the tab
/// with one open asks first. A shared connection refuses them. Every statement of a run binds the
/// parameters typed as JSON under the editor. A result shows as a grid, JSON, text or, for an
/// EXPLAIN, a plan. Its completion offers the database's committed collections, which it loads
/// on its worker when it opens and after a run that may change them, and the fields of a sample
/// of a collection's documents, taken on its worker when first needed and dropped after such a run.
/// A write from another tab or the sidebar doesn't drop them, so they can be stale until then. Use it on the UI thread; only its
/// worker touches the database. Each run that starts is recorded once in the
/// <see cref="History"/>, as the text that ran: the selection, the current statement or the whole
/// text; never the parameters. A tab opened from a script file, or saved to one, is titled by the
/// file's name, with <see cref="ModifiedMark"/> while its text differs from what was last opened
/// or saved, and saves back in the file's own encoding form. Closing a tab with such changes
/// asks first whether to save them, before it asks about an open transaction.
/// </summary>
public sealed partial class SqlEditorViewModel : ObservableObject, IDocument, IDatabaseDocument, ICloseGuard, IAsyncDisposable
{
    /// <summary>Shown when there is no statement to run.</summary>
    public const string NothingToRunText = "Nothing to run";

    /// <summary>The indicator of an open transaction.</summary>
    public const string InTransactionText = "In transaction";

    /// <summary>
    /// Why a script with BEGIN, COMMIT or ROLLBACK, also as the first word of a <c>$query('…')</c>
    /// string, does not run on a shared connection.
    /// </summary>
    public const string SharedTransactionsText =
        "Shared mode: no explicit transactions. Remove BEGIN, COMMIT and ROLLBACK, or open the file with a direct connection.";

    /// <summary>What the parameters box takes, shown while it is empty.</summary>
    public const string ParametersHintText = "[1, \"x\"] binds @0, @1; {\"name\": \"x\"} binds @name (not in INSERT … VALUES)";

    /// <summary>Ends the title while the text has changes that are not saved.</summary>
    public const string ModifiedMark = "•";

    private readonly Func<SqlEditorViewModel, Task<bool>> _confirmClose;
    private readonly Func<SqlEditorViewModel, Task<UnsavedChoice>> _confirmSave;
    private readonly Func<SqlEditorViewModel, Task<bool>> _saveToClose;
    private string _savedText;
    private string? _droppedText;
    private Task? _run;
    private CancellationTokenSource? _stopRun;
    private Task<bool>? _asking;
    private DatabaseWorker? _ownedWorker;
    private SqlRunner? _runner;
    private readonly CancellationTokenSource _closing = new();
    private bool _disposed;
    private ResultView _valueView = ResultView.Grid;

    /// <param name="database">The open database the queries run on.</param>
    /// <param name="number">The tab's number, shown in its title.</param>
    /// <param name="initialText">The text the editor starts with, taken as saved.</param>
    /// <param name="filePath">The file the text was opened from, if any.</param>
    /// <param name="confirmClose">
    /// Asks whether to roll back the open transaction and close the tab, true to close. Null shows
    /// the <see cref="ConfirmCloseDialog"/>.
    /// </param>
    /// <param name="history">The query history every tab shares, or null to keep none.</param>
    /// <param name="format">
    /// How the file the text was opened from is written, which a save keeps; null for a new script.
    /// </param>
    /// <param name="confirmSave">
    /// Asks what to do with unsaved changes when the tab closes. Null shows the
    /// <see cref="ConfirmSaveDialog"/>.
    /// </param>
    /// <param name="saveToClose">
    /// Saves the tab when the user chose Save on closing, true once saved; false, such as when the
    /// user cancels picking a file or the save fails, keeps the tab. Null saves to
    /// <see cref="FilePath"/> and keeps a tab without one.
    /// </param>
    public SqlEditorViewModel(
        DatabaseService database,
        int number,
        string? initialText = null,
        string? filePath = null,
        Func<SqlEditorViewModel, Task<bool>>? confirmClose = null,
        QueryHistoryStore? history = null,
        SqlScriptFormat? format = null,
        Func<SqlEditorViewModel, Task<UnsavedChoice>>? confirmSave = null,
        Func<SqlEditorViewModel, Task<bool>>? saveToClose = null)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(number);

        Database = database;
        Number = number;
        _savedText = initialText ?? string.Empty;
        Text = _savedText;
        FilePath = filePath;
        ScriptFormat = format ?? SqlScriptFormat.New;
        _confirmClose = confirmClose ?? ConfirmCloseDialog.ShowAsync;
        _confirmSave = confirmSave ?? ConfirmSaveDialog.ShowAsync;
        _saveToClose = saveToClose ?? SaveToOwnFileAsync;
        Completions = new SqlCompletionSource(SampleFieldsAsync);

        ParametersText = string.Empty;
        Results.ToolbarContent = ResultViews;
        Results.EmptyText = "The statement returned nothing.";
        Results.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DocumentResultsViewModel.Mode))
            {
                OnResultsModeChanged();
            }
        };
        ResultViews.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ResultViewSwitch.View))
            {
                OnResultViewChanged();
            }
        };

        History = new QueryHistoryViewModel(history, database.Options.Filename, RunAgainAsync, InsertAtCaret, () => CanRun);
        _ = LoadCollectionsAsync();
        _ = History.LoadAsync();
    }

    public DatabaseService Database { get; }

    /// <summary>The tab's number, counted per feature.</summary>
    public int Number { get; }

    /// <summary>The database's file name, such as <c>orders.db</c>.</summary>
    public string DatabaseName => Path.GetFileName(Database.Options.Filename);

    /// <summary>
    /// The tab header: the script's file name, or <c>Query</c> and the tab's number, then the
    /// database's file name, and <see cref="ModifiedMark"/> while there are unsaved changes, such
    /// as <c>daily.sql · orders.db •</c>.
    /// </summary>
    public string Title => IsModified ? $"{Name} {ModifiedMark}" : Name;

    /// <summary>
    /// The tab's name, as the prompts give it: the script's file name, or <c>Query</c> and the
    /// tab's number, then the database's file name, such as <c>daily.sql · orders.db</c>.
    /// </summary>
    public string Name => $"{(FilePath is { } path ? Path.GetFileName(path) : $"Query {Number}")} · {DatabaseName}";

    /// <summary>The SQL in the editor.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsModified), nameof(Title))]
    public partial string Text { get; set; }

    /// <summary>The file the text was opened from or saved to, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(Name))]
    public partial string? FilePath { get; private set; }

    /// <summary>
    /// How a save writes the script: as the file it was opened from was, or for a new script
    /// UTF-8 without a byte order mark.
    /// </summary>
    public SqlScriptFormat ScriptFormat { get; private set; }

    /// <summary>The file name a first save suggests: the script's own, or <c>Query 1.sql</c>.</summary>
    public string SuggestedFileName => FilePath is { } path ? Path.GetFileName(path) : $"Query {Number}.{SqlScriptFile.Extension}";

    /// <summary>Whether the text changed since it was opened or last saved.</summary>
    public bool IsModified => !string.Equals(Text, _savedText, StringComparison.Ordinal);

    /// <summary>The caret's offset in <see cref="Text"/>. The view keeps it in step with the editor.</summary>
    public int CaretOffset { get; set; }

    /// <summary>Where the selection starts in <see cref="Text"/>. The view keeps it in step with the editor.</summary>
    public int SelectionStart { get; set; }

    /// <summary>The selection's length, zero when nothing is selected. The view keeps it in step with the editor.</summary>
    public int SelectionLength { get; set; }

    /// <summary>
    /// The worker the statements run on and the collections load on, started with the tab, or null
    /// when the database could not give one. On a direct connection the tab starts its own, so its
    /// transactions stay on one thread; on a shared connection it is the database's
    /// <see cref="DatabaseService.Worker"/>. Null again once the tab is disposed.
    /// </summary>
    public DatabaseWorker? Worker { get; private set; }

    /// <summary>Whether statements are running.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRun), nameof(ShowsNoResults))]
    public partial bool IsRunning { get; private set; }

    /// <summary>Whether a run can start: nothing runs and the tab is open.</summary>
    public bool CanRun => !IsRunning && !_disposed;

    /// <summary>The run's progress or outcome in words, such as "Running statement 2 of 5", or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    public partial string? Status { get; private set; }

    public bool HasStatus => Status is not null;

    /// <summary>Why the run could not start, in words, or null. A failing statement shows in its result instead.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRunError), nameof(ShowsNoResults))]
    public partial string? RunError { get; private set; }

    public bool HasRunError => RunError is not null;

    /// <summary>
    /// Whether the tab's worker holds a transaction, read again after each statement that can
    /// change it, as <see cref="SqlRunner"/> tells. Always <see cref="TransactionState.None"/> on a
    /// shared connection.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInTransaction))]
    public partial TransactionState Transaction { get; private set; }

    /// <summary>Whether a BEGIN has not yet been committed or rolled back. Shown as <see cref="InTransactionText"/>.</summary>
    public bool IsInTransaction => Transaction == TransactionState.Open;

    /// <summary>One result per statement of the last run, in order.</summary>
    public ObservableCollection<StatementResult> StatementResults { get; } = [];

    /// <summary>
    /// The parameters as JSON, typed under the editor: an array binds <c>@0</c>, <c>@1</c>, an
    /// object binds <c>@name</c>, and empty text binds none. See <see cref="SqlParameters"/>.
    /// </summary>
    [ObservableProperty]
    public partial string ParametersText { get; set; }

    /// <summary>The result shown below the editor. A run selects each result as it comes.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasValues), nameof(ShowsValues), nameof(ShowsText), nameof(ShowsPlan), nameof(ShowsOwnViews), nameof(ShowsAffected), nameof(ShowsError), nameof(ShowsNoResults), nameof(SelectedAffectedText), nameof(SelectedError))]
    public partial StatementResult? SelectedResult { get; set; }

    /// <summary>The documents or values of the <see cref="SelectedResult"/>, in the Grid and JSON views.</summary>
    public DocumentResultsViewModel Results { get; } = new();

    /// <summary>
    /// The view the selected result shows in, in the toolbar of <see cref="Results"/>. Grid and
    /// JSON follow the results view's own mode. Selecting an EXPLAIN result picks Plan; selecting
    /// another result after it goes back to the view used before.
    /// </summary>
    public ResultViewSwitch ResultViews { get; } = new();

    /// <summary>The plan of the selected result when it is an EXPLAIN, otherwise null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsPlan), nameof(ShowsOwnViews))]
    public partial ExplainPlanViewModel? Plan { get; private set; }

    /// <summary>Whether the Text view spreads each value over indented lines, rather than one line each.</summary>
    [ObservableProperty]
    public partial bool IsTextIndented { get; set; }

    /// <summary>The selected result's values as JSON text, while the Text view shows, otherwise empty.</summary>
    [ObservableProperty]
    public partial string ResultText { get; private set; } = string.Empty;

    /// <summary>Whether the selected result has documents or values, so its views apply.</summary>
    public bool HasValues => SelectedResult is { Kind: StatementResultKind.Documents or StatementResultKind.Scalar };

    /// <summary>Whether the selected result shows in <see cref="Results"/>, as a grid or JSON.</summary>
    public bool ShowsValues => HasValues && ResultViews.View is ResultView.Grid or ResultView.Json;

    /// <summary>Whether the selected result shows as <see cref="ResultText"/>.</summary>
    public bool ShowsText => HasValues && ResultViews.View == ResultView.Text;

    /// <summary>Whether the selected result shows as its <see cref="Plan"/>.</summary>
    public bool ShowsPlan => HasValues && Plan is not null && ResultViews.View == ResultView.Plan;

    /// <summary>
    /// Whether the text or the plan shows. One property, so their toolbar stays, and keeps the
    /// focus, when one follows the other.
    /// </summary>
    public bool ShowsOwnViews => ShowsText || ShowsPlan;

    public bool ShowsAffected => SelectedResult is { Kind: StatementResultKind.Affected };

    public bool ShowsError => SelectedResult is { IsError: true };

    /// <summary>Whether no statement has a result yet, no run goes on and none was refused.</summary>
    public bool ShowsNoResults => StatementResults.Count == 0 && SelectedResult is null && !IsRunning && !HasRunError;

    public string? SelectedAffectedText => SelectedResult?.AffectedText;

    public string? SelectedError => SelectedResult?.Error;

    /// <summary>
    /// Where the statement that stopped the last run failed, to underline in the editor, or null.
    /// Editing the text clears it.
    /// </summary>
    [ObservableProperty]
    public partial SqlErrorLocation? ErrorLocation { get; private set; }

    /// <summary>The words the editor's completion offers, with the database's collections.</summary>
    public SqlCompletionSource Completions { get; }

    /// <summary>The last load of the collections, done when it has finished.</summary>
    public Task LoadingCollections { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Loads the collections for <see cref="Completions"/> again on the tab's worker, after what
    /// is queued there. If the load fails, the completion keeps the collections it had.
    /// </summary>
    public Task LoadCollectionsAsync()
    {
        var load = LoadCollectionsCoreAsync();
        LoadingCollections = load;
        return load;
    }

    /// <summary>The queries run on the database, newest first, for the history panel.</summary>
    public QueryHistoryViewModel History { get; }

    /// <summary>The view's editor, which makes edits undoable, or null while no view shows the tab.</summary>
    public ISqlTextEditor? Editor { get; set; }

    /// <summary>
    /// Replaces the text with the SQL as one edit the user can undo, then runs it all. Does
    /// nothing while a run is going.
    /// </summary>
    public Task RunAgainAsync(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);

        if (!CanRun)
        {
            return Task.CompletedTask;
        }

        if (Editor is { } editor)
        {
            editor.ReplaceAll(sql);
        }
        else
        {
            Text = sql;
        }

        // The whole new text runs, whatever was selected before.
        SelectionStart = CaretOffset = Math.Min(CaretOffset, Text.Length);
        SelectionLength = 0;
        return RunAsync();
    }

    /// <summary>Puts the SQL at the caret, as an edit the user can undo.</summary>
    public void InsertAtCaret(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);

        if (Editor is { } editor)
        {
            editor.InsertAtCaret(sql);
        }
        else
        {
            Text = Text.Insert(Math.Clamp(CaretOffset, 0, Text.Length), sql);
        }
    }

    /// <summary>Takes the current text as saved.</summary>
    public void MarkSaved() => MarkSaved(Text);

    /// <summary>
    /// Writes the text to the script file at the path, in <see cref="ScriptFormat"/>, then takes
    /// the text written as saved and the path as the tab's <see cref="FilePath"/>. Typing while
    /// it writes leaves the tab modified. A failure is thrown and changes nothing.
    /// </summary>
    /// <exception cref="InvalidDataException">The text has a character UTF-8 can't hold.</exception>
    /// <exception cref="IOException">The file can't be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The file is read-only, or may not be written.</exception>
    public async Task SaveAsync(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        // Two tabs on one file are not tied together: each saves its own text, and the last save wins.
        var text = Text;
        await SqlScriptFile.SaveAsync(path, text, ScriptFormat);
        FilePath = path;
        MarkSaved(text);
    }

    /// <summary>
    /// Runs the selection when there is one, otherwise the whole text. Does nothing while a run is
    /// going. A failure shows in the results; it is not thrown.
    /// </summary>
    public Task RunAsync()
    {
        if (!CanRun)
        {
            return Task.CompletedTask;
        }

        var text = Text;
        var start = Math.Clamp(SelectionStart, 0, text.Length);
        var length = Math.Clamp(SelectionLength, 0, text.Length - start);
        if (length == 0)
        {
            return Start(SqlScript.Split(text).Statements, text);
        }

        // The selection's statements keep their offsets in the whole text, for the error underline.
        var statements = SqlScript.Split(text.Substring(start, length)).Statements
            .Select(statement => statement with { Start = statement.Start + start })
            .ToList();
        return Start(statements, text.Substring(start, length));
    }

    /// <summary>Runs the statement at the caret, as <see cref="SqlScript.StatementAt"/> finds it.</summary>
    public Task RunCurrentStatementAsync()
    {
        if (!CanRun)
        {
            return Task.CompletedTask;
        }

        var statement = SqlScript.Split(Text).StatementAt(CaretOffset);
        return statement is null ? Start([], string.Empty) : Start([statement], statement.Text);
    }

    /// <summary>
    /// Closes at once without unsaved changes or an open transaction. With changes, asks first
    /// whether to save them: Save saves, asking for a file when the tab has none, and Don't save
    /// goes on; Cancel, a cancelled file pick or a failed save keep the tab. Then, with an open
    /// transaction, asks whether to roll it back; on yes it stops a running run before its next
    /// statement, rolls back and closes. Cancel keeps the tab and the transaction. Asks made
    /// while one is open, such as closing the tab while its database closes, share its answer.
    /// Don't save is remembered for the text it was given on: asked again while the text is still
    /// that and no transaction is open, the tab closes at once, so the window can ask every tab
    /// again after a slow one, and only what changed since asks again. A close that is cancelled,
    /// here or by another tab, forgets it (<see cref="CloseCancelled"/>).
    /// </summary>
    public Task<bool> CanCloseAsync()
    {
        if (_disposed || (!HasChangesToAsk && !IsInTransaction))
        {
            return Task.FromResult(true);
        }

        if (_asking is { } asking)
        {
            return asking;
        }

        // Kept only while it waits, so the next close asks again.
        var ask = AskToCloseAsync();
        if (!ask.IsCompleted)
        {
            _asking = ask;
        }

        return ask;
    }

    /// <summary>
    /// Stops a running run before its next statement and waits for the statement in progress,
    /// then ends the tab's own worker off the UI thread, which rolls back an open transaction.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        OnPropertyChanged(nameof(CanRun));
        History.CanRunChanged();
        try
        {
            // Not CancelAsync: that cancels the run's linked token later, on the thread pool, and a
            // statement that finishes meanwhile would start the next one.
            _closing.Cancel();

            if (_run is { } run)
            {
                await run;
            }

            Worker = null;
            _runner = null;
            if (_ownedWorker is { } worker)
            {
                _ownedWorker = null;
                await Task.Run(worker.Dispose);
            }

            Transaction = TransactionState.None;
        }
        finally
        {
            _closing.Dispose();
        }
    }

    private async Task<bool> AskToCloseAsync()
    {
        try
        {
            if (HasChangesToAsk)
            {
                var asked = Text;
                var choice = await _confirmSave(this);
                if (choice == UnsavedChoice.Cancel || (choice == UnsavedChoice.Save && !await _saveToClose(this)))
                {
                    return false;
                }

                if (choice == UnsavedChoice.DontSave)
                {
                    _droppedText = asked;
                }
            }

            if (_disposed || !IsInTransaction)
            {
                return true;
            }

            if (!await _confirmClose(this))
            {
                return false;
            }

            if (_disposed)
            {
                return true;
            }

            if (_stopRun is { } stop)
            {
                await stop.CancelAsync();
            }

            if (_run is { } run)
            {
                await run;
            }

            if (_runner is { } runner && !_disposed)
            {
                await runner.RollbackAsync();
                Transaction = runner.Transaction;
            }

            return true;
        }
        finally
        {
            _asking = null;
        }
    }

    partial void OnTextChanged(string value) => ErrorLocation = null;

    /// <summary>Forgets Don't save, so the next close asks about the changes again.</summary>
    public void CloseCancelled() => _droppedText = null;

    /// <summary>Whether closing asks about the changes: there are some, and not the ones Don't save was given on.</summary>
    private bool HasChangesToAsk => IsModified && !string.Equals(Text, _droppedText, StringComparison.Ordinal);

    /// <summary>
    /// Saves to the tab's own file to close; a tab without one, or a save that fails, stays. Only a
    /// tab made without <c>saveToClose</c> uses it, such as in a test: the feature always passes
    /// its own, which picks a file and shows a failure in the shell's error banner. A tab has no
    /// shell to show this one's failure in, so it only keeps the tab.
    /// </summary>
    private static async Task<bool> SaveToOwnFileAsync(SqlEditorViewModel query)
    {
        if (query.FilePath is not { } path)
        {
            return false;
        }

        try
        {
            await query.SaveAsync(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return false;
        }
    }

    partial void OnIsRunningChanged(bool value) => History.CanRunChanged();

    private void MarkSaved(string text)
    {
        _savedText = text;
        OnPropertyChanged(nameof(IsModified));
        OnPropertyChanged(nameof(Title));
    }

    partial void OnSelectedResultChanged(StatementResult? value)
    {
        if (value is { Kind: StatementResultKind.Documents or StatementResultKind.Scalar })
        {
            Results.Show(value.Values, caption: value.Caption);
        }
        else
        {
            Results.Clear();
        }

        Plan = ExplainPlanViewModel.For(value);
        ResultViews.HasPlan = Plan is not null;
        if (Plan is not null)
        {
            ResultViews.View = ResultView.Plan;
        }
        else if (ResultViews.View == ResultView.Plan)
        {
            ResultViews.View = _valueView;
        }

        ShowResultText();
    }

    partial void OnIsTextIndentedChanged(bool value) => ShowResultText();

    /// <summary>Keeps the results view's own mode with Grid and JSON, and remembers the last view that is not Plan.</summary>
    private void OnResultViewChanged()
    {
        var view = ResultViews.View;
        if (view != ResultView.Plan)
        {
            _valueView = view;
        }

        if (view is ResultView.Grid or ResultView.Json)
        {
            Results.Mode = view == ResultView.Grid ? DocumentResultsMode.Grid : DocumentResultsMode.Json;
        }

        OnPropertyChanged(nameof(ShowsValues));
        OnPropertyChanged(nameof(ShowsText));
        OnPropertyChanged(nameof(ShowsPlan));
        OnPropertyChanged(nameof(ShowsOwnViews));
        ShowResultText();
    }

    /// <summary>The results view's own Grid and JSON switch, used while it shows, picks the view.</summary>
    private void OnResultsModeChanged()
    {
        if (ResultViews.View is ResultView.Grid or ResultView.Json)
        {
            ResultViews.View = Results.Mode == DocumentResultsMode.Grid ? ResultView.Grid : ResultView.Json;
        }
    }

    /// <summary>Writes the text only while the Text view shows, so other views don't pay for it.</summary>
    private void ShowResultText() =>
        ResultText = ShowsText && SelectedResult is { } result ? ResultTextFormatter.Format(result.Values, IsTextIndented) : string.Empty;

    /// <summary>Runs the statements; <paramref name="ranText"/> is what the history records of them.</summary>
    private Task Start(IReadOnlyList<SqlStatement> statements, string ranText)
    {
        StatementResults.Clear();
        SelectedResult = null;
        ErrorLocation = null;
        RunError = null;

        if (statements.Count == 0)
        {
            Status = NothingToRunText;
            return Task.CompletedTask;
        }

        var parameters = SqlParameters.Parse(ParametersText);
        if (!parameters.IsValid)
        {
            Status = null;
            RunError = parameters.Error;
            return Task.CompletedTask;
        }

        // The shared engine holds a process-wide lock for a whole transaction, so none may start.
        if (Database.Options.Connection == ConnectionType.Shared && statements.Any(SqlRunner.ControlsTransaction))
        {
            Status = null;
            RunError = SharedTransactionsText;
            return Task.CompletedTask;
        }

        // Set before the first await, so a second key press finds the run going.
        IsRunning = true;
        var run = RunCoreAsync(statements, parameters.Values, ranText, DateTimeOffset.Now);
        _run = run;
        return run;
    }

    private async Task RunCoreAsync(IReadOnlyList<SqlStatement> statements, BsonDocument? parameters, string ranText, DateTimeOffset ranAt)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
        _stopRun = stop;
        try
        {
            SqlRunner runner;
            try
            {
                runner = GetRunner();
            }
            catch (Exception ex)
            {
                Status = null;
                RunError = $"The statements could not run. {ex.Message}";
                return;
            }

            var total = statements.Count;
            var results = await runner.RunAllAsync(
                statements,
                number => Status = $"Running statement {Format(number)} of {Format(total)}",
                result =>
                {
                    Transaction = runner.Transaction;
                    StatementResults.Add(result);
                    SelectedResult = result;
                    if (result.ErrorLocation is { } location)
                    {
                        ErrorLocation = location;
                    }

                    // The run checks its token right after this. DisposeAsync's synchronous
                    // Cancel() has already cancelled stop before it returns, so this matters only
                    // if DisposeAsync runs off the UI thread and the linked token hasn't caught up.
                    if (_closing.IsCancellationRequested)
                    {
                        stop.Cancel();
                    }
                },
                stop.Token,
                parameters);

            Status = results switch
            {
                [.., { IsError: true } failed] => $"Stopped at statement {Format(failed.Number)} of {Format(total)}",
                _ when results.Count < total => NotRunText(results.Count, total),
                _ => total == 1 ? "Ran 1 statement" : $"Ran {Format(total)} statements",
            };

            if (results.Any(result => SqlCompletionSource.MayChangeCollections(result.Statement)))
            {
                Completions.ClearFields();
                _ = LoadCollectionsAsync();
            }

            // Once per run, as it was typed, when a statement of it ran; never the parameters.
            if (results.Count > 0)
            {
                _ = History.RecordAsync(ranText, results.Any(result => result.IsError), ranAt);
            }
        }
        finally
        {
            _stopRun = null;
            IsRunning = false;
        }
    }

    /// <summary>
    /// The tab's runner, with its worker started on the first run. A shared connection runs
    /// everything on the database's worker and has no transaction to track.
    /// </summary>
    private SqlRunner GetRunner()
    {
        if (_runner is { } runner)
        {
            return runner;
        }

        if (Database.Options.Connection == ConnectionType.Shared)
        {
            Worker = Database.Worker;
            _runner = new SqlRunner(Worker);
        }
        else
        {
            _ownedWorker = Database.CreateWorker();
            Worker = _ownedWorker;
            _runner = new SqlRunner(Worker, tracksTransaction: true);
        }

        return _runner;
    }

    /// <summary>The status of a run stopped by closing the tab, such as "Stopped after statement 1 of 5. 4 statements did not run".</summary>
    private static string NotRunText(int ran, int total)
    {
        var left = total - ran;
        var notRun = left == 1 ? "1 statement did not run" : $"{Format(left)} statements did not run";
        return ran == 0 ? $"Stopped before statement 1 of {Format(total)}. {notRun}" : $"Stopped after statement {Format(ran)} of {Format(total)}. {notRun}";
    }

    private async Task LoadCollectionsCoreAsync()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            GetRunner();
            if (Worker is not { } worker)
            {
                return;
            }

            var collections = await SqlCompletionSource.LoadAsync(worker);
            if (!_disposed)
            {
                Completions.SetCollections(collections);
            }
        }
        catch (Exception)
        {
            // Completion only helps typing: without a fresh list it offers the last one.
        }
    }

    /// <summary>Samples a collection's fields on the tab's worker; with no worker, or when that fails, it has none.</summary>
    private async Task<SqlFieldSample> SampleFieldsAsync(string collection)
    {
        if (_disposed || Worker is not { } worker)
        {
            return SqlFieldSample.Empty;
        }

        try
        {
            return await SqlCompletionSource.SampleAsync(worker, collection);
        }
        catch (Exception)
        {
            return SqlFieldSample.Empty;
        }
    }

    private static string Format(int number) => number.ToString("N0", CultureInfo.InvariantCulture);
}
