```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method                        | DatasetSize | ConnectionType | Password       | Mean          | Error      | StdDev     | Ratio | Gen0      | Gen1     | Allocated   | Alloc Ratio |
|------------------------------ |------------ |--------------- |--------------- |--------------:|-----------:|-----------:|------:|----------:|---------:|------------:|------------:|
| **Expression_Normal_Baseline**    | **10**          | **Direct**         | **?**              |     **16.077 μs** |  **0.0177 μs** |  **0.0166 μs** |  **1.00** |    **2.3499** |   **0.0610** |    **38.47 KB** |        **1.00** |
| Query_Normal                  | 10          | Direct         | ?              |      5.977 μs |  0.0065 μs |  0.0061 μs |  0.37 |    0.8392 |   0.0076 |    13.73 KB |        0.36 |
| Expression_ParametersSwitched | 10          | Direct         | ?              |     16.401 μs |  0.0431 μs |  0.0403 μs |  1.02 |    2.3499 |   0.0916 |    38.81 KB |        1.01 |
| Query_ParametersSwitched      | 10          | Direct         | ?              |     11.700 μs |  0.0327 μs |  0.0306 μs |  0.73 |    1.7548 |   0.0458 |     28.9 KB |        0.75 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **10**          | **Direct**         | **SecurePassword** |     **16.192 μs** |  **0.1275 μs** |  **0.1193 μs** |  **1.00** |    **2.3193** |   **0.0610** |    **38.38 KB** |        **1.00** |
| Query_Normal                  | 10          | Direct         | SecurePassword |      6.033 μs |  0.0136 μs |  0.0127 μs |  0.37 |    0.8392 |   0.0076 |    13.77 KB |        0.36 |
| Expression_ParametersSwitched | 10          | Direct         | SecurePassword |     16.356 μs |  0.0474 μs |  0.0396 μs |  1.01 |    2.3804 |   0.0610 |    38.97 KB |        1.02 |
| Query_ParametersSwitched      | 10          | Direct         | SecurePassword |     11.728 μs |  0.0277 μs |  0.0245 μs |  0.72 |    1.7700 |   0.0458 |    29.02 KB |        0.76 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **50**          | **Direct**         | **?**              |     **54.596 μs** |  **0.1300 μs** |  **0.1153 μs** |  **1.00** |    **8.7280** |   **0.4272** |   **142.84 KB** |        **1.00** |
| Query_Normal                  | 50          | Direct         | ?              |     13.800 μs |  0.0406 μs |  0.0380 μs |  0.25 |    1.9531 |   0.0610 |    32.05 KB |        0.22 |
| Expression_ParametersSwitched | 50          | Direct         | ?              |     55.179 μs |  0.1641 μs |  0.1535 μs |  1.01 |    8.7891 |   0.4883 |   143.78 KB |        1.01 |
| Query_ParametersSwitched      | 50          | Direct         | ?              |     24.326 μs |  0.0362 μs |  0.0338 μs |  0.45 |    3.6926 |   0.1526 |    60.42 KB |        0.42 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **50**          | **Direct**         | **SecurePassword** |     **54.880 μs** |  **0.0446 μs** |  **0.0417 μs** |  **1.00** |    **8.7280** |   **0.4883** |   **142.63 KB** |        **1.00** |
| Query_Normal                  | 50          | Direct         | SecurePassword |     14.017 μs |  0.0208 μs |  0.0195 μs |  0.26 |    1.9531 |   0.0610 |    32.13 KB |        0.23 |
| Expression_ParametersSwitched | 50          | Direct         | SecurePassword |     55.194 μs |  0.0525 μs |  0.0491 μs |  1.01 |    8.7891 |   0.4272 |   143.69 KB |        1.01 |
| Query_ParametersSwitched      | 50          | Direct         | SecurePassword |     24.330 μs |  0.0600 μs |  0.0501 μs |  0.44 |    3.6926 |   0.1526 |    60.38 KB |        0.42 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **100**         | **Direct**         | **?**              |    **100.900 μs** |  **0.2003 μs** |  **0.1873 μs** |  **1.00** |   **16.6016** |   **1.0986** |   **272.49 KB** |        **1.00** |
| Query_Normal                  | 100         | Direct         | ?              |     16.797 μs |  0.0413 μs |  0.0386 μs |  0.17 |    2.4414 |   0.0916 |    40.24 KB |        0.15 |
| Expression_ParametersSwitched | 100         | Direct         | ?              |    102.186 μs |  0.4606 μs |  0.3596 μs |  1.01 |   16.7236 |   1.0986 |   274.95 KB |        1.01 |
| Query_ParametersSwitched      | 100         | Direct         | ?              |     38.702 μs |  0.0943 μs |  0.0787 μs |  0.38 |    6.0425 |   0.2441 |    99.42 KB |        0.36 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **100**         | **Direct**         | **SecurePassword** |    **101.177 μs** |  **0.1440 μs** |  **0.1203 μs** |  **1.00** |   **16.6016** |   **1.0986** |   **272.92 KB** |        **1.00** |
| Query_Normal                  | 100         | Direct         | SecurePassword |     16.891 μs |  0.0198 μs |  0.0185 μs |  0.17 |    2.4414 |   0.0916 |    40.22 KB |        0.15 |
| Expression_ParametersSwitched | 100         | Direct         | SecurePassword |    101.633 μs |  0.2720 μs |  0.2545 μs |  1.00 |   16.7236 |   1.0986 |   274.57 KB |        1.01 |
| Query_ParametersSwitched      | 100         | Direct         | SecurePassword |     38.649 μs |  0.0986 μs |  0.0874 μs |  0.38 |    6.0425 |   0.2441 |    99.56 KB |        0.36 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **500**         | **Direct**         | **?**              |    **481.780 μs** |  **1.2090 μs** |  **1.0096 μs** |  **1.00** |   **80.0781** |  **10.2539** |  **1313.71 KB** |        **1.00** |
| Query_Normal                  | 500         | Direct         | ?              |     65.938 μs |  0.1636 μs |  0.1450 μs |  0.14 |    9.1553 |   0.6104 |   150.51 KB |        0.11 |
| Expression_ParametersSwitched | 500         | Direct         | ?              |    488.749 μs |  0.9824 μs |  0.8709 μs |  1.01 |   80.5664 |  10.2539 |  1323.11 KB |        1.01 |
| Query_ParametersSwitched      | 500         | Direct         | ?              |    155.948 μs |  0.2786 μs |  0.2327 μs |  0.32 |   24.1699 |   1.7090 |   397.41 KB |        0.30 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **500**         | **Direct**         | **SecurePassword** |    **483.484 μs** |  **1.4503 μs** |  **1.3566 μs** |  **1.00** |   **80.0781** |   **9.7656** |  **1314.32 KB** |        **1.00** |
| Query_Normal                  | 500         | Direct         | SecurePassword |     65.341 μs |  0.1643 μs |  0.1372 μs |  0.14 |    9.1553 |   0.6104 |   149.73 KB |        0.11 |
| Expression_ParametersSwitched | 500         | Direct         | SecurePassword |    489.318 μs |  1.4218 μs |  1.1873 μs |  1.01 |   80.0781 |   9.7656 |  1322.55 KB |        1.01 |
| Query_ParametersSwitched      | 500         | Direct         | SecurePassword |    155.877 μs |  0.3125 μs |  0.2924 μs |  0.32 |   24.1699 |   1.7090 |   397.61 KB |        0.30 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **1000**        | **Direct**         | **?**              |    **963.223 μs** |  **1.9953 μs** |  **1.7688 μs** |  **1.00** |  **160.1563** |  **31.2500** |  **2622.03 KB** |        **1.00** |
| Query_Normal                  | 1000        | Direct         | ?              |    117.123 μs |  0.3501 μs |  0.3275 μs |  0.12 |   16.4795 |   1.4648 |   270.24 KB |        0.10 |
| Expression_ParametersSwitched | 1000        | Direct         | ?              |    971.496 μs |  1.4355 μs |  1.2726 μs |  1.01 |  161.1328 |  30.2734 |  2638.48 KB |        1.01 |
| Query_ParametersSwitched      | 1000        | Direct         | ?              |    291.823 μs |  0.6882 μs |  0.6438 μs |  0.30 |   46.3867 |   4.8828 |   758.27 KB |        0.29 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **1000**        | **Direct**         | **SecurePassword** |    **956.721 μs** |  **3.2081 μs** |  **3.0008 μs** |  **1.00** |  **160.1563** |  **29.2969** |  **2621.69 KB** |        **1.00** |
| Query_Normal                  | 1000        | Direct         | SecurePassword |    116.449 μs |  0.1480 μs |  0.1384 μs |  0.12 |   16.4795 |   1.4648 |   270.45 KB |        0.10 |
| Expression_ParametersSwitched | 1000        | Direct         | SecurePassword |    971.417 μs |  1.6656 μs |  1.5580 μs |  1.02 |  161.1328 |  30.2734 |  2639.02 KB |        1.01 |
| Query_ParametersSwitched      | 1000        | Direct         | SecurePassword |    293.193 μs |  0.3125 μs |  0.2609 μs |  0.31 |   46.3867 |   4.8828 |   759.41 KB |        0.29 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **5000**        | **Direct**         | **?**              |  **4,986.185 μs** | **15.5764 μs** | **14.5702 μs** |  **1.00** |  **781.2500** | **210.9375** | **13016.75 KB** |        **1.00** |
| Query_Normal                  | 5000        | Direct         | ?              |    568.842 μs |  0.6099 μs |  0.5406 μs |  0.11 |   80.0781 |  17.5781 |  1311.09 KB |        0.10 |
| Expression_ParametersSwitched | 5000        | Direct         | ?              |  5,063.796 μs | 13.9503 μs | 13.0492 μs |  1.02 |  789.0625 | 203.1250 | 13107.66 KB |        1.01 |
| Query_ParametersSwitched      | 5000        | Direct         | ?              |  1,488.433 μs |  3.3857 μs |  3.1670 μs |  0.30 |  232.4219 |  56.6406 |  3828.34 KB |        0.29 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **5000**        | **Direct**         | **SecurePassword** |  **4,998.348 μs** | **14.9055 μs** | **13.2133 μs** |  **1.00** |  **781.2500** | **210.9375** | **13018.81 KB** |        **1.00** |
| Query_Normal                  | 5000        | Direct         | SecurePassword |    570.531 μs |  0.8348 μs |  0.7808 μs |  0.11 |   80.0781 |  16.6016 |   1311.2 KB |        0.10 |
| Expression_ParametersSwitched | 5000        | Direct         | SecurePassword |  5,040.736 μs | 17.5819 μs | 16.4461 μs |  1.01 |  789.0625 | 203.1250 | 13109.19 KB |        1.01 |
| Query_ParametersSwitched      | 5000        | Direct         | SecurePassword |  1,483.962 μs |  3.9017 μs |  3.6497 μs |  0.30 |  234.3750 |  56.6406 |  3831.87 KB |        0.29 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **10000**       | **Direct**         | **?**              | **10,364.113 μs** | **46.2241 μs** | **40.9765 μs** |  **1.00** | **1562.5000** | **562.5000** | **26061.78 KB** |        **1.00** |
| Query_Normal                  | 10000       | Direct         | ?              |  1,183.285 μs |  4.0183 μs |  3.7587 μs |  0.11 |  162.1094 |  46.8750 |  2665.81 KB |        0.10 |
| Expression_ParametersSwitched | 10000       | Direct         | ?              | 10,417.621 μs | 28.2468 μs | 25.0400 μs |  1.01 | 1578.1250 | 578.1250 |  26231.8 KB |        1.01 |
| Query_ParametersSwitched      | 10000       | Direct         | ?              |  3,026.929 μs |  7.1932 μs |  6.7285 μs |  0.29 |  464.8438 | 140.6250 |  7643.05 KB |        0.29 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **10000**       | **Direct**         | **SecurePassword** | **10,436.653 μs** | **30.8997 μs** | **27.3918 μs** |  **1.00** | **1562.5000** | **562.5000** | **26063.59 KB** |        **1.00** |
| Query_Normal                  | 10000       | Direct         | SecurePassword |  1,189.803 μs |  2.5012 μs |  1.9528 μs |  0.11 |  162.1094 |  41.0156 |  2667.11 KB |        0.10 |
| Expression_ParametersSwitched | 10000       | Direct         | SecurePassword | 10,522.936 μs | 52.1313 μs | 48.7636 μs |  1.01 | 1578.1250 | 578.1250 | 26232.56 KB |        1.01 |
| Query_ParametersSwitched      | 10000       | Direct         | SecurePassword |  3,041.905 μs |  6.0023 μs |  5.6145 μs |  0.29 |  464.8438 | 140.6250 |  7643.31 KB |        0.29 |
