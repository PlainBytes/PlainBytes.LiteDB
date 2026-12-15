namespace PlainBytes.LiteDB.Studio.Tests.Services;

/// <summary>A temporary folder for database files, deleted on dispose.</summary>
internal sealed class TempFolder : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("litedb-studio-");

    public string File(string name) => Path.Combine(_directory.FullName, name);

    /// <summary>Creates a database file with the given collections, each holding one document.</summary>
    public string CreateDatabase(string name, string? password = null, params string[] collections)
    {
        var filename = File(name);
        using var database = new LiteDatabase(new ConnectionString { Filename = filename, Password = password });
        foreach (var collection in collections)
        {
            database.GetCollection(collection).Insert(new BsonDocument { ["name"] = collection });
        }

        return filename;
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
