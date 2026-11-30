```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  InvocationCount=1  UnrollFactor=1  

```
| Method                    | DatasetSize | ConnectionType | Password       | Mean        | Error       | StdDev      | Median      | Ratio | RatioSD | Gen0      | Allocated   | Alloc Ratio |
|-------------------------- |------------ |--------------- |--------------- |------------:|------------:|------------:|------------:|------:|--------:|----------:|------------:|------------:|
| **DeleteAllExpression**       | **10**          | **Direct**         | **?**              |  **1,786.3 μs** |    **58.41 μs** |   **157.93 μs** |  **1,740.5 μs** |  **1.01** |    **0.12** |         **-** |   **120.26 KB** |        **1.00** |
| DeleteAllBsonExpression   | 10          | Direct         | ?              |  1,724.6 μs |    34.20 μs |    88.27 μs |  1,719.7 μs |  0.97 |    0.09 |         - |   114.11 KB |        0.95 |
| DropCollectionAndRecreate | 10          | Direct         | ?              |  1,709.2 μs |    46.41 μs |   130.15 μs |  1,704.5 μs |  0.96 |    0.11 |         - |    69.64 KB |        0.58 |
|                           |             |                |                |             |             |             |             |       |         |           |             |             |
| **DeleteAllExpression**       | **10**          | **Direct**         | **SecurePassword** |    **336.4 μs** |     **6.26 μs** |     **5.23 μs** |    **335.9 μs** |  **1.00** |    **0.02** |         **-** |   **115.25 KB** |        **1.00** |
| DeleteAllBsonExpression   | 10          | Direct         | SecurePassword |    294.1 μs |    11.71 μs |    32.26 μs |    296.7 μs |  0.87 |    0.10 |         - |   118.94 KB |        1.03 |
| DropCollectionAndRecreate | 10          | Direct         | SecurePassword |    516.0 μs |    10.09 μs |    14.79 μs |    515.9 μs |  1.53 |    0.05 |         - |    63.36 KB |        0.55 |
|                           |             |                |                |             |             |             |             |       |         |           |             |             |
| **DeleteAllExpression**       | **50**          | **Direct**         | **?**              |  **1,494.7 μs** |    **28.67 μs** |    **57.91 μs** |  **1,486.8 μs** |  **1.00** |    **0.05** |         **-** |   **480.18 KB** |        **1.00** |
| DeleteAllBsonExpression   | 50          | Direct         | ?              |  1,450.3 μs |    22.36 μs |    18.67 μs |  1,451.4 μs |  0.97 |    0.04 |         - |   454.79 KB |        0.95 |
| DropCollectionAndRecreate | 50          | Direct         | ?              |  1,543.2 μs |    29.72 μs |    36.49 μs |  1,555.2 μs |  1.03 |    0.05 |         - |   103.75 KB |        0.22 |
|                           |             |                |                |             |             |             |             |       |         |           |             |             |
| **DeleteAllExpression**       | **50**          | **Direct**         | **SecurePassword** |    **404.7 μs** |     **9.43 μs** |    **27.36 μs** |    **412.1 μs** |  **1.00** |    **0.10** |         **-** |   **447.32 KB** |        **1.00** |
| DeleteAllBsonExpression   | 50          | Direct         | SecurePassword |    393.0 μs |     7.83 μs |    18.15 μs |    388.4 μs |  0.98 |    0.08 |         - |   467.73 KB |        1.05 |
| DropCollectionAndRecreate | 50          | Direct         | SecurePassword |    492.4 μs |    19.65 μs |    57.00 μs |    466.9 μs |  1.22 |    0.16 |         - |   103.03 KB |        0.23 |
|                           |             |                |                |             |             |             |             |       |         |           |             |             |
| **DeleteAllExpression**       | **100**         | **Direct**         | **?**              |  **1,605.1 μs** |    **29.20 μs** |    **25.88 μs** |  **1,611.0 μs** |  **1.00** |    **0.02** |         **-** |   **933.45 KB** |        **1.00** |
| DeleteAllBsonExpression   | 100         | Direct         | ?              |  1,594.9 μs |    18.15 μs |    15.16 μs |  1,595.4 μs |  0.99 |    0.02 |         - |   932.93 KB |        1.00 |
| DropCollectionAndRecreate | 100         | Direct         | ?              |  1,549.7 μs |    28.57 μs |    62.72 μs |  1,536.9 μs |  0.97 |    0.04 |         - |   147.27 KB |        0.16 |
|                           |             |                |                |             |             |             |             |       |         |           |             |             |
| **DeleteAllExpression**       | **100**         | **Direct**         | **SecurePassword** |    **555.5 μs** |    **10.00 μs** |    **20.21 μs** |    **552.9 μs** |  **1.00** |    **0.05** |         **-** |   **935.95 KB** |        **1.00** |
| DeleteAllBsonExpression   | 100         | Direct         | SecurePassword |    559.3 μs |    11.02 μs |    21.23 μs |    558.6 μs |  1.01 |    0.05 |         - |   918.46 KB |        0.98 |
| DropCollectionAndRecreate | 100         | Direct         | SecurePassword |    474.3 μs |     6.57 μs |     5.49 μs |    474.5 μs |  0.85 |    0.03 |         - |   147.21 KB |        0.16 |
|                           |             |                |                |             |             |             |             |       |         |           |             |             |
| **DeleteAllExpression**       | **500**         | **Direct**         | **?**              |  **3,514.1 μs** |    **70.20 μs** |   **102.90 μs** |  **3,501.6 μs** |  **1.00** |    **0.04** |         **-** |  **4585.66 KB** |        **1.00** |
| DeleteAllBsonExpression   | 500         | Direct         | ?              |  3,500.0 μs |    69.96 μs |    98.08 μs |  3,482.5 μs |  1.00 |    0.04 |         - |  4311.76 KB |        0.94 |
| DropCollectionAndRecreate | 500         | Direct         | ?              |  2,321.7 μs |    45.82 μs |    61.16 μs |  2,322.1 μs |  0.66 |    0.03 |         - |   509.73 KB |        0.11 |
|                           |             |                |                |             |             |             |             |       |         |           |             |             |
| **DeleteAllExpression**       | **500**         | **Direct**         | **SecurePassword** |  **2,299.8 μs** |    **29.44 μs** |    **24.58 μs** |  **2,299.3 μs** |  **1.00** |    **0.01** |         **-** |  **4707.91 KB** |        **1.00** |
| DeleteAllBsonExpression   | 500         | Direct         | SecurePassword |  2,327.6 μs |    45.65 μs |    40.47 μs |  2,317.6 μs |  1.01 |    0.02 |         - |  4348.26 KB |        0.92 |
| DropCollectionAndRecreate | 500         | Direct         | SecurePassword |  1,238.4 μs |    22.64 μs |    17.68 μs |  1,234.6 μs |  0.54 |    0.01 |         - |   509.39 KB |        0.11 |
|                           |             |                |                |             |             |             |             |       |         |           |             |             |
| **DeleteAllExpression**       | **1000**        | **Direct**         | **?**              |  **6,065.6 μs** |   **120.35 μs** |   **251.22 μs** |  **6,087.1 μs** |  **1.00** |    **0.06** |         **-** |   **8744.7 KB** |        **1.00** |
| DeleteAllBsonExpression   | 1000        | Direct         | ?              |  5,751.8 μs |    91.39 μs |    76.31 μs |  5,726.4 μs |  0.95 |    0.04 |         - |  8645.88 KB |        0.99 |
| DropCollectionAndRecreate | 1000        | Direct         | ?              |  3,348.7 μs |    66.64 μs |   174.39 μs |  3,289.4 μs |  0.55 |    0.04 |         - |   951.86 KB |        0.11 |
|                           |             |                |                |             |             |             |             |       |         |           |             |             |
| **DeleteAllExpression**       | **1000**        | **Direct**         | **SecurePassword** |  **4,659.5 μs** |    **85.52 μs** |    **71.41 μs** |  **4,653.3 μs** |  **1.00** |    **0.02** |         **-** |  **8746.78 KB** |        **1.00** |
| DeleteAllBsonExpression   | 1000        | Direct         | SecurePassword |  4,916.6 μs |    93.97 μs |   237.47 μs |  4,829.0 μs |  1.06 |    0.05 |         - |  9011.47 KB |        1.03 |
| DropCollectionAndRecreate | 1000        | Direct         | SecurePassword |  2,348.0 μs |    74.19 μs |   217.58 μs |  2,306.1 μs |  0.50 |    0.05 |         - |   941.47 KB |        0.11 |
|                           |             |                |                |             |             |             |             |       |         |           |             |             |
| **DeleteAllExpression**       | **5000**        | **Direct**         | **?**              | **26,262.5 μs** |   **497.91 μs** |   **573.39 μs** | **26,267.7 μs** |  **1.00** |    **0.03** | **2000.0000** | **45652.79 KB** |        **1.00** |
| DeleteAllBsonExpression   | 5000        | Direct         | ?              | 26,043.9 μs |   514.42 μs |   769.97 μs | 26,300.2 μs |  0.99 |    0.04 | 2000.0000 | 44527.35 KB |        0.98 |
| DropCollectionAndRecreate | 5000        | Direct         | ?              | 11,501.2 μs |   312.23 μs |   915.71 μs | 11,439.4 μs |  0.44 |    0.04 |         - |  4465.61 KB |        0.10 |
|                           |             |                |                |             |             |             |             |       |         |           |             |             |
| **DeleteAllExpression**       | **5000**        | **Direct**         | **SecurePassword** | **25,119.9 μs** |   **492.88 μs** |   **850.19 μs** | **25,254.5 μs** |  **1.00** |    **0.05** | **2000.0000** | **44150.83 KB** |        **1.00** |
| DeleteAllBsonExpression   | 5000        | Direct         | SecurePassword | 25,756.2 μs |   488.17 μs | 1,169.63 μs | 25,646.5 μs |  1.03 |    0.06 | 2000.0000 | 45098.76 KB |        1.02 |
| DropCollectionAndRecreate | 5000        | Direct         | SecurePassword |  9,876.1 μs |    74.83 μs |    66.34 μs |  9,874.7 μs |  0.39 |    0.01 |         - |   4464.8 KB |        0.10 |
|                           |             |                |                |             |             |             |             |       |         |           |             |             |
| **DeleteAllExpression**       | **10000**       | **Direct**         | **?**              | **53,344.6 μs** | **1,007.30 μs** | **1,867.10 μs** | **52,948.3 μs** |  **1.00** |    **0.05** | **5000.0000** | **95190.32 KB** |        **1.00** |
| DeleteAllBsonExpression   | 10000       | Direct         | ?              | 53,496.7 μs | 1,066.46 μs | 2,178.50 μs | 53,164.7 μs |  1.00 |    0.05 | 5000.0000 | 95799.53 KB |        1.01 |
| DropCollectionAndRecreate | 10000       | Direct         | ?              | 21,200.6 μs |   553.42 μs | 1,631.78 μs | 21,117.9 μs |  0.40 |    0.03 |         - |  8814.48 KB |        0.09 |
|                           |             |                |                |             |             |             |             |       |         |           |             |             |
| **DeleteAllExpression**       | **10000**       | **Direct**         | **SecurePassword** | **50,403.1 μs** |   **970.06 μs** | **1,037.95 μs** | **50,670.1 μs** |  **1.00** |    **0.03** | **5000.0000** |  **91789.2 KB** |        **1.00** |
| DeleteAllBsonExpression   | 10000       | Direct         | SecurePassword | 51,817.3 μs | 1,027.75 μs | 2,277.43 μs | 51,024.1 μs |  1.03 |    0.05 | 5000.0000 | 91599.66 KB |        1.00 |
| DropCollectionAndRecreate | 10000       | Direct         | SecurePassword | 19,224.2 μs |   378.47 μs |   589.23 μs | 19,284.1 μs |  0.38 |    0.01 |         - |  8869.36 KB |        0.10 |
