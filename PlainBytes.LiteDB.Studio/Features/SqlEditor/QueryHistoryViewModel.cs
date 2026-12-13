using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>One query of the history, as the panel lists it: when it ran, its first line, and whether it failed.</summary>
public sealed class QueryHistoryItem
{
    public QueryHistoryItem(QueryHistoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        Entry = entry;
        TimeText = entry.RanAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        FirstLine = FirstLineOf(entry.Sql);
    }

    public QueryHistoryEntry Entry { get; }

    public string Sql => Entry.Sql;

    public bool Failed => Entry.Failed;

    /// <summary>When it ran, in local time, such as <c>2026-12-13 09:41:07</c>.</summary>
    public string TimeText { get; }

    /// <summary>Its first line with text, trimmed, with <c>…</c> when more lines follow.</summary>
    public string FirstLine { get; }

    private static string FirstLineOf(string sql)
    {
        var lines = sql.Split('\n').Select(line => line.Trim()).SkipWhile(line => line.Length == 0).ToList();
        if (lines.Count == 0)
        {
            return string.Empty;
        }

        return lines.Skip(1).Any(line => line.Length > 0) ? lines[0] + " …" : lines[0];
    }
}

/// <summary>
/// A SQL tab's history panel: the queries run on its database, newest first, from the store all
/// tabs share. It loads when the tab opens and takes each run the tab records. Run again and
/// Insert hand the picked query to the tab. The store works on the thread pool; the list changes
/// on the UI thread.
/// </summary>
public sealed partial class QueryHistoryViewModel : ObservableObject
{
    private readonly QueryHistoryStore? _store;
    private readonly string _databasePath;
    private readonly Func<string, Task> _runAgain;
    private readonly Action<string> _insert;

    /// <param name="store">The store every tab shares, or null to keep no history.</param>
    /// <param name="databasePath">The database file the history is of.</param>
    /// <param name="runAgain">Puts the SQL in the editor and runs it.</param>
    /// <param name="insert">Puts the SQL at the editor's caret.</param>
    public QueryHistoryViewModel(QueryHistoryStore? store, string databasePath, Func<string, Task> runAgain, Action<string> insert)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentNullException.ThrowIfNull(runAgain);
        ArgumentNullException.ThrowIfNull(insert);

        _store = store;
        _databasePath = databasePath;
        _runAgain = runAgain;
        _insert = insert;
    }

    /// <summary>Whether the tab keeps a history, so the History toggle shows.</summary>
    public bool IsAvailable => _store is not null;

    /// <summary>Whether the panel shows.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    /// <summary>The queries, newest first.</summary>
    public ObservableCollection<QueryHistoryItem> Entries { get; } = [];

    /// <summary>The query Run again and Insert take.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunAgainCommand), nameof(InsertCommand))]
    public partial QueryHistoryItem? Selected { get; set; }

    /// <summary>The last load or record, done once the list shows its result.</summary>
    public Task Pending { get; private set; } = Task.CompletedTask;

    /// <summary>Reads the database's history and shows it.</summary>
    public Task LoadAsync()
    {
        if (_store is not { } store)
        {
            return Task.CompletedTask;
        }

        return Pending = ShowAsync(Known(store.LoadAsync(_databasePath)));
    }

    /// <summary>
    /// Adds a run to the history and shows the history as the store has it then. When the store
    /// can't tell, because its file can't be read now, the list stays as it is.
    /// </summary>
    public Task RecordAsync(string sql, bool failed, DateTimeOffset ranAt)
    {
        ArgumentNullException.ThrowIfNull(sql);

        if (_store is not { } store)
        {
            return Task.CompletedTask;
        }

        return Pending = ShowAsync(store.AddAsync(_databasePath, new QueryHistoryEntry(sql, ranAt, failed)));
    }

    private bool HasSelection => Selected is not null;

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private Task RunAgainAsync() => Selected is { } item ? _runAgain(item.Sql) : Task.CompletedTask;

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Insert()
    {
        if (Selected is { } item)
        {
            _insert(item.Sql);
        }
    }

    private async Task ShowAsync(Task<IReadOnlyList<QueryHistoryEntry>?> reading)
    {
        IReadOnlyList<QueryHistoryEntry>? entries;
        try
        {
            entries = await reading;
        }
        catch (Exception)
        {
            // The history only helps: a store that fails leaves the list as it is.
            return;
        }

        if (entries is null)
        {
            return;
        }

        var selected = Selected?.Entry;
        Entries.Clear();
        foreach (var entry in entries)
        {
            Entries.Add(new QueryHistoryItem(entry));
        }

        Selected = Entries.FirstOrDefault(item => item.Entry == selected);
    }

    private static async Task<IReadOnlyList<QueryHistoryEntry>?> Known(Task<IReadOnlyList<QueryHistoryEntry>> reading) =>
        await reading.ConfigureAwait(false);
}
