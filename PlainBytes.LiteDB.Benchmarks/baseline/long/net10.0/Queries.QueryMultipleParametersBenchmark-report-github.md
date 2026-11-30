```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method                        | DatasetSize | ConnectionType | Password       | Mean          | Error      | StdDev     | Ratio | Gen0      | Gen1     | Allocated   | Alloc Ratio |
|------------------------------ |------------ |--------------- |--------------- |--------------:|-----------:|-----------:|------:|----------:|---------:|------------:|------------:|
| **Expression_Normal_Baseline**    | **10**          | **Direct**         | **?**              |     **16.814 μs** |  **0.0174 μs** |  **0.0155 μs** |  **1.00** |    **2.3499** |   **0.0610** |    **38.52 KB** |        **1.00** |
| Query_Normal                  | 10          | Direct         | ?              |      6.166 μs |  0.0174 μs |  0.0163 μs |  0.37 |    0.8316 |   0.0153 |    13.69 KB |        0.36 |
| Expression_ParametersSwitched | 10          | Direct         | ?              |     16.957 μs |  0.0308 μs |  0.0273 μs |  1.01 |    2.3804 |   0.0916 |    39.01 KB |        1.01 |
| Query_ParametersSwitched      | 10          | Direct         | ?              |     12.187 μs |  0.0149 μs |  0.0139 μs |  0.72 |    1.7700 |   0.0458 |    29.03 KB |        0.75 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **10**          | **Direct**         | **SecurePassword** |     **16.913 μs** |  **0.0194 μs** |  **0.0172 μs** |  **1.00** |    **2.3499** |   **0.0610** |    **38.66 KB** |        **1.00** |
| Query_Normal                  | 10          | Direct         | SecurePassword |      6.315 μs |  0.0122 μs |  0.0114 μs |  0.37 |    0.8469 |   0.0076 |    13.92 KB |        0.36 |
| Expression_ParametersSwitched | 10          | Direct         | SecurePassword |     17.133 μs |  0.0318 μs |  0.0297 μs |  1.01 |    2.3804 |   0.0916 |    39.09 KB |        1.01 |
| Query_ParametersSwitched      | 10          | Direct         | SecurePassword |     12.157 μs |  0.0538 μs |  0.0477 μs |  0.72 |    1.7700 |   0.0610 |    29.02 KB |        0.75 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **50**          | **Direct**         | **?**              |     **57.022 μs** |  **0.2040 μs** |  **0.1809 μs** |  **1.00** |    **8.7280** |   **0.4272** |   **143.08 KB** |        **1.00** |
| Query_Normal                  | 50          | Direct         | ?              |     14.804 μs |  0.0299 μs |  0.0249 μs |  0.26 |    1.9836 |   0.0610 |    32.54 KB |        0.23 |
| Expression_ParametersSwitched | 50          | Direct         | ?              |     57.554 μs |  0.0995 μs |  0.0831 μs |  1.01 |    8.7891 |   0.4883 |   144.01 KB |        1.01 |
| Query_ParametersSwitched      | 50          | Direct         | ?              |     25.283 μs |  0.1164 μs |  0.0972 μs |  0.44 |    3.6621 |   0.1526 |    60.24 KB |        0.42 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **50**          | **Direct**         | **SecurePassword** |     **56.817 μs** |  **0.1490 μs** |  **0.1394 μs** |  **1.00** |    **8.7280** |   **0.4272** |    **143.3 KB** |        **1.00** |
| Query_Normal                  | 50          | Direct         | SecurePassword |     14.772 μs |  0.0850 μs |  0.0710 μs |  0.26 |    1.9836 |   0.0610 |    32.51 KB |        0.23 |
| Expression_ParametersSwitched | 50          | Direct         | SecurePassword |     57.678 μs |  0.0827 μs |  0.0733 μs |  1.02 |    8.7891 |   0.4272 |   143.87 KB |        1.00 |
| Query_ParametersSwitched      | 50          | Direct         | SecurePassword |     25.353 μs |  0.0790 μs |  0.0617 μs |  0.45 |    3.6926 |   0.1526 |    60.47 KB |        0.42 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **100**         | **Direct**         | **?**              |    **104.031 μs** |  **0.1520 μs** |  **0.1422 μs** |  **1.00** |   **16.6016** |   **0.9766** |   **273.02 KB** |        **1.00** |
| Query_Normal                  | 100         | Direct         | ?              |     17.516 μs |  0.0560 μs |  0.0496 μs |  0.17 |    2.4414 |   0.0916 |     40.1 KB |        0.15 |
| Expression_ParametersSwitched | 100         | Direct         | ?              |    105.899 μs |  0.2470 μs |  0.2310 μs |  1.02 |   16.7236 |   1.0986 |   274.92 KB |        1.01 |
| Query_ParametersSwitched      | 100         | Direct         | ?              |     40.248 μs |  0.0899 μs |  0.0841 μs |  0.39 |    6.1035 |   0.3052 |   100.02 KB |        0.37 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **100**         | **Direct**         | **SecurePassword** |    **104.010 μs** |  **0.3913 μs** |  **0.3268 μs** |  **1.00** |   **16.7236** |   **1.0986** |   **273.42 KB** |        **1.00** |
| Query_Normal                  | 100         | Direct         | SecurePassword |     17.719 μs |  0.0680 μs |  0.0567 μs |  0.17 |    2.4414 |   0.0916 |    40.21 KB |        0.15 |
| Expression_ParametersSwitched | 100         | Direct         | SecurePassword |    105.627 μs |  0.2482 μs |  0.2322 μs |  1.02 |   16.8457 |   1.0986 |   275.44 KB |        1.01 |
| Query_ParametersSwitched      | 100         | Direct         | SecurePassword |     40.290 μs |  0.0795 μs |  0.0705 μs |  0.39 |    6.0425 |   0.2441 |    99.44 KB |        0.36 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **500**         | **Direct**         | **?**              |    **503.650 μs** |  **1.1336 μs** |  **1.0049 μs** |  **1.00** |   **80.0781** |   **9.7656** |  **1315.33 KB** |        **1.00** |
| Query_Normal                  | 500         | Direct         | ?              |     69.818 μs |  0.0770 μs |  0.0643 μs |  0.14 |    9.1553 |   0.6104 |   149.99 KB |        0.11 |
| Expression_ParametersSwitched | 500         | Direct         | ?              |    507.838 μs |  1.8937 μs |  1.7714 μs |  1.01 |   80.0781 |   9.7656 |  1323.67 KB |        1.01 |
| Query_ParametersSwitched      | 500         | Direct         | ?              |    162.832 μs |  0.4110 μs |  0.3644 μs |  0.32 |   24.1699 |   1.7090 |   397.88 KB |        0.30 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **500**         | **Direct**         | **SecurePassword** |    **503.305 μs** |  **0.9604 μs** |  **0.8513 μs** |  **1.00** |   **80.0781** |  **10.7422** |  **1314.61 KB** |        **1.00** |
| Query_Normal                  | 500         | Direct         | SecurePassword |     69.911 μs |  0.1969 μs |  0.1842 μs |  0.14 |    9.1553 |   0.6104 |   149.95 KB |        0.11 |
| Expression_ParametersSwitched | 500         | Direct         | SecurePassword |    507.432 μs |  0.9925 μs |  0.9284 μs |  1.01 |   80.0781 |   9.7656 |  1323.53 KB |        1.01 |
| Query_ParametersSwitched      | 500         | Direct         | SecurePassword |    162.352 μs |  0.3675 μs |  0.3438 μs |  0.32 |   24.1699 |   1.7090 |   397.91 KB |        0.30 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **1000**        | **Direct**         | **?**              |    **998.447 μs** |  **1.7803 μs** |  **1.6653 μs** |  **1.00** |  **160.1563** |  **29.2969** |  **2621.66 KB** |        **1.00** |
| Query_Normal                  | 1000        | Direct         | ?              |    123.579 μs |  0.1162 μs |  0.1087 μs |  0.12 |   16.3574 |   1.4648 |   269.81 KB |        0.10 |
| Expression_ParametersSwitched | 1000        | Direct         | ?              |  1,008.934 μs |  1.8396 μs |  1.5361 μs |  1.01 |  160.1563 |  29.2969 |  2638.66 KB |        1.01 |
| Query_ParametersSwitched      | 1000        | Direct         | ?              |    306.695 μs |  1.3534 μs |  1.1302 μs |  0.31 |   46.3867 |   4.8828 |   758.73 KB |        0.29 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **1000**        | **Direct**         | **SecurePassword** |  **1,033.538 μs** |  **5.4718 μs** |  **5.1184 μs** |  **1.00** |  **160.1563** |  **31.2500** |  **2622.09 KB** |        **1.00** |
| Query_Normal                  | 1000        | Direct         | SecurePassword |    128.283 μs |  0.7810 μs |  0.7305 μs |  0.12 |   16.3574 |   1.4648 |   270.53 KB |        0.10 |
| Expression_ParametersSwitched | 1000        | Direct         | SecurePassword |  1,014.997 μs |  1.1868 μs |  1.1102 μs |  0.98 |  160.1563 |  29.2969 |   2638.2 KB |        1.01 |
| Query_ParametersSwitched      | 1000        | Direct         | SecurePassword |    306.817 μs |  0.4331 μs |  0.3839 μs |  0.30 |   46.3867 |   4.8828 |   759.23 KB |        0.29 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **5000**        | **Direct**         | **?**              |  **5,209.514 μs** | **12.9675 μs** | **12.1298 μs** |  **1.00** |  **781.2500** | **210.9375** | **13017.19 KB** |        **1.00** |
| Query_Normal                  | 5000        | Direct         | ?              |    604.973 μs |  0.4881 μs |  0.4327 μs |  0.12 |   80.0781 |  16.6016 |  1311.86 KB |        0.10 |
| Expression_ParametersSwitched | 5000        | Direct         | ?              |  5,241.485 μs |  8.3684 μs |  7.8278 μs |  1.01 |  789.0625 | 203.1250 | 13106.21 KB |        1.01 |
| Query_ParametersSwitched      | 5000        | Direct         | ?              |  1,555.582 μs |  4.5941 μs |  4.2974 μs |  0.30 |  234.3750 |  56.6406 |  3830.44 KB |        0.29 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **5000**        | **Direct**         | **SecurePassword** |  **5,182.011 μs** | **12.0098 μs** | **11.2340 μs** |  **1.00** |  **781.2500** | **210.9375** | **13015.58 KB** |        **1.00** |
| Query_Normal                  | 5000        | Direct         | SecurePassword |    603.425 μs |  0.4159 μs |  0.3687 μs |  0.12 |   80.0781 |  16.6016 |  1311.59 KB |        0.10 |
| Expression_ParametersSwitched | 5000        | Direct         | SecurePassword |  5,246.966 μs |  9.5423 μs |  8.9259 μs |  1.01 |  789.0625 | 203.1250 | 13109.77 KB |        1.01 |
| Query_ParametersSwitched      | 5000        | Direct         | SecurePassword |  1,551.523 μs |  8.7220 μs |  8.1585 μs |  0.30 |  234.3750 |  56.6406 |  3830.48 KB |        0.29 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **10000**       | **Direct**         | **?**              | **10,758.299 μs** | **32.6686 μs** | **28.9598 μs** |  **1.00** | **1562.5000** | **562.5000** | **26062.02 KB** |        **1.00** |
| Query_Normal                  | 10000       | Direct         | ?              |  1,265.235 μs |  8.3067 μs |  7.7701 μs |  0.12 |  162.1094 |  44.9219 |  2666.81 KB |        0.10 |
| Expression_ParametersSwitched | 10000       | Direct         | ?              | 10,823.327 μs | 24.1145 μs | 21.3769 μs |  1.01 | 1578.1250 | 578.1250 | 26233.42 KB |        1.01 |
| Query_ParametersSwitched      | 10000       | Direct         | ?              |  3,156.302 μs |  4.9637 μs |  4.6431 μs |  0.29 |  464.8438 | 144.5313 |  7643.39 KB |        0.29 |
|                               |             |                |                |               |            |            |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **10000**       | **Direct**         | **SecurePassword** | **10,785.748 μs** | **24.2006 μs** | **18.8942 μs** |  **1.00** | **1562.5000** | **562.5000** | **26060.08 KB** |        **1.00** |
| Query_Normal                  | 10000       | Direct         | SecurePassword |  1,267.357 μs |  4.9983 μs |  4.6754 μs |  0.12 |  162.1094 |  44.9219 |  2666.98 KB |        0.10 |
| Expression_ParametersSwitched | 10000       | Direct         | SecurePassword | 10,902.343 μs | 33.2537 μs | 31.1055 μs |  1.01 | 1578.1250 | 578.1250 | 26237.24 KB |        1.01 |
| Query_ParametersSwitched      | 10000       | Direct         | SecurePassword |  3,173.687 μs |  4.8191 μs |  4.5078 μs |  0.29 |  464.8438 | 140.6250 |  7641.76 KB |        0.29 |
