using Avalonia.Media;
using AvaloniaEdit.CodeCompletion;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>What a completion offers.</summary>
public enum SqlCompletionKind
{
    Keyword,
    Function,
    Collection,
    SystemCollection,
}

/// <summary>A word the SQL editor's completion list offers, which replaces the word being typed.</summary>
/// <param name="text">The word, as it is written into the editor.</param>
/// <param name="kind">What the word is, shown beside it.</param>
public sealed class SqlCompletionData(string text, SqlCompletionKind kind) : ICompletionData
{
    /// <summary>What the word is.</summary>
    public SqlCompletionKind Kind { get; } = kind;

    public IImage? Image => null;

    public string Text { get; } = text;

    public object Content => Text;

    public object Description => Kind switch
    {
        SqlCompletionKind.Function => "Function",
        SqlCompletionKind.Collection => "Collection",
        SqlCompletionKind.SystemCollection => "System collection",
        _ => "Keyword",
    };

    public double Priority => 0;

    public void Complete(TextArea textArea, ISegment completionSegment, EventArgs insertionRequestEventArgs) =>
        textArea.Document.Replace(completionSegment, Text);
}
