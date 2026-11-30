```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method              | Password       | Mean          | Error       | StdDev      | Gen0      | Gen1     | Gen2    | Allocated   |
|-------------------- |--------------- |--------------:|------------:|------------:|----------:|---------:|--------:|------------:|
| **FindById**            | **?**              |      **9.423 μs** |   **0.1397 μs** |   **0.1239 μs** |    **0.9766** |   **0.0305** |       **-** |    **16.16 KB** |
| FindOneByIndex      | ?              |     13.306 μs |   0.1886 μs |   0.1764 μs |    1.1292 |   0.0305 |       - |    18.48 KB |
| IndexRange          | ?              |  6,982.167 μs | 118.8842 μs | 111.2043 μs |  968.7500 | 398.4375 |       - | 15944.48 KB |
| FullScanFilter      | ?              |  8,472.629 μs |  76.6084 μs |  71.6595 μs | 1203.1250 | 281.2500 |       - | 19875.13 KB |
| OrderByWithoutIndex | ?              | 10,034.688 μs | 152.0496 μs | 142.2273 μs | 1171.8750 | 437.5000 |       - | 19520.14 KB |
| Count               | ?              |  2,704.034 μs |  22.2768 μs |  20.8378 μs |  386.7188 | 121.0938 | 15.6250 |  6211.18 KB |
| UpdateAndCheckpoint | ?              |    106.131 μs |   1.4666 μs |   1.3001 μs |    2.8076 |   0.1221 |       - |    47.52 KB |
| **FindById**            | **SecurePassword** |      **9.388 μs** |   **0.1004 μs** |   **0.0839 μs** |    **0.9766** |   **0.0305** |       **-** |    **16.09 KB** |
| FindOneByIndex      | SecurePassword |     14.136 μs |   0.1196 μs |   0.1118 μs |    1.1749 |   0.0305 |       - |    19.38 KB |
| IndexRange          | SecurePassword |  6,432.891 μs |  41.7285 μs |  39.0328 μs |  968.7500 | 398.4375 |       - | 15950.27 KB |
| FullScanFilter      | SecurePassword |  7,666.511 μs |  44.4440 μs |  41.5729 μs | 1203.1250 | 296.8750 |       - | 19877.91 KB |
| OrderByWithoutIndex | SecurePassword |  8,319.278 μs |  35.1595 μs |  29.3598 μs | 1171.8750 | 437.5000 |       - | 19520.67 KB |
| Count               | SecurePassword |  2,497.044 μs |  17.4340 μs |  16.3078 μs |  386.7188 | 128.9063 | 15.6250 |  6214.68 KB |
| UpdateAndCheckpoint | SecurePassword |    122.281 μs |   1.9878 μs |   1.7621 μs |    2.9297 |        - |       - |    50.04 KB |
