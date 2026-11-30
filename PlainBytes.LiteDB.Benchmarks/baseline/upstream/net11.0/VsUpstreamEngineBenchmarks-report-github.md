```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method                       | Categories                   | Password       | Mean          | Error       | StdDev      | Ratio | Gen0      | Gen1     | Gen2    | Allocated   | Alloc Ratio |
|----------------------------- |----------------------------- |--------------- |--------------:|------------:|------------:|------:|----------:|---------:|--------:|------------:|------------:|
| **Upstream_Count**               | **Count,UPSTREAM**               | **?**              |  **3,541.372 μs** |   **8.4922 μs** |   **7.9436 μs** |  **1.00** |  **523.4375** | **152.3438** |       **-** |  **8735.67 KB** |        **1.00** |
| Current_Count                | Count,UPSTREAM               | ?              |  2,264.815 μs |   5.9111 μs |   5.5292 μs |  0.64 |  328.1250 |  89.8438 |       - |  5546.66 KB |        0.63 |
|                              |                              |                |               |             |             |       |           |          |         |             |             |
| **Upstream_Count**               | **Count,UPSTREAM**               | **SecurePassword** |  **3,542.147 μs** |   **8.1961 μs** |   **7.6666 μs** |  **1.00** |  **523.4375** | **152.3438** |       **-** |  **8736.44 KB** |        **1.00** |
| Current_Count                | Count,UPSTREAM               | SecurePassword |  2,233.000 μs |   6.5235 μs |   6.1021 μs |  0.63 |  328.1250 |  85.9375 |       - |  5547.38 KB |        0.63 |
|                              |                              |                |               |             |             |       |           |          |         |             |             |
| **Upstream_FindById**            | **FindById,UPSTREAM**            | **?**              |     **16.540 μs** |   **0.0483 μs** |   **0.0452 μs** |  **1.00** |    **2.2278** |   **0.0610** |       **-** |    **36.88 KB** |        **1.00** |
| Current_FindById             | FindById,UPSTREAM            | ?              |      9.341 μs |   0.0426 μs |   0.0399 μs |  0.56 |    0.9613 |   0.0153 |       - |    15.93 KB |        0.43 |
|                              |                              |                |               |             |             |       |           |          |         |             |             |
| **Upstream_FindById**            | **FindById,UPSTREAM**            | **SecurePassword** |     **16.239 μs** |   **0.0778 μs** |   **0.0728 μs** |  **1.00** |    **2.1362** |   **0.0610** |       **-** |    **35.33 KB** |        **1.00** |
| Current_FindById             | FindById,UPSTREAM            | SecurePassword |      9.102 μs |   0.0347 μs |   0.0325 μs |  0.56 |    0.9155 |   0.0153 |       - |     15.2 KB |        0.43 |
|                              |                              |                |               |             |             |       |           |          |         |             |             |
| **Upstream_FindOneByIndex**      | **FindOneByIndex,UPSTREAM**      | **?**              |     **23.508 μs** |   **0.0642 μs** |   **0.0601 μs** |  **1.00** |    **2.6550** |   **0.0916** |       **-** |    **43.42 KB** |        **1.00** |
| Current_FindOneByIndex       | FindOneByIndex,UPSTREAM      | ?              |     12.959 μs |   0.0281 μs |   0.0263 μs |  0.55 |    1.0529 |   0.0153 |       - |     17.4 KB |        0.40 |
|                              |                              |                |               |             |             |       |           |          |         |             |             |
| **Upstream_FindOneByIndex**      | **FindOneByIndex,UPSTREAM**      | **SecurePassword** |     **21.788 μs** |   **0.0784 μs** |   **0.0733 μs** |  **1.00** |    **2.2888** |   **0.0610** |       **-** |    **37.67 KB** |        **1.00** |
| Current_FindOneByIndex       | FindOneByIndex,UPSTREAM      | SecurePassword |     12.486 μs |   0.0354 μs |   0.0314 μs |  0.57 |    1.0223 |   0.0153 |       - |    16.85 KB |        0.45 |
|                              |                              |                |               |             |             |       |           |          |         |             |             |
| **Upstream_FullScanFilter**      | **FullScanFilter,UPSTREAM**      | **?**              |  **8,982.959 μs** |  **24.0375 μs** |  **22.4847 μs** |  **1.00** | **1296.8750** | **343.7500** |       **-** | **21505.51 KB** |        **1.00** |
| Current_FullScanFilter       | FullScanFilter,UPSTREAM      | ?              |  7,033.180 μs |  13.8497 μs |  12.9550 μs |  0.78 | 1023.4375 | 281.2500 |       - | 16891.91 KB |        0.79 |
|                              |                              |                |               |             |             |       |           |          |         |             |             |
| **Upstream_FullScanFilter**      | **FullScanFilter,UPSTREAM**      | **SecurePassword** |  **8,933.621 μs** |   **9.9966 μs** |   **7.8046 μs** |  **1.00** | **1296.8750** | **343.7500** |       **-** | **21503.66 KB** |        **1.00** |
| Current_FullScanFilter       | FullScanFilter,UPSTREAM      | SecurePassword |  7,038.147 μs |  10.2688 μs |   9.1030 μs |  0.79 | 1023.4375 | 281.2500 |       - | 16892.59 KB |        0.79 |
|                              |                              |                |               |             |             |       |           |          |         |             |             |
| **Upstream_IndexRange**          | **IndexRange,UPSTREAM**          | **?**              |  **8,057.326 μs** |  **19.3590 μs** |  **17.1612 μs** |  **1.00** | **1046.8750** | **437.5000** |       **-** |    **17125 KB** |        **1.00** |
| Current_IndexRange           | IndexRange,UPSTREAM          | ?              |  5,734.684 μs |   7.5312 μs |   7.0447 μs |  0.71 |  828.1250 | 328.1250 |       - | 13562.41 KB |        0.79 |
|                              |                              |                |               |             |             |       |           |          |         |             |             |
| **Upstream_IndexRange**          | **IndexRange,UPSTREAM**          | **SecurePassword** |  **8,044.446 μs** |  **18.1405 μs** |  **16.9686 μs** |  **1.00** | **1046.8750** | **437.5000** |       **-** | **17121.55 KB** |        **1.00** |
| Current_IndexRange           | IndexRange,UPSTREAM          | SecurePassword |  5,740.806 μs |   7.4766 μs |   6.9937 μs |  0.71 |  828.1250 | 328.1250 |       - | 13557.98 KB |        0.79 |
|                              |                              |                |               |             |             |       |           |          |         |             |             |
| **Upstream_NewDbInsertBulk1000** | **NewDbInsertBulk1000,UPSTREAM** | **?**              | **16,103.055 μs** | **115.0981 μs** | **102.0315 μs** |  **1.00** | **2015.6250** | **296.8750** | **62.5000** | **33448.79 KB** |        **1.00** |
| Current_NewDbInsertBulk1000  | NewDbInsertBulk1000,UPSTREAM | ?              |  9,561.367 μs |  45.6071 μs |  42.6609 μs |  0.59 |  968.7500 | 234.3750 | 78.1250 | 15979.57 KB |        0.48 |
|                              |                              |                |               |             |             |       |           |          |         |             |             |
| **Upstream_NewDbInsertBulk1000** | **NewDbInsertBulk1000,UPSTREAM** | **SecurePassword** | **21,531.641 μs** | **148.7512 μs** | **131.8641 μs** |  **1.00** | **2000.0000** | **218.7500** | **31.2500** | **33603.73 KB** |        **1.00** |
| Current_NewDbInsertBulk1000  | NewDbInsertBulk1000,UPSTREAM | SecurePassword | 15,211.663 μs |  84.0926 μs |  78.6602 μs |  0.71 |  968.7500 | 296.8750 | 78.1250 | 15993.97 KB |        0.48 |
|                              |                              |                |               |             |             |       |           |          |         |             |             |
| **Upstream_OrderByWithoutIndex** | **OrderByWithoutIndex,UPSTREAM** | **?**              |  **8,957.512 μs** |  **28.1839 μs** |  **24.9843 μs** |  **1.00** | **1296.8750** | **468.7500** | **31.2500** | **21825.87 KB** |        **1.00** |
| Current_OrderByWithoutIndex  | OrderByWithoutIndex,UPSTREAM | ?              |  7,332.481 μs |   6.9635 μs |   6.1730 μs |  0.82 | 1000.0000 | 500.0000 |       - | 16534.62 KB |        0.76 |
|                              |                              |                |               |             |             |       |           |          |         |             |             |
| **Upstream_OrderByWithoutIndex** | **OrderByWithoutIndex,UPSTREAM** | **SecurePassword** |  **8,857.875 μs** |  **31.8380 μs** |  **29.7813 μs** |  **1.00** | **1296.8750** | **468.7500** | **31.2500** | **21823.79 KB** |        **1.00** |
| Current_OrderByWithoutIndex  | OrderByWithoutIndex,UPSTREAM | SecurePassword |  7,321.711 μs |  13.1319 μs |  12.2836 μs |  0.83 | 1000.0000 | 500.0000 |       - | 16533.01 KB |        0.76 |
|                              |                              |                |               |             |             |       |           |          |         |             |             |
| **Upstream_UpdateAndCheckpoint** | **UpdateAndCheckpoint,UPSTREAM** | **?**              |    **120.455 μs** |   **0.9849 μs** |   **0.9213 μs** |  **1.00** |    **5.1270** |   **0.2441** |       **-** |    **83.98 KB** |        **1.00** |
| Current_UpdateAndCheckpoint  | UpdateAndCheckpoint,UPSTREAM | ?              |    105.074 μs |   0.5503 μs |   0.5148 μs |  0.87 |    2.9297 |   0.1221 |       - |    48.02 KB |        0.57 |
|                              |                              |                |               |             |             |       |           |          |         |             |             |
| **Upstream_UpdateAndCheckpoint** | **UpdateAndCheckpoint,UPSTREAM** | **SecurePassword** |    **136.610 μs** |   **0.9141 μs** |   **0.7633 μs** |  **1.00** |    **5.1270** |   **0.2441** |       **-** |    **87.21 KB** |        **1.00** |
| Current_UpdateAndCheckpoint  | UpdateAndCheckpoint,UPSTREAM | SecurePassword |    124.245 μs |   1.3407 μs |   1.2541 μs |  0.91 |    2.9297 |        - |       - |    48.01 KB |        0.55 |
