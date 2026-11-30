```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method                  | DatasetSize | ConnectionType | Password       | Mean          | Error      | StdDev     | Ratio | Gen0      | Gen1     | Gen2    | Allocated   | Alloc Ratio |
|------------------------ |------------ |--------------- |--------------- |--------------:|-----------:|-----------:|------:|----------:|---------:|--------:|------------:|------------:|
| **FindWithExpression**      | **10**          | **Direct**         | **?**              |     **14.288 μs** |  **0.0514 μs** |  **0.0429 μs** |  **1.00** |    **2.1820** |   **0.0610** |       **-** |     **35.7 KB** |        **1.00** |
| FindWithQuery           | 10          | Direct         | ?              |     13.192 μs |  0.0196 μs |  0.0174 μs |  0.92 |    2.1057 |   0.0610 |       - |    34.58 KB |        0.97 |
| FindWithIndexExpression | 10          | Direct         | ?              |      4.889 μs |  0.0114 μs |  0.0106 μs |  0.34 |    0.5875 |   0.0076 |       - |     9.64 KB |        0.27 |
| FindWithIndexQuery      | 10          | Direct         | ?              |      4.008 μs |  0.0081 μs |  0.0068 μs |  0.28 |    0.5417 |   0.0076 |       - |     8.94 KB |        0.25 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **10**          | **Direct**         | **SecurePassword** |     **14.359 μs** |  **0.0330 μs** |  **0.0293 μs** |  **1.00** |    **2.1667** |   **0.0610** |       **-** |    **35.63 KB** |        **1.00** |
| FindWithQuery           | 10          | Direct         | SecurePassword |     13.168 μs |  0.0423 μs |  0.0396 μs |  0.92 |    2.1210 |   0.0610 |       - |    34.75 KB |        0.98 |
| FindWithIndexExpression | 10          | Direct         | SecurePassword |      5.014 μs |  0.0114 μs |  0.0096 μs |  0.35 |    0.6027 |   0.0076 |       - |     9.88 KB |        0.28 |
| FindWithIndexQuery      | 10          | Direct         | SecurePassword |      3.915 μs |  0.0058 μs |  0.0048 μs |  0.27 |    0.5264 |   0.0076 |       - |     8.67 KB |        0.24 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **50**          | **Direct**         | **?**              |     **56.527 μs** |  **0.0848 μs** |  **0.0752 μs** |  **1.00** |    **8.5449** |   **0.4272** |       **-** |   **140.42 KB** |        **1.00** |
| FindWithQuery           | 50          | Direct         | ?              |     55.120 μs |  0.1388 μs |  0.1298 μs |  0.98 |    8.5449 |   0.4272 |       - |   139.89 KB |        1.00 |
| FindWithIndexExpression | 50          | Direct         | ?              |     16.576 μs |  0.0211 μs |  0.0176 μs |  0.29 |    1.7395 |   0.0305 |       - |    28.69 KB |        0.20 |
| FindWithIndexQuery      | 50          | Direct         | ?              |     15.312 μs |  0.0174 μs |  0.0155 μs |  0.27 |    1.7090 |   0.0305 |       - |    28.04 KB |        0.20 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **50**          | **Direct**         | **SecurePassword** |     **57.056 μs** |  **0.0572 μs** |  **0.0535 μs** |  **1.00** |    **8.5449** |   **0.4272** |       **-** |    **140.4 KB** |        **1.00** |
| FindWithQuery           | 50          | Direct         | SecurePassword |     55.524 μs |  0.1049 μs |  0.0981 μs |  0.97 |    8.4839 |   0.4272 |       - |   139.41 KB |        0.99 |
| FindWithIndexExpression | 50          | Direct         | SecurePassword |     16.705 μs |  0.0304 μs |  0.0270 μs |  0.29 |    1.7700 |   0.0305 |       - |    28.97 KB |        0.21 |
| FindWithIndexQuery      | 50          | Direct         | SecurePassword |     15.387 μs |  0.0251 μs |  0.0223 μs |  0.27 |    1.6785 |   0.0305 |       - |    27.88 KB |        0.20 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **100**         | **Direct**         | **?**              |    **105.159 μs** |  **0.2125 μs** |  **0.1988 μs** |  **1.00** |   **16.4795** |   **1.0986** |       **-** |   **271.03 KB** |        **1.00** |
| FindWithQuery           | 100         | Direct         | ?              |    103.499 μs |  0.1581 μs |  0.1479 μs |  0.98 |   16.4795 |   0.9766 |       - |   269.95 KB |        1.00 |
| FindWithIndexExpression | 100         | Direct         | ?              |     21.231 μs |  0.0350 μs |  0.0327 μs |  0.20 |    2.2583 |   0.0610 |       - |    36.98 KB |        0.14 |
| FindWithIndexQuery      | 100         | Direct         | ?              |     20.200 μs |  0.0614 μs |  0.0574 μs |  0.19 |    2.1973 |   0.0610 |       - |    36.08 KB |        0.13 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **100**         | **Direct**         | **SecurePassword** |    **104.777 μs** |  **0.2680 μs** |  **0.2507 μs** |  **1.00** |   **16.4795** |   **0.9766** |       **-** |   **270.88 KB** |        **1.00** |
| FindWithQuery           | 100         | Direct         | SecurePassword |    103.054 μs |  0.1803 μs |  0.1598 μs |  0.98 |   16.4795 |   0.9766 |       - |   269.62 KB |        1.00 |
| FindWithIndexExpression | 100         | Direct         | SecurePassword |     21.717 μs |  0.0302 μs |  0.0283 μs |  0.21 |    2.2583 |   0.0610 |       - |    37.27 KB |        0.14 |
| FindWithIndexQuery      | 100         | Direct         | SecurePassword |     20.172 μs |  0.0416 μs |  0.0389 μs |  0.19 |    2.1973 |   0.0610 |       - |    36.14 KB |        0.13 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **500**         | **Direct**         | **?**              |    **506.056 μs** |  **1.3719 μs** |  **1.2833 μs** |  **1.00** |   **80.0781** |  **10.7422** |       **-** |  **1314.59 KB** |        **1.00** |
| FindWithQuery           | 500         | Direct         | ?              |    502.996 μs |  0.4567 μs |  0.3813 μs |  0.99 |   80.0781 |  10.7422 |       - |  1312.54 KB |        1.00 |
| FindWithIndexExpression | 500         | Direct         | ?              |     86.626 μs |  0.2796 μs |  0.2334 μs |  0.17 |    9.0332 |   0.7324 |       - |   149.53 KB |        0.11 |
| FindWithIndexQuery      | 500         | Direct         | ?              |     84.507 μs |  0.0997 μs |  0.0933 μs |  0.17 |    9.0332 |   0.6104 |       - |   147.84 KB |        0.11 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **500**         | **Direct**         | **SecurePassword** |    **500.430 μs** |  **2.0219 μs** |  **1.8913 μs** |  **1.00** |   **80.0781** |  **10.7422** |       **-** |  **1313.86 KB** |        **1.00** |
| FindWithQuery           | 500         | Direct         | SecurePassword |    501.840 μs |  0.7498 μs |  0.6647 μs |  1.00 |   80.0781 |  10.7422 |       - |  1313.02 KB |        1.00 |
| FindWithIndexExpression | 500         | Direct         | SecurePassword |     86.650 μs |  0.2173 μs |  0.1927 μs |  0.17 |    9.0332 |   0.6104 |       - |   149.29 KB |        0.11 |
| FindWithIndexQuery      | 500         | Direct         | SecurePassword |     85.153 μs |  0.1362 μs |  0.1208 μs |  0.17 |    9.0332 |   0.6104 |       - |   148.28 KB |        0.11 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **1000**        | **Direct**         | **?**              |  **1,005.499 μs** |  **1.8536 μs** |  **1.4472 μs** |  **1.00** |  **160.1563** |  **35.1563** |       **-** |  **2625.42 KB** |        **1.00** |
| FindWithQuery           | 1000        | Direct         | ?              |  1,007.454 μs |  1.4011 μs |  1.1700 μs |  1.00 |  160.1563 |  33.2031 |       - |  2623.39 KB |        1.00 |
| FindWithIndexExpression | 1000        | Direct         | ?              |    156.941 μs |  0.2792 μs |  0.2611 μs |  0.16 |   16.3574 |   1.7090 |       - |   271.04 KB |        0.10 |
| FindWithIndexQuery      | 1000        | Direct         | ?              |    156.192 μs |  0.1522 μs |  0.1424 μs |  0.16 |   16.3574 |   1.9531 |       - |   270.06 KB |        0.10 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **1000**        | **Direct**         | **SecurePassword** |  **1,008.213 μs** |  **2.5490 μs** |  **2.2597 μs** |  **1.00** |  **160.1563** |  **33.2031** |       **-** |  **2626.04 KB** |        **1.00** |
| FindWithQuery           | 1000        | Direct         | SecurePassword |  1,011.431 μs |  0.9934 μs |  0.8296 μs |  1.00 |  160.1563 |  31.2500 |       - |  2622.25 KB |        1.00 |
| FindWithIndexExpression | 1000        | Direct         | SecurePassword |    157.272 μs |  0.6717 μs |  0.6283 μs |  0.16 |   16.3574 |   1.7090 |       - |   270.87 KB |        0.10 |
| FindWithIndexQuery      | 1000        | Direct         | SecurePassword |    154.373 μs |  0.4213 μs |  0.3735 μs |  0.15 |   16.6016 |   1.7090 |       - |   271.46 KB |        0.10 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **5000**        | **Direct**         | **?**              |  **5,270.275 μs** | **14.7336 μs** | **13.7818 μs** |  **1.00** |  **789.0625** | **250.0000** |       **-** | **13041.61 KB** |        **1.00** |
| FindWithQuery           | 5000        | Direct         | ?              |  5,271.219 μs |  8.9739 μs |  8.3942 μs |  1.00 |  789.0625 | 250.0000 |       - | 13040.79 KB |        1.00 |
| FindWithIndexExpression | 5000        | Direct         | ?              |    778.823 μs |  1.3949 μs |  1.3048 μs |  0.15 |   81.0547 |  20.5078 |       - |   1334.1 KB |        0.10 |
| FindWithIndexQuery      | 5000        | Direct         | ?              |    779.467 μs |  2.6111 μs |  2.1804 μs |  0.15 |   81.0547 |  19.5313 |       - |  1333.52 KB |        0.10 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **5000**        | **Direct**         | **SecurePassword** |  **5,305.954 μs** | **19.1776 μs** | **17.9387 μs** |  **1.00** |  **789.0625** | **250.0000** |       **-** | **13042.42 KB** |        **1.00** |
| FindWithQuery           | 5000        | Direct         | SecurePassword |  5,245.807 μs | 11.0843 μs |  9.8260 μs |  0.99 |  789.0625 | 257.8125 |       - | 13038.94 KB |        1.00 |
| FindWithIndexExpression | 5000        | Direct         | SecurePassword |    775.556 μs |  1.9003 μs |  1.7775 μs |  0.15 |   81.0547 |  19.5313 |       - |  1333.76 KB |        0.10 |
| FindWithIndexQuery      | 5000        | Direct         | SecurePassword |    778.467 μs |  1.0780 μs |  1.0084 μs |  0.15 |   81.0547 |  20.5078 |       - |   1333.2 KB |        0.10 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **10000**       | **Direct**         | **?**              | **11,183.073 μs** | **36.8105 μs** | **32.6316 μs** |  **1.00** | **1578.1250** | **593.7500** | **15.6250** | **26104.98 KB** |        **1.00** |
| FindWithQuery           | 10000       | Direct         | ?              | 11,171.713 μs | 25.5396 μs | 22.6402 μs |  1.00 | 1578.1250 | 593.7500 | 15.6250 | 26110.56 KB |        1.00 |
| FindWithIndexExpression | 10000       | Direct         | ?              |  1,608.354 μs |  6.6254 μs |  6.1974 μs |  0.14 |  164.0625 |  60.5469 |       - |  2711.16 KB |        0.10 |
| FindWithIndexQuery      | 10000       | Direct         | ?              |  1,609.587 μs |  1.4939 μs |  1.3243 μs |  0.14 |  164.0625 |  60.5469 |       - |  2709.09 KB |        0.10 |
|                         |             |                |                |               |            |            |       |           |          |         |             |             |
| **FindWithExpression**      | **10000**       | **Direct**         | **SecurePassword** | **11,146.777 μs** | **19.6113 μs** | **18.3444 μs** |  **1.00** | **1578.1250** | **593.7500** | **15.6250** | **26108.86 KB** |        **1.00** |
| FindWithQuery           | 10000       | Direct         | SecurePassword | 11,232.017 μs | 30.0639 μs | 26.6509 μs |  1.01 | 1578.1250 | 593.7500 | 15.6250 | 26108.03 KB |        1.00 |
| FindWithIndexExpression | 10000       | Direct         | SecurePassword |  1,602.243 μs |  3.0621 μs |  2.7145 μs |  0.14 |  164.0625 |  60.5469 |       - |  2711.27 KB |        0.10 |
| FindWithIndexQuery      | 10000       | Direct         | SecurePassword |  1,600.865 μs |  3.8889 μs |  3.4474 μs |  0.14 |  164.0625 |  62.5000 |       - |  2708.95 KB |        0.10 |
