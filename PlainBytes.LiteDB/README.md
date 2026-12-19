# PlainBytes.LiteDB

PlainBytes.LiteDB is a maintained fork of [LiteDB 5](https://github.com/litedb-org/LiteDB), the embedded NoSQL document store for .NET that keeps your data in a single file, for .NET 10 and .NET 11.

## Install

```sh
dotnet add package PlainBytes.LiteDB
```

## Use

```csharp
using PlainBytes.LiteDB;

// Open the database, or create it if it doesn't exist
using var db = new LiteDatabase("MyData.db");

var customers = db.GetCollection<Customer>("customers");

// Unique index on Name
customers.EnsureIndex(x => x.Name, true);

// Insert a document (Id is auto-incremented)
var customer = new Customer
{
    Name = "John Doe",
    Phones = new[] { "8000-0000", "9000-0000" },
    Age = 39,
    IsActive = true
};
customers.Insert(customer);

// Update it
customer.Name = "Joana Doe";
customers.Update(customer);

// Query with LINQ, or by id
var adults = customers.Find(x => x.Age > 20);
var same = customers.FindById(customer.Id);

public class Customer
{
    public int Id { get; set; }
    public string Name { get; set; }
    public int Age { get; set; }
    public string[] Phones { get; set; }
    public bool IsActive { get; set; }
}
```

What you get is LiteDB 5: a serverless document store with a MongoDB-like API, ACID transactions, a write-ahead log, encrypted data files, POCO mapping, file storage, indexes, and LINQ and SQL-like queries, all in one assembly.

## How it differs from LiteDB

- It targets .NET 10 and .NET 11 only. There are no .NET Framework or .NET Standard builds.
- Data files are compatible with LiteDB 5.0.21, so either library can open the same file.
- The root namespace is `PlainBytes.LiteDB` instead of `LiteDB`, and the public API may differ slightly.
- It's faster and allocates less. See the [benchmarks](https://github.com/PlainBytes/PlainBytes.LiteDB/blob/main/PlainBytes.LiteDB.Benchmarks/baseline/README.md).
- A [parity test suite](https://github.com/PlainBytes/PlainBytes.LiteDB/blob/main/PlainBytes.LiteDB.Parity/README.md) checks its behaviour against LiteDB 5.0.21.

## Docs

- [Overview](https://github.com/PlainBytes/PlainBytes.LiteDB/blob/main/docs/index.md)
- [LiteDB Studio](https://github.com/PlainBytes/PlainBytes.LiteDB/blob/main/docs/studio.md), our desktop app for browsing and editing data files
- [LiteDB documentation](https://www.litedb.org/docs/), which still describes most of the API. Use the `PlainBytes.LiteDB` namespace where its examples use `LiteDB`.

## License

MIT. See [LICENSE](https://github.com/PlainBytes/PlainBytes.LiteDB/blob/main/LICENSE). LiteDB was created by Maurício David, and this fork builds on his work and that of the LiteDB contributors.
