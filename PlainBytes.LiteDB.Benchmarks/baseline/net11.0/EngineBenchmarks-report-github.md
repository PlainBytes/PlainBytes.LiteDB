```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method              | Password       | Mean         | Error      | StdDev     | Gen0      | Gen1     | Gen2    | Allocated   |
|-------------------- |--------------- |-------------:|-----------:|-----------:|----------:|---------:|--------:|------------:|
| **FindById**            | **?**              |     **8.176 μs** |  **0.0288 μs** |  **0.0256 μs** |    **0.9766** |   **0.0305** |       **-** |    **16.07 KB** |
| FindOneByIndex      | ?              |    11.612 μs |  0.1264 μs |  0.1120 μs |    1.0986 |   0.0305 |       - |    18.39 KB |
| IndexRange          | ?              | 6,239.304 μs | 52.4202 μs | 46.4692 μs |  968.7500 | 398.4375 |       - | 15944.35 KB |
| FullScanFilter      | ?              | 7,337.609 μs | 16.7151 μs | 14.8175 μs | 1203.1250 | 289.0625 |       - | 19875.01 KB |
| OrderByWithoutIndex | ?              | 7,989.671 μs | 38.4002 μs | 35.9196 μs | 1171.8750 | 437.5000 |       - | 19520.04 KB |
| Count               | ?              | 2,470.625 μs | 15.1823 μs | 12.6779 μs |  386.7188 | 128.9063 | 15.6250 |   6211.1 KB |
| UpdateAndCheckpoint | ?              |    96.415 μs |  0.5782 μs |  0.4828 μs |    2.8076 |   0.1221 |       - |    47.29 KB |
| **FindById**            | **SecurePassword** |     **8.224 μs** |  **0.0379 μs** |  **0.0336 μs** |    **0.9766** |   **0.0305** |       **-** |    **15.99 KB** |
| FindOneByIndex      | SecurePassword |    12.188 μs |  0.0238 μs |  0.0223 μs |    1.1749 |   0.0305 |       - |    19.28 KB |
| IndexRange          | SecurePassword | 6,217.393 μs | 12.0636 μs | 10.0736 μs |  968.7500 | 398.4375 |       - | 15950.14 KB |
| FullScanFilter      | SecurePassword | 7,378.404 μs | 43.0100 μs | 40.2315 μs | 1203.1250 | 296.8750 |       - | 19877.82 KB |
| OrderByWithoutIndex | SecurePassword | 7,946.430 μs | 67.7111 μs | 60.0241 μs | 1171.8750 | 437.5000 |       - | 19520.57 KB |
| Count               | SecurePassword | 2,454.821 μs |  7.1178 μs |  6.3098 μs |  386.7188 | 128.9063 | 15.6250 |   6214.6 KB |
| UpdateAndCheckpoint | SecurePassword |   124.181 μs |  1.5992 μs |  1.3354 μs |    2.9297 |        - |       - |    49.81 KB |
