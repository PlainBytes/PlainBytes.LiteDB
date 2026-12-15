# PlainBytes.LiteDB

[![CI](https://github.com/PlainBytes/PlainBytes.LiteDB/actions/workflows/ci.yml/badge.svg)](https://github.com/PlainBytes/PlainBytes.LiteDB/actions/workflows/ci.yml)

PlainBytes.LiteDB is a maintained fork of [LiteDB 5](https://github.com/litedb-org/LiteDB), the embedded NoSQL document store for .NET that keeps your data in a single file, for .NET 10 and .NET 11.

## Install

```sh
dotnet add package PlainBytes.LiteDB
```

## Use

```csharp
using PlainBytes.LiteDB;

public class Customer
{
    public int Id { get; set; }
    public string Name { get; set; }
    public int Age { get; set; }
    public string[] Phones { get; set; }
    public bool IsActive { get; set; }
}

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
```

What you get is LiteDB 5: a serverless document store with a MongoDB-like API, ACID transactions, a write-ahead log, encrypted data files, POCO mapping by attributes or a fluent mapper, file storage, indexes, and LINQ and SQL-like queries, all in one assembly.

How the fork differs from upstream:

- It targets .NET 10 and .NET 11 only. There are no .NET Framework or .NET Standard builds.
- Data files are compatible with upstream LiteDB 5.0.21. The file format is byte-identical, so either library can open the same file.
- The public API is close to upstream's, but it may differ slightly. The root namespace is `PlainBytes.LiteDB` instead of `LiteDB`.
- It's faster and allocates less. Against upstream 5.0.21 on .NET 10, `FindById` takes about 0.53x the time and 0.43x the allocation, BSON serialization and deserialization take 0.75x to 0.83x the time, and a bulk insert takes 0.75x to 0.83x the time with 0.48x the allocation. The [benchmark baseline](PlainBytes.LiteDB.Benchmarks/baseline/README.md) has the full comparison and how to run it.
- Behaviour is checked against upstream 5.0.21 by a differential [parity test suite](PlainBytes.LiteDB.Parity/README.md). Every scenario runs on both libraries and must give the same results, errors and data files. The intended differences, such as bug fixes, are listed in [KnownDivergences.cs](PlainBytes.LiteDB.Parity/Tests/Infrastructure/KnownDivergences.cs).

## Studio

LiteDB Studio is our own desktop app for this fork, for Windows, Linux and macOS. It opens LiteDB files so you can run SQL, browse and edit documents, manage indexes and stored files, and import and export JSON and CSV. It is not the LiteDB Studio that upstream LiteDB lists.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/studio/sql-editor-dark.png">
  <img alt="LiteDB Studio with shop.db open in the sidebar, a SQL tab that selects active customers by name, and the matching documents in a grid below the editor." src="docs/img/studio/sql-editor-light.png">
</picture>

Releases include a self-contained zip for Windows, Linux and macOS on Apple silicon. See [LiteDB Studio](docs/studio.md) to download, run and use it.

## Docs

- [Overview](docs/index.md)
- [LiteDB Studio](docs/studio.md)

Upstream's documentation still describes most of the API: see the [LiteDB documentation](https://www.litedb.org/docs/). Use the `PlainBytes.LiteDB` namespace where its examples use `LiteDB`.

Tools and plugins listed by upstream LiteDB are built for the upstream package, not for this fork.

## Contributing

Run `git config core.hooksPath .githooks` once after cloning, so commit messages and pre-commit checks follow the PlainBytes git conventions. Pull requests need exactly one release label: `breaking`, `feature`, `fix`, `docs`, `dependencies` or `skip-changelog`.

Before you open a pull request, run both test projects, `PlainBytes.LiteDB.Tests` and `PlainBytes.LiteDB.Parity/Tests`, in Debug and in Release. The Debug build also runs the tests of internal classes.

```sh
dotnet test --configuration Debug
dotnet test --configuration Release
```

## Security

To report a vulnerability, see [SECURITY.md](SECURITY.md).

## License

MIT. See [LICENSE](LICENSE). LiteDB was created by Maurício David, and this fork builds on his work and that of the LiteDB contributors.
