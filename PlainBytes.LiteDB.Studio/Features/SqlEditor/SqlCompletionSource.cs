using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// The words a SQL tab's completion offers: the keywords and functions of <see cref="SqlLanguage"/>,
/// and the collections of its database, which the tab loads on its worker. Use it on the UI thread.
/// </summary>
public sealed class SqlCompletionSource
{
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
