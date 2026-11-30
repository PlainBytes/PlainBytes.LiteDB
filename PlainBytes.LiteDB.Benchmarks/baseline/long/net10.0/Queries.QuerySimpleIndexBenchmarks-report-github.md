```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method                  | DatasetSize | ConnectionType | Password       | Mean          | Error      | StdDev     | Ratio | Gen0      | Gen1     | Gen2    | Allocated   | Alloc Ratio |
|------------------------ |------------ |--------------- |--------------- |--------------:|-----------:|-----------:|------:|----------:|---------:|--------:|------------:|------------:|
| **FindWithExpression**      | **10**          | **Direct**         | **?**              |     **14.805 μs** |  **0.0567 μs** |  **0.0443 μs** |  **1.00** |    **2.1667** |   **0.0610** |       **-** |    **35.63 KB** |        **1.00** |
| FindWithQuery           | 10          | Direct         | ?              |     13.517 μs |  0.0425 μs |  0.0398 μs |  0.91 |    2.1057 |   0.0610 |       - |    34.63 KB |        0.97 |
| FindWithIndexExpression | 10          | Direct         | ?              |      5.224 μs |  0.0115 μs |  0.0107 μs |  0.35 |    0.5951 |   0.0076 |       - |     9.73 KB |        0.27 |
| FindWithIndexQuery      | 10          | Direct         | ?              |      4.291 μs |  0.0045 μs |  0.0037 μs |  0.29 |    0.5569 |   0.0076 |       - |      9.1 KB |        0.26 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **10**          | **Direct**         | **SecurePassword** |     **14.766 μs** |  **0.0374 μs** |  **0.0312 μs** |  **1.00** |    **2.1667** |   **0.0610** |       **-** |    **35.59 KB** |        **1.00** |
| FindWithQuery           | 10          | Direct         | SecurePassword |     13.573 μs |  0.0245 μs |  0.0230 μs |  0.92 |    2.1210 |   0.0610 |       - |    34.79 KB |        0.98 |
| FindWithIndexExpression | 10          | Direct         | SecurePassword |      5.330 μs |  0.0189 μs |  0.0168 μs |  0.36 |    0.6027 |   0.0076 |       - |     9.97 KB |        0.28 |
| FindWithIndexQuery      | 10          | Direct         | SecurePassword |      4.319 μs |  0.0067 μs |  0.0063 μs |  0.29 |    0.5569 |   0.0076 |       - |     9.16 KB |        0.26 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **50**          | **Direct**         | **?**              |     **59.785 μs** |  **0.1233 μs** |  **0.1153 μs** |  **1.00** |    **8.6060** |   **0.4272** |       **-** |   **140.84 KB** |        **1.00** |
| FindWithQuery           | 50          | Direct         | ?              |     58.188 μs |  0.1299 μs |  0.1215 μs |  0.97 |    8.5449 |   0.4272 |       - |    139.9 KB |        0.99 |
| FindWithIndexExpression | 50          | Direct         | ?              |     18.276 μs |  0.0343 μs |  0.0268 μs |  0.31 |    1.7395 |   0.0305 |       - |    28.59 KB |        0.20 |
| FindWithIndexQuery      | 50          | Direct         | ?              |     17.099 μs |  0.0217 μs |  0.0181 μs |  0.29 |    1.7090 |   0.0610 |       - |       28 KB |        0.20 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **50**          | **Direct**         | **SecurePassword** |     **59.922 μs** |  **0.0536 μs** |  **0.0475 μs** |  **1.00** |    **8.6060** |   **0.4272** |       **-** |   **140.91 KB** |        **1.00** |
| FindWithQuery           | 50          | Direct         | SecurePassword |     57.878 μs |  0.1048 μs |  0.0980 μs |  0.97 |    8.5449 |   0.3662 |       - |   139.71 KB |        0.99 |
| FindWithIndexExpression | 50          | Direct         | SecurePassword |     18.392 μs |  0.0327 μs |  0.0273 μs |  0.31 |    1.7700 |   0.0305 |       - |    28.98 KB |        0.21 |
| FindWithIndexQuery      | 50          | Direct         | SecurePassword |     17.243 μs |  0.0533 μs |  0.0472 μs |  0.29 |    1.7090 |   0.0305 |       - |    28.13 KB |        0.20 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **100**         | **Direct**         | **?**              |    **109.978 μs** |  **0.2038 μs** |  **0.1702 μs** |  **1.00** |   **16.4795** |   **0.9766** |       **-** |   **270.82 KB** |        **1.00** |
| FindWithQuery           | 100         | Direct         | ?              |    107.945 μs |  0.4120 μs |  0.3652 μs |  0.98 |   16.4795 |   0.9766 |       - |    269.8 KB |        1.00 |
| FindWithIndexExpression | 100         | Direct         | ?              |     24.241 μs |  0.2228 μs |  0.2084 μs |  0.22 |    2.2888 |   0.0916 |       - |    37.55 KB |        0.14 |
| FindWithIndexQuery      | 100         | Direct         | ?              |     23.145 μs |  0.3795 μs |  0.3550 μs |  0.21 |    2.1973 |   0.0610 |       - |    36.18 KB |        0.13 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **100**         | **Direct**         | **SecurePassword** |    **109.900 μs** |  **0.9082 μs** |  **0.8051 μs** |  **1.00** |   **16.4795** |   **0.9766** |       **-** |   **270.84 KB** |        **1.00** |
| FindWithQuery           | 100         | Direct         | SecurePassword |    108.876 μs |  1.2343 μs |  1.1545 μs |  0.99 |   16.4795 |   0.9766 |       - |      270 KB |        1.00 |
| FindWithIndexExpression | 100         | Direct         | SecurePassword |     23.967 μs |  0.0632 μs |  0.0528 μs |  0.22 |    2.2583 |   0.0610 |       - |    37.14 KB |        0.14 |
| FindWithIndexQuery      | 100         | Direct         | SecurePassword |     22.201 μs |  0.0127 μs |  0.0106 μs |  0.20 |    2.1973 |   0.0610 |       - |       36 KB |        0.13 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **500**         | **Direct**         | **?**              |    **529.017 μs** |  **0.9882 μs** |  **0.9244 μs** |  **1.00** |   **80.0781** |  **10.7422** |       **-** |   **1314.6 KB** |        **1.00** |
| FindWithQuery           | 500         | Direct         | ?              |    522.144 μs |  1.5410 μs |  1.4414 μs |  0.99 |   80.0781 |  10.7422 |       - |  1313.31 KB |        1.00 |
| FindWithIndexExpression | 500         | Direct         | ?              |     95.816 μs |  0.2413 μs |  0.2257 μs |  0.18 |    9.0332 |   0.6104 |       - |   148.88 KB |        0.11 |
| FindWithIndexQuery      | 500         | Direct         | ?              |     94.166 μs |  0.2359 μs |  0.1970 μs |  0.18 |    9.0332 |   0.6104 |       - |   148.13 KB |        0.11 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **500**         | **Direct**         | **SecurePassword** |    **529.720 μs** |  **0.6403 μs** |  **0.5990 μs** |  **1.00** |   **80.0781** |  **10.7422** |       **-** |  **1314.32 KB** |        **1.00** |
| FindWithQuery           | 500         | Direct         | SecurePassword |    526.423 μs |  0.9762 μs |  0.9131 μs |  0.99 |   80.0781 |  10.7422 |       - |  1314.28 KB |        1.00 |
| FindWithIndexExpression | 500         | Direct         | SecurePassword |     97.118 μs |  0.0967 μs |  0.0905 μs |  0.18 |    9.0332 |   0.7324 |       - |   149.36 KB |        0.11 |
| FindWithIndexQuery      | 500         | Direct         | SecurePassword |     95.459 μs |  0.1013 μs |  0.0898 μs |  0.18 |    9.0332 |   0.6104 |       - |    148.7 KB |        0.11 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **1000**        | **Direct**         | **?**              |  **1,052.252 μs** |  **2.7501 μs** |  **2.5724 μs** |  **1.00** |  **160.1563** |  **33.2031** |       **-** |  **2624.16 KB** |        **1.00** |
| FindWithQuery           | 1000        | Direct         | ?              |  1,049.083 μs |  1.3691 μs |  1.2137 μs |  1.00 |  160.1563 |  31.2500 |       - |  2622.27 KB |        1.00 |
| FindWithIndexExpression | 1000        | Direct         | ?              |    175.329 μs |  0.4120 μs |  0.3652 μs |  0.17 |   16.6016 |   1.7090 |       - |   271.35 KB |        0.10 |
| FindWithIndexQuery      | 1000        | Direct         | ?              |    173.401 μs |  0.3983 μs |  0.3725 μs |  0.16 |   16.3574 |   1.9531 |       - |   270.96 KB |        0.10 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **1000**        | **Direct**         | **SecurePassword** |  **1,054.039 μs** |  **3.9490 μs** |  **3.6939 μs** |  **1.00** |  **160.1563** |  **33.2031** |       **-** |  **2624.23 KB** |        **1.00** |
| FindWithQuery           | 1000        | Direct         | SecurePassword |  1,049.690 μs |  1.1197 μs |  0.9926 μs |  1.00 |  160.1563 |  33.2031 |       - |  2623.26 KB |        1.00 |
| FindWithIndexExpression | 1000        | Direct         | SecurePassword |    174.020 μs |  0.4361 μs |  0.4079 μs |  0.17 |   16.6016 |   1.7090 |       - |   271.21 KB |        0.10 |
| FindWithIndexQuery      | 1000        | Direct         | SecurePassword |    173.621 μs |  0.2085 μs |  0.1741 μs |  0.16 |   16.3574 |   1.7090 |       - |   270.54 KB |        0.10 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **5000**        | **Direct**         | **?**              |  **5,497.918 μs** | **16.3217 μs** | **15.2673 μs** |  **1.00** |  **789.0625** | **257.8125** |       **-** | **13038.22 KB** |        **1.00** |
| FindWithQuery           | 5000        | Direct         | ?              |  5,463.211 μs |  7.8394 μs |  7.3330 μs |  0.99 |  789.0625 | 257.8125 |       - | 13039.67 KB |        1.00 |
| FindWithIndexExpression | 5000        | Direct         | ?              |    866.458 μs |  1.2071 μs |  1.1291 μs |  0.16 |   81.0547 |  22.4609 |       - |  1334.81 KB |        0.10 |
| FindWithIndexQuery      | 5000        | Direct         | ?              |    863.994 μs |  1.3928 μs |  1.1630 μs |  0.16 |   81.0547 |  20.5078 |       - |  1332.78 KB |        0.10 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **5000**        | **Direct**         | **SecurePassword** |  **5,496.924 μs** | **13.4650 μs** | **12.5952 μs** |  **1.00** |  **789.0625** | **250.0000** |       **-** | **13044.13 KB** |        **1.00** |
| FindWithQuery           | 5000        | Direct         | SecurePassword |  5,464.522 μs |  7.3105 μs |  6.4806 μs |  0.99 |  789.0625 | 257.8125 |       - | 13037.18 KB |        1.00 |
| FindWithIndexExpression | 5000        | Direct         | SecurePassword |    869.720 μs |  1.8256 μs |  1.7077 μs |  0.16 |   81.0547 |  19.5313 |       - |  1334.05 KB |        0.10 |
| FindWithIndexQuery      | 5000        | Direct         | SecurePassword |    866.216 μs |  1.8978 μs |  1.7752 μs |  0.16 |   81.0547 |  20.5078 |       - |  1333.02 KB |        0.10 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **10000**       | **Direct**         | **?**              | **11,628.386 μs** | **24.9288 μs** | **23.3184 μs** |  **1.00** | **1578.1250** | **593.7500** | **15.6250** | **26109.26 KB** |        **1.00** |
| FindWithQuery           | 10000       | Direct         | ?              | 11,505.839 μs | 48.3819 μs | 45.2564 μs |  0.99 | 1578.1250 | 593.7500 | 15.6250 | 26105.32 KB |        1.00 |
| FindWithIndexExpression | 10000       | Direct         | ?              |  1,792.803 μs |  2.7155 μs |  2.4072 μs |  0.15 |  164.0625 |  62.5000 |       - |  2710.94 KB |        0.10 |
| FindWithIndexQuery      | 10000       | Direct         | ?              |  1,786.743 μs |  3.6541 μs |  3.4180 μs |  0.15 |  164.0625 |  60.5469 |       - |  2710.34 KB |        0.10 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **10000**       | **Direct**         | **SecurePassword** | **11,582.485 μs** | **31.8547 μs** | **28.2384 μs** |  **1.00** | **1578.1250** | **593.7500** | **15.6250** |  **26103.5 KB** |        **1.00** |
| FindWithQuery           | 10000       | Direct         | SecurePassword | 11,576.795 μs | 25.2090 μs | 23.5805 μs |  1.00 | 1578.1250 | 593.7500 | 15.6250 | 26104.93 KB |        1.00 |
| FindWithIndexExpression | 10000       | Direct         | SecurePassword |  1,785.645 μs |  4.5116 μs |  3.5224 μs |  0.15 |  164.0625 |  60.5469 |       - |  2711.05 KB |        0.10 |
| FindWithIndexQuery      | 10000       | Direct         | SecurePassword |  1,775.751 μs |  3.7237 μs |  3.1094 μs |  0.15 |  164.0625 |  62.5000 |       - |  2708.08 KB |        0.10 |
