# Micro benchmark baseline

Recorded at commit c8f7af35 (after optimization waves A-D), category MICRO,
default BenchmarkDotNet job, in-process toolchain, on the same machine for both runtimes:

```bash
dotnet run -c Release -f net10.0 --project PlainBytes.LiteDB.Benchmarks -- --anyCategories MICRO --inProcess
dotnet run -c Release -f net11.0 --project PlainBytes.LiteDB.Benchmarks -- --anyCategories MICRO --inProcess
```

`*-report-full.json` files can be compared with a new run (Statistics.Mean, Memory.BytesAllocatedPerOperation).
Absolute numbers depend on the machine: compare runs made on the same machine.
