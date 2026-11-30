# Micro benchmark baseline

Recorded at commit c8f7af35 (after optimization waves A-D), category MICRO,
default BenchmarkDotNet job, in-process toolchain, on the same machine for both runtimes:

```bash
dotnet run -c Release -f net10.0 --project PlainBytes.LiteDB.Benchmarks -- --anyCategories MICRO --inProcess
dotnet run -c Release -f net11.0 --project PlainBytes.LiteDB.Benchmarks -- --anyCategories MICRO --inProcess
```

`*-report-full.json` files can be compared with a new run (Statistics.Mean, Memory.BytesAllocatedPerOperation).
Absolute numbers depend on the machine: compare runs made on the same machine.

# Long (end-to-end) benchmark baseline

`long/net10.0` and `long/net11.0`: recorded at commit 46460a6b, categories DATA_GEN, QUERIES, INSERTION, DELETION
(399 cases each), in-process toolchain. Per-iteration `Measurements` were stripped from the JSON to keep it small.

```bash
dotnet run -c Release -f net10.0 --project PlainBytes.LiteDB.Benchmarks -- --anyCategories DATA_GEN QUERIES INSERTION DELETION --inProcess
```

Compare two result folders (geometric mean of the ratio over all parameter combinations):

```bash
python3 PlainBytes.LiteDB.Benchmarks/compare-reports.py <before-folder> <after-folder>   # folders with *-report-full.json, e.g. BenchmarkDotNet.Artifacts/results
```

Notes:
- The benchmarks create `Lite.db` in the working directory. Compare runs made from the same directory on the same
  file system: a tmpfs (RAM) working directory makes INSERTION/DELETION several times faster than a disk.
- INSERTION/DELETION cases that commit per operation (`*WithLoop`, `DropCollectionAndRecreate`) are dominated by
  fsync and vary up to ~35% between identical runs; repeat them alternately before drawing conclusions.

Summary vs the pre-optimization code (2170a9fd), net10, same machine:
- queries: -15% to -40% time, -23% to -46% allocation;
- inserts/deletes: -3% to -33% time (A/B alternated on disk), -21% to -56% allocation;
- net11 vs net10 with the same code: a further -13% time overall, allocation unchanged.

# Comparison with upstream LiteDB 5.0.21

`upstream/net10.0` and `upstream/net11.0`: category UPSTREAM (`Benchmarks/Upstream/VsUpstream*.cs`). Every operation
runs on the upstream `LiteDB` NuGet package (baseline) and on PlainBytes.LiteDB in the same process; the Ratio column
is PlainBytes / upstream. Engine databases of both libraries are created in the same temp folder.

```bash
dotnet run -c Release -f net10.0 --project PlainBytes.LiteDB.Benchmarks -- --anyCategories UPSTREAM --inProcess
```

Recorded at commit 92c2b79b, net10 (time ratio / allocation ratio):
- FindById 0.53 / 0.43, FindOneByIndex 0.55 / 0.42, Count 0.65 / 0.63, IndexRange and FullScanFilter 0.77 / 0.79,
  ORDER BY without index 0.80 / 0.76, UpdateAndCheckpoint 0.90 / 0.55, new db + InsertBulk(1000) 0.75-0.83 / 0.48;
- BSON serialize/deserialize 0.75-0.83 / 0.71-0.83, JSON serialize 0.70 / 0.89, JSON deserialize 0.96;
- mapper ToObject 0.75 / 0.66, ToDocument 0.87 / 0.97;
- expression parse 0.13 (repeated source: served by the parse cache), evaluate 0.60-0.98, projection 0.86-0.99.
