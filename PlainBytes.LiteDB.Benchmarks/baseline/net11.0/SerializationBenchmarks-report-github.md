```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method                | Document | Mean           | Error       | StdDev       | Gen0     | Gen1     | Gen2    | Allocated |
|---------------------- |--------- |---------------:|------------:|-------------:|---------:|---------:|--------:|----------:|
| **BsonSerialize**         | **large**    |   **278,558.9 ns** |   **342.49 ns** |    **303.61 ns** |  **38.0859** |  **38.0859** | **38.0859** |  **219327 B** |
| BsonDeserialize       | large    |   298,682.0 ns | 2,928.16 ns |  2,445.15 ns |  52.7344 |  22.9492 |       - |  886804 B |
| JsonSerialize         | large    |   311,627.0 ns | 6,004.85 ns |  8,219.50 ns |  89.8438 |  70.8008 | 62.5000 |  713898 B |
| JsonSerializePretty   | large    |   425,527.6 ns | 8,435.08 ns | 19,882.49 ns | 134.2773 | 108.8867 | 96.1914 | 1061403 B |
| JsonDeserialize       | large    | 1,024,312.3 ns | 9,702.60 ns |  8,601.10 ns | 179.6875 |  87.8906 |       - | 3033961 B |
| JsonDeserializePretty | large    | 1,142,271.2 ns | 8,789.24 ns |  7,791.44 ns | 179.6875 |  87.8906 |       - | 3033961 B |
| CompareDocuments      | large    |   387,250.2 ns | 1,662.75 ns |  1,473.98 ns |  52.7344 |  22.9492 |       - |  886804 B |
| **BsonSerialize**         | **small**    |       **704.9 ns** |     **4.54 ns** |      **4.25 ns** |   **0.0324** |        **-** |       **-** |     **544 B** |
| BsonDeserialize       | small    |       984.5 ns |     9.25 ns |      8.20 ns |   0.1812 |        - |       - |    3048 B |
| JsonSerialize         | small    |       952.2 ns |     4.98 ns |      4.42 ns |   0.1659 |   0.0010 |       - |    2776 B |
| JsonSerializePretty   | small    |     1,245.6 ns |     8.76 ns |      8.20 ns |   0.1965 |        - |       - |    3304 B |
| JsonDeserialize       | small    |     3,153.7 ns |    19.47 ns |     17.26 ns |   0.6638 |   0.0038 |       - |   11152 B |
| JsonDeserializePretty | small    |     3,440.5 ns |    37.56 ns |     31.37 ns |   0.6638 |   0.0038 |       - |   11152 B |
| CompareDocuments      | small    |     1,473.2 ns |    27.65 ns |     23.09 ns |   0.1812 |        - |       - |    3048 B |
