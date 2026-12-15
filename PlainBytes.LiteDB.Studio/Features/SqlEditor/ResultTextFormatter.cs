namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// Writes a statement's documents or values as JSON text for the Text view: one value per line,
/// or each value indented over several lines. Each value reads back with
/// <see cref="JsonSerializer.Deserialize(string)"/>.
/// </summary>
public static class ResultTextFormatter
{
    /// <param name="values">The documents or values, in order.</param>
    /// <param name="indented">Whether each value spreads over indented lines, rather than one line each.</param>
    public static string Format(IReadOnlyList<BsonValue> values, bool indented)
    {
        ArgumentNullException.ThrowIfNull(values);

        return string.Join('\n', values.Select(value => JsonSerializer.Serialize(value ?? BsonValue.Null, indented)));
    }
}
