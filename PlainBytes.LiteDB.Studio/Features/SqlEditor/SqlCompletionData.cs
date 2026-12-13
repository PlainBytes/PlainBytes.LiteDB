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
    Field,
}

/// <summary>A word the SQL editor's completion list offers, which replaces the word being typed.</summary>
/// <param name="text">The word, as it is written into the editor.</param>
/// <param name="kind">What the word is, shown beside it.</param>
/// <param name="name">The name it stands for, which a prefix matches, when the text writes it otherwise, such as <c>['a b']</c> for <c>a b</c>.</param>
public sealed class SqlCompletionData(string text, SqlCompletionKind kind, string? name = null) : ICompletionData
{
    /// <summary>What the word is.</summary>
    public SqlCompletionKind Kind { get; } = kind;

    public IImage? Image => null;

    public string Text { get; } = text;

    /// <summary>The name a prefix matches: the text, unless the text writes the name otherwise.</summary>
    public string Name { get; } = name ?? text;

    public object Content => Text;

    public object Description => Kind switch
    {
        SqlCompletionKind.Function => "Function",
        SqlCompletionKind.Collection => "Collection",
        SqlCompletionKind.SystemCollection => "System collection",
        SqlCompletionKind.Field => "Field",
        _ => "Keyword",
    };

    public double Priority => 0;

    public void Complete(TextArea textArea, ISegment completionSegment, EventArgs insertionRequestEventArgs) =>
        textArea.Document.Replace(completionSegment, Text);
}
