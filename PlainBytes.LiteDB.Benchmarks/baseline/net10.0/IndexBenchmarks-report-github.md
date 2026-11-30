```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method                | Mean     | Error    | StdDev   | Gen0      | Gen1      | Gen2     | Allocated |
|---------------------- |---------:|---------:|---------:|----------:|----------:|---------:|----------:|
| Insert2000WithIndexes | 23.33 ms | 0.228 ms | 0.213 ms | 3031.2500 | 1000.0000 | 750.0000 |  41.54 MB |
