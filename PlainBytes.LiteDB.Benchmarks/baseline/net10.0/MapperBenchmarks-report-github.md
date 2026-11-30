```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method         | Mean         | Error      | StdDev     | Gen0     | Allocated |
|--------------- |-------------:|-----------:|-----------:|---------:|----------:|
| ToDocument     |     1.401 μs |  0.0075 μs |  0.0063 μs |   0.1774 |    2976 B |
| ToObject       |     1.414 μs |  0.0277 μs |  0.0272 μs |   0.0439 |     744 B |
| ToDocument1000 | 1,491.347 μs | 10.8809 μs | 10.1780 μs | 175.7813 | 2949385 B |
| ToObject1000   | 1,448.177 μs | 17.5510 μs | 16.4172 μs |  42.9688 |  744016 B |
