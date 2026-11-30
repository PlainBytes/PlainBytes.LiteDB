```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method                | Document | Mean           | Error       | StdDev      | Gen0     | Gen1     | Gen2    | Allocated |
|---------------------- |--------- |---------------:|------------:|------------:|---------:|---------:|--------:|----------:|
| **BsonSerialize**         | **large**    |   **324,632.3 ns** | **1,624.30 ns** | **1,439.90 ns** |  **38.0859** |  **38.0859** | **38.0859** |  **219301 B** |
| BsonDeserialize       | large    |   341,119.3 ns | 2,490.24 ns | 2,329.38 ns |  52.7344 |  22.9492 |       - |  886804 B |
| JsonSerialize         | large    |   304,419.8 ns | 3,707.76 ns | 3,967.26 ns |  89.3555 |  70.3125 | 62.0117 |  713822 B |
| JsonSerializePretty   | large    |   397,189.0 ns | 6,391.29 ns | 6,277.10 ns | 133.7891 | 109.3750 | 95.7031 | 1061406 B |
| JsonDeserialize       | large    |   981,540.4 ns | 4,059.83 ns | 3,390.15 ns | 179.6875 |  87.8906 |       - | 3033960 B |
| JsonDeserializePretty | large    | 1,121,454.6 ns | 3,428.97 ns | 3,039.70 ns | 179.6875 |  87.8906 |       - | 3033960 B |
| CompareDocuments      | large    |   411,761.0 ns |   816.40 ns |   763.67 ns |  52.7344 |  22.9492 |       - |  886804 B |
| **BsonSerialize**         | **small**    |       **793.2 ns** |     **1.71 ns** |     **1.52 ns** |   **0.0324** |        **-** |       **-** |     **544 B** |
| BsonDeserialize       | small    |     1,029.0 ns |     3.48 ns |     2.91 ns |   0.1812 |        - |       - |    3048 B |
| JsonSerialize         | small    |       959.3 ns |     5.91 ns |     5.24 ns |   0.1659 |        - |       - |    2776 B |
| JsonSerializePretty   | small    |     1,264.5 ns |     4.86 ns |     4.55 ns |   0.1965 |        - |       - |    3304 B |
| JsonDeserialize       | small    |     3,022.1 ns |    11.21 ns |     9.94 ns |   0.6638 |   0.0038 |       - |   11152 B |
| JsonDeserializePretty | small    |     3,293.5 ns |    28.34 ns |    26.51 ns |   0.6638 |   0.0038 |       - |   11152 B |
| CompareDocuments      | small    |     1,565.2 ns |     1.90 ns |     1.58 ns |   0.1812 |        - |       - |    3048 B |
