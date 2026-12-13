using System.Text;
using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// The fields a sample of a collection's documents has: those at the top level, and those of each
/// top-level field that holds a document, in the order they first came.
/// </summary>
/// <param name="Fields">The top-level field names.</param>
/// <param name="Nested">The field names inside each top-level field that holds a document.</param>
public sealed record SqlFieldSample(IReadOnlyList<string> Fields, IReadOnlyDictionary<string, IReadOnlyList<string>> Nested)
{
    /// <summary>No fields, as for a collection that could not be read.</summary>
    public static SqlFieldSample Empty { get; } = new([], new Dictionary<string, IReadOnlyList<string>>());
}

/// <summary>
/// The words a SQL tab's completion offers: the keywords and functions of <see cref="SqlLanguage"/>,
/// the collections of its database, which the tab loads on its worker, and the fields of a sample
/// of each user collection's documents, taken when first asked for and kept until this tab
/// writes. A write from another tab or the sidebar doesn't drop them, so they may be stale until
/// then. Use it on the UI thread.
/// </summary>
/// <param name="sampleFields">
/// Takes the sample of a user collection, on the tab's worker. Null samples nothing.
/// </param>
public sealed class SqlCompletionSource(Func<string, Task<SqlFieldSample>>? sampleFields = null)
{
    /// <summary>How many documents of a collection the field sample reads.</summary>
    public const int SampleSize = 200;

    private readonly Dictionary<string, Task<SqlFieldSample>> _fields = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The keywords, then the functions, each once.</summary>
    public static IReadOnlyList<SqlCompletionData> Words { get; } =
        SqlLanguage.Keywords.Select(word => new SqlCompletionData(word, SqlCompletionKind.Keyword))
            .Concat(SqlLanguage.Functions.Select(word => new SqlCompletionData(word, SqlCompletionKind.Function)))
            .DistinctBy(item => item.Text, StringComparer.Ordinal)
            .ToList();

    /// <summary>The user collections, then the $system collections, as the last load found them.</summary>
    public IReadOnlyList<SqlCompletionData> Collections { get; private set; } = [];

    /// <summary>Takes the collections a load found.</summary>
    public void SetCollections(IReadOnlyList<SqlCompletionData> collections)
    {
        ArgumentNullException.ThrowIfNull(collections);
        Collections = collections;
    }

    /// <summary>What the completion offers at the place, starting with the prefix in any case.</summary>
    public IReadOnlyList<SqlCompletionData> For(SqlCompletionPlace place, string prefix)
    {
        ArgumentNullException.ThrowIfNull(prefix);

        var all = place == SqlCompletionPlace.Collections ? Collections : Words;
        return prefix.Length == 0
            ? all
            : all.Where(item => item.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    /// <summary>
    /// What the completion offers in the context, starting with its prefix in any case, or null
    /// while the fields it needs are still being sampled: then <see cref="FieldsAsync"/> tells when
    /// they are there. In <see cref="SqlCompletionPlace.Words"/> the fields that SQL can write as a
    /// plain word come first, once sampled; until then the words come alone.
    /// </summary>
    public IReadOnlyList<SqlCompletionData>? For(SqlCompletionContext context)
    {
        switch (context.Place)
        {
            case SqlCompletionPlace.Fields:
            {
                var sample = FieldsAsync(context.Collection ?? string.Empty);
                if (!sample.IsCompletedSuccessfully)
                {
                    return null;
                }

                var names = context.Parent is null
                    ? sample.Result.Fields
                    : sample.Result.Nested.GetValueOrDefault(context.Parent) ?? [];
                return Matching(names.Where(name => name.Length > 0).Select(name => new SqlCompletionData(FieldText(name), SqlCompletionKind.Field, name)), context.Prefix);
            }

            case SqlCompletionPlace.Words when context.Collection is { } collection:
            {
                var sample = FieldsAsync(collection);
                var fields = sample.IsCompletedSuccessfully
                    ? sample.Result.Fields.Where(IsPlainField).Select(name => new SqlCompletionData(name, SqlCompletionKind.Field))
                    : [];
                return Matching(fields.Concat(Words), context.Prefix);
            }

            default:
                return For(context.Place, context.Prefix);
        }
    }

    /// <summary>
    /// The sample of the collection's fields, taken on the first ask and kept until
    /// <see cref="ClearFields"/>. Only user collections are sampled: reading a $system collection,
    /// such as <c>$dump</c>, can be costly, and <c>$file</c> and <c>$query</c> need a parameter.
    /// </summary>
    public Task<SqlFieldSample> FieldsAsync(string collection)
    {
        ArgumentNullException.ThrowIfNull(collection);

        if (_fields.TryGetValue(collection, out var known))
        {
            return known;
        }

        var user = Collections.Any(item =>
            item.Kind == SqlCompletionKind.Collection && string.Equals(item.Text, collection, StringComparison.OrdinalIgnoreCase));
        if (!user || sampleFields is null)
        {
            return Task.FromResult(SqlFieldSample.Empty);
        }

        var sample = sampleFields(collection);
        _fields[collection] = sample;
        return sample;
    }

    /// <summary>Drops the field samples, after a write may have changed them.</summary>
    public void ClearFields() => _fields.Clear();

    /// <summary>
    /// A field name as it goes after <c>$.</c>: as it is when SQL reads it as one word, otherwise
    /// as a quoted name in brackets, such as <c>['my key']</c>, as LiteDB's expression parser reads
    /// it, with <c>\</c>, <c>'</c>, tab, line feed and carriage return escaped.
    /// </summary>
    /// <exception cref="ArgumentException">The name is empty: <c>$.['']</c> reads the document itself.</exception>
    public static string FieldText(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);

        if (SqlLanguage.IsWord(name))
        {
            return name;
        }

        var text = new StringBuilder("['");
        foreach (var c in name)
        {
            text.Append(c switch
            {
                '\\' => "\\\\",
                '\'' => "\\'",
                '\t' => "\\t",
                '\n' => "\\n",
                '\r' => "\\r",
                _ => c.ToString(),
            });
        }

        return text.Append("']").ToString();
    }

    /// <summary>
    /// Reads the first <see cref="SampleSize"/> documents of the collection on the worker and
    /// gathers their fields there. A collection that can't be read has none. An empty name is left
    /// out at both levels: <c>$.['']</c> reads the document itself, not a field.
    /// </summary>
    public static Task<SqlFieldSample> SampleAsync(DatabaseWorker worker, string collection)
    {
        ArgumentNullException.ThrowIfNull(worker);
        ArgumentNullException.ThrowIfNull(collection);

        return worker.RunAsync(database =>
        {
            var fields = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var nested = new Dictionary<string, (List<string> Names, HashSet<string> Seen)>(StringComparer.Ordinal);
            try
            {
                using var reader = database.Execute($"SELECT $ FROM {SqlLanguage.Collection(collection)} LIMIT {SampleSize}");
                while (reader.Read())
                {
                    if (!reader.Current.IsDocument)
                    {
                        continue;
                    }

                    foreach (var (name, value) in reader.Current.AsDocument)
                    {
                        if (name.Length == 0)
                        {
                            continue;
                        }

                        if (seen.Add(name))
                        {
                            fields.Add(name);
                        }

                        if (value.IsDocument)
                        {
                            if (!nested.TryGetValue(name, out var inner))
                            {
                                inner = ([], new HashSet<string>(StringComparer.Ordinal));
                                nested[name] = inner;
                            }

                            foreach (var key in value.AsDocument.Keys)
                            {
                                if (key.Length > 0 && inner.Seen.Add(key))
                                {
                                    inner.Names.Add(key);
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception)
            {
                // A collection that can't be read, such as one a lock holds, offers no fields.
                return SqlFieldSample.Empty;
            }

            return new SqlFieldSample(
                fields,
                nested.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<string>)pair.Value.Names, StringComparer.Ordinal));
        });
    }

    /// <summary>
    /// Whether a field can go bare among the keywords: SQL reads it as one word that is no keyword
    /// and doesn't start with <c>$</c>, which marks a collection or the document.
    /// </summary>
    private static bool IsPlainField(string name) =>
        SqlLanguage.IsWord(name)
        && name[0] != '$'
        && !SqlLanguage.Keywords.Contains(name, StringComparer.OrdinalIgnoreCase);

    private static List<SqlCompletionData> Matching(IEnumerable<SqlCompletionData> items, string prefix) =>
        items.Where(item => item.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList();

    /// <summary>
    /// The completion items of the collections, user collections first, each written as
    /// <see cref="SqlLanguage.Collection"/> writes it. A name SQL can't write is left out.
    /// </summary>
    public static IReadOnlyList<SqlCompletionData> Items(DatabaseCollections collections)
    {
        ArgumentNullException.ThrowIfNull(collections);

        return collections.User.Where(SqlLanguage.IsWord)
            .Select(name => new SqlCompletionData(SqlLanguage.Collection(name), SqlCompletionKind.Collection))
            .Concat(collections.System.Where(SqlLanguage.IsWord)
                .Select(name => new SqlCompletionData(SqlLanguage.Collection(name), SqlCompletionKind.SystemCollection)))
            .ToList();
    }

    /// <summary>
    /// Reads the collections on the worker and builds their items there. <c>$cols</c> reads the
    /// engine's header, which a create or a drop reaches only on commit, so the list holds the
    /// committed collections only: not those an open transaction created or dropped.
    /// </summary>
    public static Task<IReadOnlyList<SqlCompletionData>> LoadAsync(DatabaseWorker worker)
    {
        ArgumentNullException.ThrowIfNull(worker);

        return worker.RunAsync(database =>
        {
            var user = new List<string>();
            var system = new List<string>();
            using (var reader = database.Execute("SELECT name, type FROM $cols"))
            {
                while (reader.Read())
                {
                    var name = reader.Current["name"].AsString;
                    (reader.Current["type"].AsString == "system" ? system : user).Add(name);
                }
            }

            user.Sort(StringComparer.OrdinalIgnoreCase);
            system.Sort(StringComparer.Ordinal);
            return Items(new DatabaseCollections(user, system));
        });
    }

    /// <summary>
    /// Whether running the statement may add, drop or rename a collection, or undo that: anything
    /// but a <c>SELECT</c> without <c>INTO</c>, an <c>EXPLAIN</c>, a <c>PRAGMA</c>, a
    /// <c>CHECKPOINT</c> or a <c>BEGIN</c>.
    /// </summary>
    public static bool MayChangeCollections(SqlStatement statement)
    {
        ArgumentNullException.ThrowIfNull(statement);

        return statement.Command switch
        {
            SqlCommand.Select => SqlTokenizer.Read(statement.Text)
                .Any(token => token.Kind == SqlTokenKind.Word && string.Equals(token.Value, "INTO", StringComparison.OrdinalIgnoreCase)),
            SqlCommand.Explain or SqlCommand.Pragma or SqlCommand.Checkpoint or SqlCommand.Begin => false,
            _ => true,
        };
    }
}
