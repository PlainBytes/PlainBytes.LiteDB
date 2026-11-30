```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method                | Mean     | Error    | StdDev   | Gen0      | Gen1      | Gen2     | Allocated |
|---------------------- |---------:|---------:|---------:|----------:|----------:|---------:|----------:|
| Insert2000WithIndexes | 22.86 ms | 0.178 ms | 0.167 ms | 3031.2500 | 1000.0000 | 750.0000 |  41.51 MB |
