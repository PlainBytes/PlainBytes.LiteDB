using CommunityToolkit.Mvvm.ComponentModel;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// A SQL editor tab on one open database. It closes with its database.
/// </summary>
public sealed partial class SqlEditorViewModel : ObservableObject, IDocument, IDatabaseDocument
{
    private string _savedText;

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

    /// <summary>Takes the current text as saved.</summary>
    public void MarkSaved()
    {
        _savedText = Text;
        OnPropertyChanged(nameof(IsModified));
    }
}
