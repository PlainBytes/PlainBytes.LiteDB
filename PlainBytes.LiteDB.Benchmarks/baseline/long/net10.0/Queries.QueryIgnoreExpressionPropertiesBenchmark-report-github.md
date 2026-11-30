```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method                | DatasetSize | ConnectionType | Password       | Mean        | Error     | StdDev   | Ratio | Gen0     | Gen1     | Allocated  | Alloc Ratio |
|---------------------- |------------ |--------------- |--------------- |------------:|----------:|---------:|------:|---------:|---------:|-----------:|------------:|
| **DeserializeBaseline**   | **10**          | **Direct**         | **?**              |    **16.47 μs** |  **0.047 μs** | **0.039 μs** |  **1.00** |   **1.5869** |   **0.0305** |   **25.98 KB** |        **1.00** |
| DeserializeWithIgnore | 10          | Direct         | ?              |    16.47 μs |  0.048 μs | 0.042 μs |  1.00 |   1.5564 |   0.0305 |   25.84 KB |        0.99 |
|                       |             |                |                |             |           |          |       |          |          |            |             |
| **DeserializeBaseline**   | **10**          | **Direct**         | **SecurePassword** |    **16.79 μs** |  **0.041 μs** | **0.034 μs** |  **1.00** |   **1.5869** |   **0.0305** |   **26.23 KB** |        **1.00** |
| DeserializeWithIgnore | 10          | Direct         | SecurePassword |    16.31 μs |  0.060 μs | 0.054 μs |  0.97 |   1.5564 |   0.0305 |   25.72 KB |        0.98 |
|                       |             |                |                |             |           |          |       |          |          |            |             |
| **DeserializeBaseline**   | **50**          | **Direct**         | **?**              |    **38.04 μs** |  **0.058 μs** | **0.051 μs** |  **1.00** |   **3.5400** |   **0.1221** |   **58.23 KB** |        **1.00** |
| DeserializeWithIgnore | 50          | Direct         | ?              |    37.19 μs |  0.074 μs | 0.070 μs |  0.98 |   3.4790 |   0.1221 |    57.2 KB |        0.98 |
|                       |             |                |                |             |           |          |       |          |          |            |             |
| **DeserializeBaseline**   | **50**          | **Direct**         | **SecurePassword** |    **38.15 μs** |  **0.069 μs** | **0.064 μs** |  **1.00** |   **3.5400** |   **0.1221** |   **58.44 KB** |        **1.00** |
| DeserializeWithIgnore | 50          | Direct         | SecurePassword |    37.62 μs |  0.039 μs | 0.035 μs |  0.99 |   3.4790 |   0.1221 |   57.77 KB |        0.99 |
|                       |             |                |                |             |           |          |       |          |          |            |             |
| **DeserializeBaseline**   | **100**         | **Direct**         | **?**              |    **65.18 μs** |  **0.192 μs** | **0.179 μs** |  **1.00** |   **5.9814** |   **0.2441** |   **99.44 KB** |        **1.00** |
| DeserializeWithIgnore | 100         | Direct         | ?              |    63.18 μs |  0.178 μs | 0.166 μs |  0.97 |   5.8594 |   0.2441 |   97.22 KB |        0.98 |
|                       |             |                |                |             |           |          |       |          |          |            |             |
| **DeserializeBaseline**   | **100**         | **Direct**         | **SecurePassword** |    **64.45 μs** |  **0.121 μs** | **0.113 μs** |  **1.00** |   **5.9814** |   **0.2441** |   **98.88 KB** |        **1.00** |
| DeserializeWithIgnore | 100         | Direct         | SecurePassword |    63.46 μs |  0.124 μs | 0.116 μs |  0.98 |   5.8594 |   0.2441 |   97.23 KB |        0.98 |
|                       |             |                |                |             |           |          |       |          |          |            |             |
| **DeserializeBaseline**   | **500**         | **Direct**         | **?**              |   **261.49 μs** |  **0.451 μs** | **0.422 μs** |  **1.00** |  **24.4141** |   **2.9297** |  **406.56 KB** |        **1.00** |
| DeserializeWithIgnore | 500         | Direct         | ?              |   254.43 μs |  0.324 μs | 0.271 μs |  0.97 |  23.9258 |   2.9297 |   396.9 KB |        0.98 |
|                       |             |                |                |             |           |          |       |          |          |            |             |
| **DeserializeBaseline**   | **500**         | **Direct**         | **SecurePassword** |   **261.96 μs** |  **0.434 μs** | **0.406 μs** |  **1.00** |  **24.4141** |   **3.4180** |  **406.46 KB** |        **1.00** |
| DeserializeWithIgnore | 500         | Direct         | SecurePassword |   255.89 μs |  0.301 μs | 0.282 μs |  0.98 |  23.9258 |   3.4180 |  397.03 KB |        0.98 |
|                       |             |                |                |             |           |          |       |          |          |            |             |
| **DeserializeBaseline**   | **1000**        | **Direct**         | **?**              |   **503.88 μs** |  **0.598 μs** | **0.559 μs** |  **1.00** |  **46.8750** |   **9.7656** |  **779.95 KB** |        **1.00** |
| DeserializeWithIgnore | 1000        | Direct         | ?              |   492.03 μs |  1.005 μs | 0.839 μs |  0.98 |  45.8984 |   8.7891 |  762.39 KB |        0.98 |
|                       |             |                |                |             |           |          |       |          |          |            |             |
| **DeserializeBaseline**   | **1000**        | **Direct**         | **SecurePassword** |   **504.56 μs** |  **0.686 μs** | **0.642 μs** |  **1.00** |  **46.8750** |   **9.7656** |  **780.01 KB** |        **1.00** |
| DeserializeWithIgnore | 1000        | Direct         | SecurePassword |   491.24 μs |  1.000 μs | 0.936 μs |  0.97 |  45.8984 |   8.7891 |   762.1 KB |        0.98 |
|                       |             |                |                |             |           |          |       |          |          |            |             |
| **DeserializeBaseline**   | **5000**        | **Direct**         | **?**              | **2,612.94 μs** |  **4.126 μs** | **3.657 μs** |  **1.00** | **238.2813** | **101.5625** | **3955.13 KB** |        **1.00** |
| DeserializeWithIgnore | 5000        | Direct         | ?              | 2,543.31 μs |  9.278 μs | 8.679 μs |  0.97 | 234.3750 |  85.9375 | 3866.99 KB |        0.98 |
|                       |             |                |                |             |           |          |       |          |          |            |             |
| **DeserializeBaseline**   | **5000**        | **Direct**         | **SecurePassword** | **2,613.61 μs** | **10.318 μs** | **9.652 μs** |  **1.00** | **238.2813** |  **93.7500** | **3954.24 KB** |        **1.00** |
| DeserializeWithIgnore | 5000        | Direct         | SecurePassword | 2,532.41 μs |  4.779 μs | 4.237 μs |  0.97 | 234.3750 |  78.1250 |  3868.4 KB |        0.98 |
|                       |             |                |                |             |           |          |       |          |          |            |             |
| **DeserializeBaseline**   | **10000**       | **Direct**         | **?**              | **5,292.69 μs** | **10.131 μs** | **8.981 μs** |  **1.00** | **476.5625** | **250.0000** | **7891.42 KB** |        **1.00** |
| DeserializeWithIgnore | 10000       | Direct         | ?              | 5,211.63 μs |  6.976 μs | 6.526 μs |  0.98 | 468.7500 | 250.0000 | 7712.99 KB |        0.98 |
|                       |             |                |                |             |           |          |       |          |          |            |             |
| **DeserializeBaseline**   | **10000**       | **Direct**         | **SecurePassword** | **5,599.59 μs** |  **5.725 μs** | **5.355 μs** |  **1.00** | **476.5625** | **234.3750** | **7888.42 KB** |        **1.00** |
| DeserializeWithIgnore | 10000       | Direct         | SecurePassword | 5,196.52 μs |  5.087 μs | 4.510 μs |  0.93 | 468.7500 | 250.0000 | 7713.78 KB |        0.98 |
