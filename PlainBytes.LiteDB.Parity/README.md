# Parity tests

Differential tests between **upstream LiteDB 5.0.21** (NuGet) and **PlainBytes.LiteDB**. Every scenario runs on both
libraries, and the observable results must be identical: bytes, text, ordering, errors and data files. This is the
safety net for performance work: an optimization must not change behavior or the file format.

## Layout

| Project | Purpose |
|---|---|
| `Contracts` | `IParityDriver`: library-neutral API (strings, hex). |
| `Driver/` | Shared driver source: generator, describer, expressions, mapper/LINQ cases, database workload. |
| `Driver.Upstream` | Compiles `Driver/` against the `LiteDB` NuGet package (`UPSTREAM` defined). |
| `Driver.Current` | Compiles `Driver/` against `PlainBytes.LiteDB`. |
| `Tests` | xunit tests comparing the two drivers. |

The driver source is compiled against both libraries. As a result, a public API break in PlainBytes.LiteDB shows up
as a compile error in `Driver.Current`.

## What is covered

- **BSON:** byte-exact serialization of generated documents (all types, edge values, nested, >8KB, unicode, invalid
  unicode); cross deserialization, field projection, round trips.
- **JSON:** serialization (compact/pretty, several cultures) and parsing of valid and invalid input.
- **Values:** `CompareTo`/`Equals`/operators across all types and collations; conversions; ObjectId vectors.
- **Expressions:** about 400 expressions parsed and evaluated (default, ordinal and de-DE), plus the registered
  methods.
- **Mapper:** `ToDocument` and round trips of many models and options; LINQ to `BsonExpression` translation.
- **Database:** seeded workloads (CRUD, bulk, indexes, SQL, transactions, FileStorage, DbRef, rebuild, checkpoints)
  under several collations, plain and encrypted.
  - Every operation result must match.
  - Each library reads the other's file (logical dump plus `$dump`/`$page_list`).
  - Plain files must be byte-identical. The only masked values are the header creation time and FileStorage
    `uploadDate`.
  - Crash recovery from an un-checkpointed log.
  - Continuing to write each other's files.
- **Golden files:** `Tests/Golden/*.db`, written by upstream 5.0.21, plus the LiteDB v4 files from
  `PlainBytes.LiteDB.Tests/Resources` (upgrade).

## Running

```bash
dotnet test PlainBytes.LiteDB.Parity/Tests
# with only the .NET 10 SDK installed:
LiteDbTargetFrameworks=net10.0 dotnet test PlainBytes.LiteDB.Parity/Tests
```

- `PARITY_STACK=1` appends stack traces to error descriptions. This is for diagnostics only, because it makes the
  outputs differ.
- `PARITY_GENERATE_GOLDEN=1` makes `Generate_Golden_Files` rewrite `Tests/Golden` with upstream.

## Known divergences

Intended differences, such as bug fixes and features of this fork, are listed in
`Tests/Infrastructure/KnownDivergences.cs` with a reason. An entry fails when the outputs become identical again, so
the list stays accurate.

## Determinism notes

- Both libraries pick skip-list levels from a process-wide `Random`. The drivers reset it before every workload or
  dump (`Determinism.ResetRandomizer`), and database tests run in a non-parallel collection.
- `Collation.Default` captures the current culture on first use. The test module initializer pins `en-US` and
  initializes both libraries.
