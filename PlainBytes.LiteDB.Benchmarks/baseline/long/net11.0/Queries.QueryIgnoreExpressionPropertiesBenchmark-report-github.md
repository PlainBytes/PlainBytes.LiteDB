```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method                | DatasetSize | ConnectionType | Password       | Mean        | Error     | StdDev    | Ratio | Gen0     | Gen1     | Allocated  | Alloc Ratio |
|---------------------- |------------ |--------------- |--------------- |------------:|----------:|----------:|------:|---------:|---------:|-----------:|------------:|
| **DeserializeBaseline**   | **10**          | **Direct**         | **?**              |    **14.85 μs** |  **0.053 μs** |  **0.049 μs** |  **1.00** |   **1.5717** |   **0.0458** |   **25.89 KB** |        **1.00** |
| DeserializeWithIgnore | 10          | Direct         | ?              |    15.12 μs |  0.023 μs |  0.021 μs |  1.02 |   1.5717 |   0.0458 |   25.72 KB |        0.99 |
|                       |             |                |                |             |           |           |       |          |          |            |             |
| **DeserializeBaseline**   | **10**          | **Direct**         | **SecurePassword** |    **14.85 μs** |  **0.024 μs** |  **0.022 μs** |  **1.00** |   **1.5717** |   **0.0458** |   **25.84 KB** |        **1.00** |
| DeserializeWithIgnore | 10          | Direct         | SecurePassword |    15.12 μs |  0.037 μs |  0.033 μs |  1.02 |   1.5717 |   0.0458 |   25.81 KB |        1.00 |
|                       |             |                |                |             |           |           |       |          |          |            |             |
| **DeserializeBaseline**   | **50**          | **Direct**         | **?**              |    **33.70 μs** |  **0.119 μs** |  **0.111 μs** |  **1.00** |   **3.5400** |   **0.1221** |   **58.23 KB** |        **1.00** |
| DeserializeWithIgnore | 50          | Direct         | ?              |    33.54 μs |  0.088 μs |  0.078 μs |  1.00 |   3.4790 |   0.1221 |   57.01 KB |        0.98 |
|                       |             |                |                |             |           |           |       |          |          |            |             |
| **DeserializeBaseline**   | **50**          | **Direct**         | **SecurePassword** |    **34.17 μs** |  **0.086 μs** |  **0.071 μs** |  **1.00** |   **3.5400** |   **0.1221** |   **58.52 KB** |        **1.00** |
| DeserializeWithIgnore | 50          | Direct         | SecurePassword |    33.85 μs |  0.055 μs |  0.051 μs |  0.99 |   3.4790 |   0.1221 |   57.39 KB |        0.98 |
|                       |             |                |                |             |           |           |       |          |          |            |             |
| **DeserializeBaseline**   | **100**         | **Direct**         | **?**              |    **57.69 μs** |  **0.164 μs** |  **0.154 μs** |  **1.00** |   **6.0425** |   **0.3052** |   **98.81 KB** |        **1.00** |
| DeserializeWithIgnore | 100         | Direct         | ?              |    57.37 μs |  0.158 μs |  0.148 μs |  0.99 |   5.9204 |   0.3052 |   97.02 KB |        0.98 |
|                       |             |                |                |             |           |           |       |          |          |            |             |
| **DeserializeBaseline**   | **100**         | **Direct**         | **SecurePassword** |    **57.81 μs** |  **0.100 μs** |  **0.083 μs** |  **1.00** |   **6.0425** |   **0.3052** |   **98.82 KB** |        **1.00** |
| DeserializeWithIgnore | 100         | Direct         | SecurePassword |    57.37 μs |  0.178 μs |  0.167 μs |  0.99 |   5.9204 |   0.3052 |   97.22 KB |        0.98 |
|                       |             |                |                |             |           |           |       |          |          |            |             |
| **DeserializeBaseline**   | **500**         | **Direct**         | **?**              |   **234.54 μs** |  **0.789 μs** |  **0.738 μs** |  **1.00** |  **24.6582** |   **3.9063** |   **406.7 KB** |        **1.00** |
| DeserializeWithIgnore | 500         | Direct         | ?              |   232.63 μs |  0.277 μs |  0.246 μs |  0.99 |  24.1699 |   3.1738 |  396.98 KB |        0.98 |
|                       |             |                |                |             |           |           |       |          |          |            |             |
| **DeserializeBaseline**   | **500**         | **Direct**         | **SecurePassword** |   **236.14 μs** |  **0.392 μs** |  **0.366 μs** |  **1.00** |  **24.6582** |   **3.1738** |  **406.74 KB** |        **1.00** |
| DeserializeWithIgnore | 500         | Direct         | SecurePassword |   233.23 μs |  0.531 μs |  0.471 μs |  0.99 |  24.1699 |   2.9297 |  397.17 KB |        0.98 |
|                       |             |                |                |             |           |           |       |          |          |            |             |
| **DeserializeBaseline**   | **1000**        | **Direct**         | **?**              |   **452.84 μs** |  **0.461 μs** |  **0.432 μs** |  **1.00** |  **47.3633** |   **9.2773** |  **779.39 KB** |        **1.00** |
| DeserializeWithIgnore | 1000        | Direct         | ?              |   446.36 μs |  1.142 μs |  1.012 μs |  0.99 |  46.3867 |   9.2773 |  762.25 KB |        0.98 |
|                       |             |                |                |             |           |           |       |          |          |            |             |
| **DeserializeBaseline**   | **1000**        | **Direct**         | **SecurePassword** |   **450.27 μs** |  **0.739 μs** |  **0.691 μs** |  **1.00** |  **47.3633** |   **9.2773** |  **779.85 KB** |        **1.00** |
| DeserializeWithIgnore | 1000        | Direct         | SecurePassword |   444.58 μs |  0.728 μs |  0.646 μs |  0.99 |  46.3867 |   9.2773 |  762.28 KB |        0.98 |
|                       |             |                |                |             |           |           |       |          |          |            |             |
| **DeserializeBaseline**   | **5000**        | **Direct**         | **?**              | **2,347.94 μs** |  **4.977 μs** |  **4.656 μs** |  **1.00** | **238.2813** |  **97.6563** | **3955.34 KB** |        **1.00** |
| DeserializeWithIgnore | 5000        | Direct         | ?              | 2,317.69 μs |  3.423 μs |  3.202 μs |  0.99 | 234.3750 |  82.0313 | 3868.33 KB |        0.98 |
|                       |             |                |                |             |           |           |       |          |          |            |             |
| **DeserializeBaseline**   | **5000**        | **Direct**         | **SecurePassword** | **2,350.03 μs** |  **1.571 μs** |  **1.392 μs** |  **1.00** | **242.1875** |  **97.6563** | **3957.85 KB** |        **1.00** |
| DeserializeWithIgnore | 5000        | Direct         | SecurePassword | 2,320.06 μs |  2.816 μs |  2.634 μs |  0.99 | 234.3750 |  82.0313 | 3868.32 KB |        0.98 |
|                       |             |                |                |             |           |           |       |          |          |            |             |
| **DeserializeBaseline**   | **10000**       | **Direct**         | **?**              | **4,828.21 μs** |  **8.657 μs** |  **7.229 μs** |  **1.00** | **476.5625** | **250.0000** | **7890.38 KB** |        **1.00** |
| DeserializeWithIgnore | 10000       | Direct         | ?              | 4,769.47 μs | 16.085 μs | 14.259 μs |  0.99 | 468.7500 | 250.0000 | 7711.68 KB |        0.98 |
|                       |             |                |                |             |           |           |       |          |          |            |             |
| **DeserializeBaseline**   | **10000**       | **Direct**         | **SecurePassword** | **4,823.22 μs** |  **5.200 μs** |  **4.342 μs** |  **1.00** | **476.5625** | **250.0000** | **7891.57 KB** |        **1.00** |
| DeserializeWithIgnore | 10000       | Direct         | SecurePassword | 4,776.22 μs |  9.871 μs |  9.233 μs |  0.99 | 468.7500 | 273.4375 | 7714.96 KB |        0.98 |
