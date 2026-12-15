namespace PlainBytes.LiteDB.Studio.Controls.DocumentResults;

/// <summary>One value in the JSON view, pretty-printed when it first shows.</summary>
public sealed class JsonEntry
{
    private string? _text;

    internal JsonEntry(int index, BsonValue value)
    {
        Index = index;
        Value = value;
    }

    /// <summary>The value's index in <see cref="DocumentResultsViewModel.Values"/>.</summary>
    public int Index { get; internal set; }

    public BsonValue Value { get; }

    /// <summary>The value as indented JSON, which <see cref="JsonSerializer.Deserialize(string)"/> reads back.</summary>
    public string Text => _text ??= JsonSerializer.Serialize(Value, indent: true);
}
