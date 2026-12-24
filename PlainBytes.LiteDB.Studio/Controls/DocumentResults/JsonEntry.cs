using CommunityToolkit.Mvvm.ComponentModel;

namespace PlainBytes.LiteDB.Studio.Controls.DocumentResults;

/// <summary>One value in the JSON view, pretty-printed when it first shows.</summary>
public sealed partial class JsonEntry : ObservableObject
{
    private string? _text;

    internal JsonEntry(int index, BsonValue value)
    {
        Index = index;
        Value = value;
    }

    /// <summary>The value's index in <see cref="DocumentResultsViewModel.Values"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccessibleName))]
    public partial int Index { get; internal set; }

    /// <summary>What a screen reader calls the row, which holds the text itself: its number, from 1.</summary>
    public string AccessibleName => $"{(Value.IsDocument ? "Document" : "Value")} {Index + 1}";

    public BsonValue Value { get; }

    /// <summary>The value as indented JSON, which <see cref="JsonSerializer.Deserialize(string)"/> reads back.</summary>
    public string Text => _text ??= JsonSerializer.Serialize(Value, indent: true);
}
