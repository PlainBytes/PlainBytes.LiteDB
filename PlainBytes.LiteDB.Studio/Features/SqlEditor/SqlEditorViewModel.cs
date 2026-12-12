using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// A SQL editor tab on one open database. It runs the whole script, the selection or the statement
/// at the caret on its own worker, one statement at a time, and keeps one result per statement.
/// It closes with its database. Use it on the UI thread; only its worker touches the database.
/// </summary>
public sealed partial class SqlEditorViewModel : ObservableObject, IDocument, IDatabaseDocument, IAsyncDisposable
{
    /// <summary>Shown when there is no statement to run.</summary>
    public const string NothingToRunText = "Nothing to run";

    private string _savedText;
    private Task? _run;
    private DatabaseWorker? _ownedWorker;
    private readonly CancellationTokenSource _closing = new();
    private bool _disposed;

    /// <param name="database">The open database the queries run on.</param>
    /// <param name="number">The tab's number, shown in its title.</param>
    /// <param name="initialText">The text the editor starts with, taken as saved.</param>
    /// <param name="filePath">The file the text was opened from, if any.</param>
    public SqlEditorViewModel(DatabaseService database, int number, string? initialText = null, string? filePath = null)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(number);

        Database = database;
        Number = number;
        _savedText = initialText ?? string.Empty;
        Text = _savedText;
        FilePath = filePath;
    }

    public DatabaseService Database { get; }

    /// <summary>The tab's number, counted per feature.</summary>
    public int Number { get; }

    /// <summary>The database's file name, such as <c>orders.db</c>.</summary>
    public string DatabaseName => Path.GetFileName(Database.Options.Filename);

    public string Title => $"Query {Number} · {DatabaseName}";

    /// <summary>The SQL in the editor.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsModified))]
    public partial string Text { get; set; }

    /// <summary>The file the text was opened from or saved to, or null.</summary>
    [ObservableProperty]
    public partial string? FilePath { get; set; }

    /// <summary>Whether the text changed since it was opened or last saved.</summary>
    public bool IsModified => !string.Equals(Text, _savedText, StringComparison.Ordinal);

    /// <summary>The caret's offset in <see cref="Text"/>. The view keeps it in step with the editor.</summary>
    public int CaretOffset { get; set; }

    /// <summary>Where the selection starts in <see cref="Text"/>. The view keeps it in step with the editor.</summary>
    public int SelectionStart { get; set; }

    /// <summary>The selection's length, zero when nothing is selected. The view keeps it in step with the editor.</summary>
    public int SelectionLength { get; set; }

    /// <summary>
    /// The worker the statements run on, or null before the first run. On a direct connection the
    /// tab starts its own, so its transactions stay on one thread; on a shared connection it is the
    /// database's <see cref="DatabaseService.Worker"/>. Null again once the tab is disposed.
    /// </summary>
    public DatabaseWorker? Worker { get; private set; }

    /// <summary>Whether statements are running.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRun))]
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
    [NotifyPropertyChangedFor(nameof(HasRunError))]
    public partial string? RunError { get; private set; }

    public bool HasRunError => RunError is not null;

    /// <summary>One result per statement of the last run, in order.</summary>
    public ObservableCollection<StatementResult> StatementResults { get; } = [];

    /// <summary>The result shown below the editor. A run selects each result as it comes.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsValues), nameof(ShowsAffected), nameof(ShowsError), nameof(SelectedAffectedText), nameof(SelectedError))]
    public partial StatementResult? SelectedResult { get; set; }

    /// <summary>The documents or values of the <see cref="SelectedResult"/>.</summary>
    public DocumentResultsViewModel Results { get; } = new();

    /// <summary>Whether the selected result shows in <see cref="Results"/>.</summary>
    public bool ShowsValues => SelectedResult is { Kind: StatementResultKind.Documents or StatementResultKind.Scalar };

    public bool ShowsAffected => SelectedResult is { Kind: StatementResultKind.Affected };

    public bool ShowsError => SelectedResult is { IsError: true };

    public string? SelectedAffectedText => SelectedResult?.AffectedText;

    public string? SelectedError => SelectedResult?.Error;

    /// <summary>
    /// Where the statement that stopped the last run failed, to underline in the editor, or null.
    /// Editing the text clears it.
    /// </summary>
    [ObservableProperty]
    public partial SqlErrorLocation? ErrorLocation { get; private set; }

    /// <summary>Takes the current text as saved.</summary>
    public void MarkSaved()
    {
        _savedText = Text;
        OnPropertyChanged(nameof(IsModified));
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
            return Start(SqlScript.Split(text).Statements);
        }

        // The selection's statements keep their offsets in the whole text, for the error underline.
        var statements = SqlScript.Split(text.Substring(start, length)).Statements
            .Select(statement => statement with { Start = statement.Start + start })
            .ToList();
        return Start(statements);
    }

    /// <summary>Runs the statement at the caret, as <see cref="SqlScript.StatementAt"/> finds it.</summary>
    public Task RunCurrentStatementAsync()
    {
        if (!CanRun)
        {
            return Task.CompletedTask;
        }

        var statement = SqlScript.Split(Text).StatementAt(CaretOffset);
        return Start(statement is null ? [] : [statement]);
    }

    /// <summary>
    /// Stops a running run before its next statement and waits for the statement in progress,
    /// then ends the tab's own worker off the UI thread.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        OnPropertyChanged(nameof(CanRun));
        await _closing.CancelAsync();

        if (_run is { } run)
        {
            await run;
        }

        Worker = null;
        if (_ownedWorker is { } worker)
        {
            _ownedWorker = null;
            await Task.Run(worker.Dispose);
        }

        _closing.Dispose();
    }

    partial void OnTextChanged(string value) => ErrorLocation = null;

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
    }

    private Task Start(IReadOnlyList<SqlStatement> statements)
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

        // Set before the first await, so a second key press finds the run going.
        IsRunning = true;
        var run = RunCoreAsync(statements);
        _run = run;
        return run;
    }

    private async Task RunCoreAsync(IReadOnlyList<SqlStatement> statements)
    {
        try
        {
            DatabaseWorker worker;
            try
            {
                worker = GetWorker();
            }
            catch (Exception ex)
            {
                Status = null;
                RunError = $"The statements could not run. {ex.Message}";
                return;
            }

            var total = statements.Count;
            var results = await new SqlRunner(worker).RunAllAsync(
                statements,
                number => Status = $"Running statement {Format(number)} of {Format(total)}",
                result =>
                {
                    StatementResults.Add(result);
                    SelectedResult = result;
                    if (result.ErrorLocation is { } location)
                    {
                        ErrorLocation = location;
                    }
                },
                _closing.Token);

            Status = results switch
            {
                [.., { IsError: true } failed] => $"Stopped at statement {Format(failed.Number)} of {Format(total)}",
                _ when results.Count < total => NotRunText(results.Count, total),
                _ => total == 1 ? "Ran 1 statement" : $"Ran {Format(total)} statements",
            };
        }
        finally
        {
            IsRunning = false;
        }
    }

    /// <summary>The tab's worker, started on the first run. A shared connection runs everything on the database's worker.</summary>
    private DatabaseWorker GetWorker()
    {
        if (Worker is { } worker)
        {
            return worker;
        }

        if (Database.Options.Connection == ConnectionType.Shared)
        {
            Worker = Database.Worker;
        }
        else
        {
            _ownedWorker = Database.CreateWorker();
            Worker = _ownedWorker;
        }

        return Worker;
    }

    /// <summary>The status of a run stopped by closing the tab, such as "Stopped after statement 1 of 5. 4 statements did not run".</summary>
    private static string NotRunText(int ran, int total)
    {
        var left = total - ran;
        var notRun = left == 1 ? "1 statement did not run" : $"{Format(left)} statements did not run";
        return ran == 0 ? $"Stopped before statement 1 of {Format(total)}. {notRun}" : $"Stopped after statement {Format(ran)} of {Format(total)}. {notRun}";
    }

    private static string Format(int number) => number.ToString("N0", CultureInfo.InvariantCulture);
}
