```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method                       | Categories                   | Password       | Mean          | Error       | StdDev      | Ratio | RatioSD | Gen0      | Gen1     | Gen2    | Allocated   | Alloc Ratio |
|----------------------------- |----------------------------- |--------------- |--------------:|------------:|------------:|------:|--------:|----------:|---------:|--------:|------------:|------------:|
| **Upstream_Count**               | **Count,UPSTREAM**               | **?**              |  **3,578.470 μs** |  **23.3997 μs** |  **21.8880 μs** |  **1.00** |    **0.01** |  **523.4375** | **152.3438** |       **-** |  **8738.02 KB** |        **1.00** |
| Current_Count                | Count,UPSTREAM               | ?              |  2,309.869 μs |  15.6873 μs |  13.9064 μs |  0.65 |    0.01 |  328.1250 |  85.9375 |       - |  5546.74 KB |        0.63 |
|                              |                              |                |               |             |             |       |         |           |          |         |             |             |
| **Upstream_Count**               | **Count,UPSTREAM**               | **SecurePassword** |  **3,573.030 μs** |  **24.8101 μs** |  **21.9935 μs** |  **1.00** |    **0.01** |  **523.4375** | **148.4375** |       **-** |  **8738.79 KB** |        **1.00** |
| Current_Count                | Count,UPSTREAM               | SecurePassword |  2,324.611 μs |  21.0700 μs |  19.7089 μs |  0.65 |    0.01 |  328.1250 |  85.9375 |       - |  5547.46 KB |        0.63 |
|                              |                              |                |               |             |             |       |         |           |          |         |             |             |
| **Upstream_FindById**            | **FindById,UPSTREAM**            | **?**              |     **18.220 μs** |   **0.3556 μs** |   **0.4096 μs** |  **1.00** |    **0.03** |    **2.2583** |   **0.0610** |       **-** |    **37.14 KB** |        **1.00** |
| Current_FindById             | FindById,UPSTREAM            | ?              |      9.608 μs |   0.0673 μs |   0.0630 μs |  0.53 |    0.01 |    0.9766 |   0.0153 |       - |    16.03 KB |        0.43 |
|                              |                              |                |               |             |             |       |         |           |          |         |             |             |
| **Upstream_FindById**            | **FindById,UPSTREAM**            | **SecurePassword** |     **17.680 μs** |   **0.1998 μs** |   **0.1771 μs** |  **1.00** |    **0.01** |    **2.1667** |   **0.0610** |       **-** |    **35.59 KB** |        **1.00** |
| Current_FindById             | FindById,UPSTREAM            | SecurePassword |      9.353 μs |   0.0779 μs |   0.0691 μs |  0.53 |    0.01 |    0.9308 |   0.0153 |       - |     15.3 KB |        0.43 |
|                              |                              |                |               |             |             |       |         |           |          |         |             |             |
| **Upstream_FindOneByIndex**      | **FindOneByIndex,UPSTREAM**      | **?**              |     **25.291 μs** |   **0.1972 μs** |   **0.1647 μs** |  **1.00** |    **0.01** |    **2.6550** |   **0.0916** |       **-** |    **43.71 KB** |        **1.00** |
| Current_FindOneByIndex       | FindOneByIndex,UPSTREAM      | ?              |     13.739 μs |   0.0559 μs |   0.0495 μs |  0.54 |    0.00 |    1.0681 |   0.0305 |       - |    17.49 KB |        0.40 |
|                              |                              |                |               |             |             |       |         |           |          |         |             |             |
| **Upstream_FindOneByIndex**      | **FindOneByIndex,UPSTREAM**      | **SecurePassword** |     **23.107 μs** |   **0.1447 μs** |   **0.1354 μs** |  **1.00** |    **0.01** |    **2.3193** |   **0.0610** |       **-** |    **37.95 KB** |        **1.00** |
| Current_FindOneByIndex       | FindOneByIndex,UPSTREAM      | SecurePassword |     13.104 μs |   0.0601 μs |   0.0562 μs |  0.57 |    0.00 |    1.0223 |   0.0305 |       - |    16.95 KB |        0.45 |
|                              |                              |                |               |             |             |       |         |           |          |         |             |             |
| **Upstream_FullScanFilter**      | **FullScanFilter,UPSTREAM**      | **?**              |  **8,805.115 μs** |  **68.7945 μs** |  **60.9845 μs** |  **1.00** |    **0.01** | **1296.8750** | **328.1250** |       **-** | **21507.83 KB** |        **1.00** |
| Current_FullScanFilter       | FullScanFilter,UPSTREAM      | ?              |  6,827.234 μs |  39.7416 μs |  35.2299 μs |  0.78 |    0.01 | 1023.4375 | 281.2500 |       - | 16891.99 KB |        0.79 |
|                              |                              |                |               |             |             |       |         |           |          |         |             |             |
| **Upstream_FullScanFilter**      | **FullScanFilter,UPSTREAM**      | **SecurePassword** |  **8,859.700 μs** |  **71.8741 μs** |  **67.2311 μs** |  **1.00** |    **0.01** | **1296.8750** | **328.1250** |       **-** | **21505.98 KB** |        **1.00** |
| Current_FullScanFilter       | FullScanFilter,UPSTREAM      | SecurePassword |  6,857.258 μs |  32.8831 μs |  29.1500 μs |  0.77 |    0.01 | 1023.4375 | 273.4375 |       - | 16892.68 KB |        0.79 |
|                              |                              |                |               |             |             |       |         |           |          |         |             |             |
| **Upstream_IndexRange**          | **IndexRange,UPSTREAM**          | **?**              |  **7,442.182 μs** |  **24.5322 μs** |  **22.9474 μs** |  **1.00** |    **0.00** | **1046.8750** | **429.6875** |       **-** | **17127.65 KB** |        **1.00** |
| Current_IndexRange           | IndexRange,UPSTREAM          | ?              |  5,732.578 μs |  37.9517 μs |  35.5000 μs |  0.77 |    0.01 |  828.1250 | 328.1250 |       - | 13562.65 KB |        0.79 |
|                              |                              |                |               |             |             |       |         |           |          |         |             |             |
| **Upstream_IndexRange**          | **IndexRange,UPSTREAM**          | **SecurePassword** |  **7,419.305 μs** |  **46.1067 μs** |  **40.8724 μs** |  **1.00** |    **0.01** | **1046.8750** | **437.5000** |       **-** | **17124.19 KB** |        **1.00** |
| Current_IndexRange           | IndexRange,UPSTREAM          | SecurePassword |  5,727.150 μs |  44.0408 μs |  41.1958 μs |  0.77 |    0.01 |  828.1250 | 328.1250 |       - | 13558.22 KB |        0.79 |
|                              |                              |                |               |             |             |       |         |           |          |         |             |             |
| **Upstream_NewDbInsertBulk1000** | **NewDbInsertBulk1000,UPSTREAM** | **?**              | **12,726.721 μs** |  **80.5987 μs** |  **71.4486 μs** |  **1.00** |    **0.01** | **1984.3750** | **265.6250** | **31.2500** | **33209.73 KB** |        **1.00** |
| Current_NewDbInsertBulk1000  | NewDbInsertBulk1000,UPSTREAM | ?              |  9,507.284 μs |  83.1208 μs |  73.6844 μs |  0.75 |    0.01 |  968.7500 | 218.7500 | 78.1250 | 15934.88 KB |        0.48 |
|                              |                              |                |               |             |             |       |         |           |          |         |             |             |
| **Upstream_NewDbInsertBulk1000** | **NewDbInsertBulk1000,UPSTREAM** | **SecurePassword** | **18,036.880 μs** | **152.8867 μs** | **143.0103 μs** |  **1.00** |    **0.01** | **2031.2500** | **312.5000** | **62.5000** |  **33562.1 KB** |        **1.00** |
| Current_NewDbInsertBulk1000  | NewDbInsertBulk1000,UPSTREAM | SecurePassword | 14,895.339 μs |  98.2793 μs |  82.0677 μs |  0.83 |    0.01 |  953.1250 | 281.2500 | 62.5000 | 16035.26 KB |        0.48 |
|                              |                              |                |               |             |             |       |         |           |          |         |             |             |
| **Upstream_OrderByWithoutIndex** | **OrderByWithoutIndex,UPSTREAM** | **?**              |  **9,267.382 μs** |  **45.6998 μs** |  **42.7476 μs** |  **1.00** |    **0.01** | **1296.8750** | **484.3750** | **31.2500** | **21829.18 KB** |        **1.00** |
| Current_OrderByWithoutIndex  | OrderByWithoutIndex,UPSTREAM | ?              |  7,426.759 μs |   7.7369 μs |   6.8585 μs |  0.80 |    0.00 | 1000.0000 | 500.0000 |       - | 16533.56 KB |        0.76 |
|                              |                              |                |               |             |             |       |         |           |          |         |             |             |
| **Upstream_OrderByWithoutIndex** | **OrderByWithoutIndex,UPSTREAM** | **SecurePassword** |  **9,352.162 μs** |  **37.7520 μs** |  **35.3133 μs** |  **1.00** |    **0.01** | **1296.8750** | **484.3750** | **31.2500** | **21827.68 KB** |        **1.00** |
| Current_OrderByWithoutIndex  | OrderByWithoutIndex,UPSTREAM | SecurePassword |  7,460.823 μs |  37.1432 μs |  34.7438 μs |  0.80 |    0.00 | 1000.0000 | 500.0000 |       - | 16535.29 KB |        0.76 |
|                              |                              |                |               |             |             |       |         |           |          |         |             |             |
| **Upstream_UpdateAndCheckpoint** | **UpdateAndCheckpoint,UPSTREAM** | **?**              |    **120.443 μs** |   **0.5912 μs** |   **0.5530 μs** |  **1.00** |    **0.01** |    **5.1270** |   **0.2441** |       **-** |    **83.77 KB** |        **1.00** |
| Current_UpdateAndCheckpoint  | UpdateAndCheckpoint,UPSTREAM | ?              |    105.475 μs |   0.6880 μs |   0.6436 μs |  0.88 |    0.01 |    2.8076 |   0.1221 |       - |    46.13 KB |        0.55 |
|                              |                              |                |               |             |             |       |         |           |          |         |             |             |
| **Upstream_UpdateAndCheckpoint** | **UpdateAndCheckpoint,UPSTREAM** | **SecurePassword** |    **136.949 μs** |   **1.3667 μs** |   **1.2784 μs** |  **1.00** |    **0.01** |    **5.1270** |   **0.2441** |       **-** |    **87.31 KB** |        **1.00** |
| Current_UpdateAndCheckpoint  | UpdateAndCheckpoint,UPSTREAM | SecurePassword |    125.667 μs |   1.1771 μs |   1.1011 μs |  0.92 |    0.01 |    2.6855 |        - |       - |    47.41 KB |        0.54 |
