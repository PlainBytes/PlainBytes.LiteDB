```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method         | Mean         | Error     | StdDev    | Gen0     | Allocated |
|--------------- |-------------:|----------:|----------:|---------:|----------:|
| ToDocument     |     1.334 μs | 0.0049 μs | 0.0046 μs |   0.1774 |    2976 B |
| ToObject       |     1.323 μs | 0.0020 μs | 0.0019 μs |   0.0439 |     744 B |
| ToDocument1000 | 1,306.981 μs | 4.6437 μs | 4.3437 μs | 175.7813 | 2949387 B |
| ToObject1000   | 1,368.353 μs | 5.4990 μs | 4.8747 μs |  42.9688 |  744017 B |
