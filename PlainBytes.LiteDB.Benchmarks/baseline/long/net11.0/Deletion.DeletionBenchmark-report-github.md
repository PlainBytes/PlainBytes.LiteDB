```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  InvocationCount=1  UnrollFactor=1  

```
| Method                    | DatasetSize | ConnectionType | Password       | Mean        | Error     | StdDev    | Median      | Ratio | RatioSD | Gen0      | Allocated   | Alloc Ratio |
|-------------------------- |------------ |--------------- |--------------- |------------:|----------:|----------:|------------:|------:|--------:|----------:|------------:|------------:|
| **DeleteAllExpression**       | **10**          | **Direct**         | **?**              |  **1,566.1 μs** |  **30.67 μs** |  **43.99 μs** |  **1,559.0 μs** |  **1.00** |    **0.04** |         **-** |   **113.89 KB** |        **1.00** |
| DeleteAllBsonExpression   | 10          | Direct         | ?              |  1,534.0 μs |  30.68 μs |  40.95 μs |  1,535.1 μs |  0.98 |    0.04 |         - |   120.15 KB |        1.05 |
| DropCollectionAndRecreate | 10          | Direct         | ?              |  1,499.0 μs |  20.00 μs |  17.73 μs |  1,501.9 μs |  0.96 |    0.03 |         - |    69.49 KB |        0.61 |
|                           |             |                |                |             |           |           |             |       |         |           |             |             |
| **DeleteAllExpression**       | **10**          | **Direct**         | **SecurePassword** |    **533.9 μs** |  **10.65 μs** |  **30.38 μs** |    **534.7 μs** |  **1.00** |    **0.08** |         **-** |    **118.2 KB** |        **1.00** |
| DeleteAllBsonExpression   | 10          | Direct         | SecurePassword |    607.5 μs |  16.62 μs |  45.49 μs |    601.8 μs |  1.14 |    0.11 |         - |   117.38 KB |        0.99 |
| DropCollectionAndRecreate | 10          | Direct         | SecurePassword |    535.5 μs |  10.68 μs |  18.43 μs |    531.9 μs |  1.01 |    0.07 |         - |    69.73 KB |        0.59 |
|                           |             |                |                |             |           |           |             |       |         |           |             |             |
| **DeleteAllExpression**       | **50**          | **Direct**         | **?**              |  **1,889.3 μs** | **189.91 μs** | **559.96 μs** |  **1,536.5 μs** |  **1.07** |    **0.41** |         **-** |    **447.3 KB** |        **1.00** |
| DeleteAllBsonExpression   | 50          | Direct         | ?              |  1,376.3 μs |  26.82 μs |  43.30 μs |  1,370.6 μs |  0.78 |    0.19 |         - |   451.72 KB |        1.01 |
| DropCollectionAndRecreate | 50          | Direct         | ?              |  1,386.7 μs |  27.48 μs |  34.76 μs |  1,374.0 μs |  0.79 |    0.19 |         - |   103.43 KB |        0.23 |
|                           |             |                |                |             |           |           |             |       |         |           |             |             |
| **DeleteAllExpression**       | **50**          | **Direct**         | **SecurePassword** |    **327.1 μs** |   **6.35 μs** |   **5.94 μs** |    **326.2 μs** |  **1.00** |    **0.02** |         **-** |   **450.12 KB** |        **1.00** |
| DeleteAllBsonExpression   | 50          | Direct         | SecurePassword |    319.9 μs |   6.35 μs |   9.50 μs |    318.5 μs |  0.98 |    0.03 |         - |   445.75 KB |        0.99 |
| DropCollectionAndRecreate | 50          | Direct         | SecurePassword |    365.3 μs |   7.20 μs |  13.17 μs |    363.6 μs |  1.12 |    0.04 |         - |   103.71 KB |        0.23 |
|                           |             |                |                |             |           |           |             |       |         |           |             |             |
| **DeleteAllExpression**       | **100**         | **Direct**         | **?**              |  **1,559.1 μs** |  **30.40 μs** |  **32.53 μs** |  **1,559.0 μs** |  **1.00** |    **0.03** |         **-** |    **864.5 KB** |        **1.00** |
| DeleteAllBsonExpression   | 100         | Direct         | ?              |  1,562.2 μs |  30.93 μs |  50.82 μs |  1,549.9 μs |  1.00 |    0.04 |         - |  1058.59 KB |        1.22 |
| DropCollectionAndRecreate | 100         | Direct         | ?              |  1,390.8 μs |  27.26 μs |  27.99 μs |  1,383.2 μs |  0.89 |    0.03 |         - |   146.85 KB |        0.17 |
|                           |             |                |                |             |           |           |             |       |         |           |             |             |
| **DeleteAllExpression**       | **100**         | **Direct**         | **SecurePassword** |    **488.5 μs** |   **9.63 μs** |  **11.82 μs** |    **488.9 μs** |  **1.00** |    **0.03** |         **-** |      **851 KB** |        **1.00** |
| DeleteAllBsonExpression   | 100         | Direct         | SecurePassword |    473.5 μs |   9.38 μs |  11.52 μs |    472.7 μs |  0.97 |    0.03 |         - |    850.7 KB |        1.00 |
| DropCollectionAndRecreate | 100         | Direct         | SecurePassword |    362.9 μs |   6.81 μs |   7.57 μs |    360.0 μs |  0.74 |    0.02 |         - |   147.18 KB |        0.17 |
|                           |             |                |                |             |           |           |             |       |         |           |             |             |
| **DeleteAllExpression**       | **500**         | **Direct**         | **?**              |  **3,073.2 μs** |  **55.90 μs** |  **49.55 μs** |  **3,077.9 μs** |  **1.00** |    **0.02** |         **-** |  **4553.05 KB** |        **1.00** |
| DeleteAllBsonExpression   | 500         | Direct         | ?              |  3,121.5 μs |  61.42 μs |  60.32 μs |  3,117.6 μs |  1.02 |    0.02 |         - |  4388.38 KB |        0.96 |
| DropCollectionAndRecreate | 500         | Direct         | ?              |  1,961.0 μs |  38.41 μs |  47.17 μs |  1,963.6 μs |  0.64 |    0.02 |         - |   511.16 KB |        0.11 |
|                           |             |                |                |             |           |           |             |       |         |           |             |             |
| **DeleteAllExpression**       | **500**         | **Direct**         | **SecurePassword** |  **2,020.1 μs** |  **26.93 μs** |  **23.87 μs** |  **2,018.8 μs** |  **1.00** |    **0.02** |         **-** |  **4209.56 KB** |        **1.00** |
| DeleteAllBsonExpression   | 500         | Direct         | SecurePassword |  2,008.2 μs |  38.42 μs |  41.11 μs |  2,011.8 μs |  0.99 |    0.02 |         - |  4328.05 KB |        1.03 |
| DropCollectionAndRecreate | 500         | Direct         | SecurePassword |    957.5 μs |  18.72 μs |  20.03 μs |    955.2 μs |  0.47 |    0.01 |         - |    509.3 KB |        0.12 |
|                           |             |                |                |             |           |           |             |       |         |           |             |             |
| **DeleteAllExpression**       | **1000**        | **Direct**         | **?**              |  **5,468.5 μs** | **107.02 μs** | **118.95 μs** |  **5,468.0 μs** |  **1.00** |    **0.03** |         **-** |  **9445.17 KB** |        **1.00** |
| DeleteAllBsonExpression   | 1000        | Direct         | ?              |  5,351.5 μs | 106.17 μs | 130.38 μs |  5,342.8 μs |  0.98 |    0.03 |         - |  8941.88 KB |        0.95 |
| DropCollectionAndRecreate | 1000        | Direct         | ?              |  2,565.2 μs |  35.51 μs |  29.65 μs |  2,567.1 μs |  0.47 |    0.01 |         - |   941.65 KB |        0.10 |
|                           |             |                |                |             |           |           |             |       |         |           |             |             |
| **DeleteAllExpression**       | **1000**        | **Direct**         | **SecurePassword** |  **4,216.9 μs** |  **44.60 μs** |  **41.72 μs** |  **4,214.8 μs** |  **1.00** |    **0.01** |         **-** |  **8600.33 KB** |        **1.00** |
| DeleteAllBsonExpression   | 1000        | Direct         | SecurePassword |  4,107.0 μs |  48.68 μs |  40.65 μs |  4,115.1 μs |  0.97 |    0.01 |         - |   8325.1 KB |        0.97 |
| DropCollectionAndRecreate | 1000        | Direct         | SecurePassword |  1,647.1 μs |  18.28 μs |  16.21 μs |  1,641.7 μs |  0.39 |    0.01 |         - |   941.45 KB |        0.11 |
|                           |             |                |                |             |           |           |             |       |         |           |             |             |
| **DeleteAllExpression**       | **5000**        | **Direct**         | **?**              | **23,023.8 μs** | **297.92 μs** | **278.68 μs** | **23,096.3 μs** |  **1.00** |    **0.02** | **2000.0000** | **45612.67 KB** |        **1.00** |
| DeleteAllBsonExpression   | 5000        | Direct         | ?              | 22,939.7 μs | 220.45 μs | 206.21 μs | 22,889.8 μs |  1.00 |    0.01 | 2000.0000 | 45177.55 KB |        0.99 |
| DropCollectionAndRecreate | 5000        | Direct         | ?              |  7,924.7 μs | 109.50 μs |  97.07 μs |  7,909.6 μs |  0.34 |    0.01 |         - |  4460.55 KB |        0.10 |
|                           |             |                |                |             |           |           |             |       |         |           |             |             |
| **DeleteAllExpression**       | **5000**        | **Direct**         | **SecurePassword** | **23,366.0 μs** | **344.91 μs** | **288.02 μs** | **23,353.5 μs** |  **1.00** |    **0.02** | **2000.0000** | **44480.91 KB** |        **1.00** |
| DeleteAllBsonExpression   | 5000        | Direct         | SecurePassword | 22,303.6 μs | 366.59 μs | 342.91 μs | 22,162.6 μs |  0.95 |    0.02 | 2000.0000 | 45075.83 KB |        1.01 |
| DropCollectionAndRecreate | 5000        | Direct         | SecurePassword |  7,253.4 μs |  69.63 μs |  54.36 μs |  7,239.6 μs |  0.31 |    0.00 |         - |   4465.8 KB |        0.10 |
|                           |             |                |                |             |           |           |             |       |         |           |             |             |
| **DeleteAllExpression**       | **10000**       | **Direct**         | **?**              | **45,420.6 μs** | **823.21 μs** | **729.75 μs** | **45,304.9 μs** |  **1.00** |    **0.02** | **5000.0000** | **88595.55 KB** |        **1.00** |
| DeleteAllBsonExpression   | 10000       | Direct         | ?              | 46,619.4 μs | 409.74 μs | 363.23 μs | 46,460.2 μs |  1.03 |    0.02 | 5000.0000 | 93939.76 KB |        1.06 |
| DropCollectionAndRecreate | 10000       | Direct         | ?              | 14,402.7 μs | 278.96 μs | 321.25 μs | 14,292.4 μs |  0.32 |    0.01 |         - |  8809.13 KB |        0.10 |
|                           |             |                |                |             |           |           |             |       |         |           |             |             |
| **DeleteAllExpression**       | **10000**       | **Direct**         | **SecurePassword** | **45,394.9 μs** | **484.37 μs** | **404.47 μs** | **45,333.6 μs** |  **1.00** |    **0.01** | **5000.0000** | **92617.32 KB** |        **1.00** |
| DeleteAllBsonExpression   | 10000       | Direct         | SecurePassword | 45,336.5 μs | 401.84 μs | 356.23 μs | 45,221.6 μs |  1.00 |    0.01 | 5000.0000 | 89558.34 KB |        0.97 |
| DropCollectionAndRecreate | 10000       | Direct         | SecurePassword | 14,293.5 μs | 123.83 μs | 109.77 μs | 14,251.0 μs |  0.31 |    0.00 |         - |  8806.13 KB |        0.10 |
