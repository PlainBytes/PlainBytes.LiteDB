```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method                        | DatasetSize | ConnectionType | Password       | Mean         | Error      | StdDev     | Ratio | RatioSD | Gen0      | Gen1     | Allocated   | Alloc Ratio |
|------------------------------ |------------ |--------------- |--------------- |-------------:|-----------:|-----------:|------:|--------:|----------:|---------:|------------:|------------:|
| **Expression_Normal_Baseline**    | **10**          | **Direct**         | **?**              |     **27.00 μs** |   **0.060 μs** |   **0.056 μs** |  **1.00** |    **0.00** |    **2.7161** |   **0.0916** |    **44.72 KB** |        **1.00** |
| Query_Normal                  | 10          | Direct         | ?              |     21.11 μs |   0.046 μs |   0.041 μs |  0.78 |    0.00 |    2.2278 |   0.0610 |     36.4 KB |        0.81 |
| Expression_ParametersSwitched | 10          | Direct         | ?              |     26.50 μs |   0.041 μs |   0.039 μs |  0.98 |    0.00 |    2.6855 |   0.1221 |    44.13 KB |        0.99 |
| Query_ParametersSwitched      | 10          | Direct         | ?              |     21.15 μs |   0.087 μs |   0.081 μs |  0.78 |    0.00 |    2.2278 |   0.0610 |    36.45 KB |        0.81 |
|                               |             |                |                |              |            |            |       |         |           |          |             |             |
| **Expression_Normal_Baseline**    | **10**          | **Direct**         | **SecurePassword** |     **27.20 μs** |   **0.048 μs** |   **0.045 μs** |  **1.00** |    **0.00** |    **2.7161** |   **0.1221** |    **44.72 KB** |        **1.00** |
| Query_Normal                  | 10          | Direct         | SecurePassword |     21.25 μs |   0.068 μs |   0.064 μs |  0.78 |    0.00 |    2.2278 |   0.0610 |    36.41 KB |        0.81 |
| Expression_ParametersSwitched | 10          | Direct         | SecurePassword |     26.40 μs |   0.038 μs |   0.036 μs |  0.97 |    0.00 |    2.6855 |   0.1221 |     44.1 KB |        0.99 |
| Query_ParametersSwitched      | 10          | Direct         | SecurePassword |     21.18 μs |   0.029 μs |   0.026 μs |  0.78 |    0.00 |    2.2278 |   0.0610 |     36.4 KB |        0.81 |
|                               |             |                |                |              |            |            |       |         |           |          |             |             |
| **Expression_Normal_Baseline**    | **50**          | **Direct**         | **?**              |     **81.72 μs** |   **0.164 μs** |   **0.154 μs** |  **1.00** |    **0.00** |    **9.5215** |   **0.6104** |   **157.48 KB** |        **1.00** |
| Query_Normal                  | 50          | Direct         | ?              |     45.88 μs |   0.089 μs |   0.083 μs |  0.56 |    0.00 |    4.3945 |   0.2441 |    72.48 KB |        0.46 |
| Expression_ParametersSwitched | 50          | Direct         | ?              |     75.13 μs |   0.090 μs |   0.075 μs |  0.92 |    0.00 |    9.2773 |   0.4883 |   152.12 KB |        0.97 |
| Query_ParametersSwitched      | 50          | Direct         | ?              |     45.97 μs |   0.140 μs |   0.131 μs |  0.56 |    0.00 |    4.4556 |   0.1831 |    73.07 KB |        0.46 |
|                               |             |                |                |              |            |            |       |         |           |          |             |             |
| **Expression_Normal_Baseline**    | **50**          | **Direct**         | **SecurePassword** |     **81.15 μs** |   **0.251 μs** |   **0.234 μs** |  **1.00** |    **0.00** |    **9.6436** |   **0.6104** |   **157.59 KB** |        **1.00** |
| Query_Normal                  | 50          | Direct         | SecurePassword |     45.79 μs |   0.060 μs |   0.057 μs |  0.56 |    0.00 |    4.3945 |   0.1831 |    72.44 KB |        0.46 |
| Expression_ParametersSwitched | 50          | Direct         | SecurePassword |     75.04 μs |   0.189 μs |   0.177 μs |  0.92 |    0.00 |    9.2773 |   0.6104 |   151.67 KB |        0.96 |
| Query_ParametersSwitched      | 50          | Direct         | SecurePassword |     45.73 μs |   0.108 μs |   0.101 μs |  0.56 |    0.00 |    4.3945 |   0.1831 |    72.34 KB |        0.46 |
|                               |             |                |                |              |            |            |       |         |           |          |             |             |
| **Expression_Normal_Baseline**    | **100**         | **Direct**         | **?**              |    **149.78 μs** |   **0.370 μs** |   **0.328 μs** |  **1.00** |    **0.00** |   **18.3105** |   **1.4648** |   **299.87 KB** |        **1.00** |
| Query_Normal                  | 100         | Direct         | ?              |     79.17 μs |   0.193 μs |   0.171 μs |  0.53 |    0.00 |    7.3242 |   0.3662 |   120.03 KB |        0.40 |
| Expression_ParametersSwitched | 100         | Direct         | ?              |    137.36 μs |   0.142 μs |   0.119 μs |  0.92 |    0.00 |   17.5781 |   1.4648 |   288.06 KB |        0.96 |
| Query_ParametersSwitched      | 100         | Direct         | ?              |     78.61 μs |   0.224 μs |   0.209 μs |  0.52 |    0.00 |    7.2021 |   0.3662 |   119.38 KB |        0.40 |
|                               |             |                |                |              |            |            |       |         |           |          |             |             |
| **Expression_Normal_Baseline**    | **100**         | **Direct**         | **SecurePassword** |    **149.28 μs** |   **0.134 μs** |   **0.119 μs** |  **1.00** |    **0.00** |   **18.3105** |   **1.4648** |   **299.53 KB** |        **1.00** |
| Query_Normal                  | 100         | Direct         | SecurePassword |     78.60 μs |   0.056 μs |   0.047 μs |  0.53 |    0.00 |    7.3242 |   0.4883 |   120.12 KB |        0.40 |
| Expression_ParametersSwitched | 100         | Direct         | SecurePassword |    136.91 μs |   0.249 μs |   0.221 μs |  0.92 |    0.00 |   17.5781 |   1.4648 |   287.75 KB |        0.96 |
| Query_ParametersSwitched      | 100         | Direct         | SecurePassword |     78.73 μs |   0.206 μs |   0.193 μs |  0.53 |    0.00 |    7.3242 |   0.3662 |   120.02 KB |        0.40 |
|                               |             |                |                |              |            |            |       |         |           |          |             |             |
| **Expression_Normal_Baseline**    | **500**         | **Direct**         | **?**              |    **685.78 μs** |   **1.459 μs** |   **1.365 μs** |  **1.00** |    **0.00** |   **86.9141** |  **16.6016** |   **1429.5 KB** |        **1.00** |
| Query_Normal                  | 500         | Direct         | ?              |    323.61 μs |   0.381 μs |   0.356 μs |  0.47 |    0.00 |   28.8086 |   3.9063 |   473.93 KB |        0.33 |
| Expression_ParametersSwitched | 500         | Direct         | ?              |    625.60 μs |   2.270 μs |   2.124 μs |  0.91 |    0.00 |   83.0078 |  14.6484 |  1367.75 KB |        0.96 |
| Query_ParametersSwitched      | 500         | Direct         | ?              |    321.24 μs |   0.521 μs |   0.435 μs |  0.47 |    0.00 |   28.8086 |   3.9063 |   473.11 KB |        0.33 |
|                               |             |                |                |              |            |            |       |         |           |          |             |             |
| **Expression_Normal_Baseline**    | **500**         | **Direct**         | **SecurePassword** |    **688.38 μs** |   **4.341 μs** |   **3.625 μs** |  **1.00** |    **0.01** |   **86.9141** |  **15.6250** |  **1428.87 KB** |        **1.00** |
| Query_Normal                  | 500         | Direct         | SecurePassword |    319.72 μs |   0.747 μs |   0.663 μs |  0.46 |    0.00 |   28.8086 |   3.9063 |   473.39 KB |        0.33 |
| Expression_ParametersSwitched | 500         | Direct         | SecurePassword |    619.73 μs |   1.685 μs |   1.576 μs |  0.90 |    0.01 |   83.0078 |  14.6484 |  1366.25 KB |        0.96 |
| Query_ParametersSwitched      | 500         | Direct         | SecurePassword |    319.98 μs |   0.742 μs |   0.658 μs |  0.46 |    0.00 |   28.8086 |   3.9063 |    473.7 KB |        0.33 |
|                               |             |                |                |              |            |            |       |         |           |          |             |             |
| **Expression_Normal_Baseline**    | **1000**        | **Direct**         | **?**              |  **1,389.95 μs** |  **26.589 μs** |  **29.554 μs** |  **1.00** |    **0.03** |  **173.8281** |  **42.9688** |  **2845.54 KB** |        **1.00** |
| Query_Normal                  | 1000        | Direct         | ?              |    680.70 μs |  10.522 μs |   9.843 μs |  0.49 |    0.01 |   54.6875 |  10.7422 |   900.51 KB |        0.32 |
| Expression_ParametersSwitched | 1000        | Direct         | ?              |  1,339.52 μs |  16.860 μs |  14.946 μs |  0.96 |    0.02 |  166.0156 |  35.1563 |  2720.07 KB |        0.96 |
| Query_ParametersSwitched      | 1000        | Direct         | ?              |    674.34 μs |   9.495 μs |   8.417 μs |  0.49 |    0.01 |   54.6875 |  10.7422 |   901.34 KB |        0.32 |
|                               |             |                |                |              |            |            |       |         |           |          |             |             |
| **Expression_Normal_Baseline**    | **1000**        | **Direct**         | **SecurePassword** |  **1,377.79 μs** |   **4.316 μs** |   **3.604 μs** |  **1.00** |    **0.00** |  **173.8281** |  **42.9688** |  **2845.67 KB** |        **1.00** |
| Query_Normal                  | 1000        | Direct         | SecurePassword |    622.93 μs |   2.917 μs |   2.728 μs |  0.45 |    0.00 |   54.6875 |   9.7656 |   900.91 KB |        0.32 |
| Expression_ParametersSwitched | 1000        | Direct         | SecurePassword |  1,242.38 μs |   4.774 μs |   4.232 μs |  0.90 |    0.00 |  166.0156 |  33.2031 |  2720.61 KB |        0.96 |
| Query_ParametersSwitched      | 1000        | Direct         | SecurePassword |    623.29 μs |   1.854 μs |   1.735 μs |  0.45 |    0.00 |   54.6875 |  11.7188 |   901.66 KB |        0.32 |
|                               |             |                |                |              |            |            |       |         |           |          |             |             |
| **Expression_Normal_Baseline**    | **5000**        | **Direct**         | **?**              |  **7,290.09 μs** |  **31.244 μs** |  **29.226 μs** |  **1.00** |    **0.01** |  **851.5625** | **289.0625** | **14132.01 KB** |        **1.00** |
| Query_Normal                  | 5000        | Direct         | ?              |  3,222.00 μs |  14.482 μs |  13.547 μs |  0.44 |    0.00 |  273.4375 | 109.3750 |   4529.3 KB |        0.32 |
| Expression_ParametersSwitched | 5000        | Direct         | ?              |  6,636.35 μs |  39.368 μs |  36.825 μs |  0.91 |    0.01 |  812.5000 | 359.3750 | 13509.16 KB |        0.96 |
| Query_ParametersSwitched      | 5000        | Direct         | ?              |  3,201.73 μs |  15.174 μs |  14.193 μs |  0.44 |    0.00 |  273.4375 | 105.4688 |  4526.69 KB |        0.32 |
|                               |             |                |                |              |            |            |       |         |           |          |             |             |
| **Expression_Normal_Baseline**    | **5000**        | **Direct**         | **SecurePassword** |  **7,304.46 μs** |  **35.835 μs** |  **33.520 μs** |  **1.00** |    **0.01** |  **851.5625** | **320.3125** | **14129.01 KB** |        **1.00** |
| Query_Normal                  | 5000        | Direct         | SecurePassword |  3,214.09 μs |  12.243 μs |  11.452 μs |  0.44 |    0.00 |  273.4375 | 109.3750 |  4527.86 KB |        0.32 |
| Expression_ParametersSwitched | 5000        | Direct         | SecurePassword |  6,640.60 μs |  35.498 μs |  33.205 μs |  0.91 |    0.01 |  812.5000 | 359.3750 | 13509.65 KB |        0.96 |
| Query_ParametersSwitched      | 5000        | Direct         | SecurePassword |  3,216.87 μs |  18.625 μs |  17.422 μs |  0.44 |    0.00 |  273.4375 | 109.3750 |  4527.28 KB |        0.32 |
|                               |             |                |                |              |            |            |       |         |           |          |             |             |
| **Expression_Normal_Baseline**    | **10000**       | **Direct**         | **?**              | **15,324.35 μs** |  **80.956 μs** |  **71.766 μs** |  **1.00** |    **0.01** | **1703.1250** | **609.3750** | **28260.57 KB** |        **1.00** |
| Query_Normal                  | 10000       | Direct         | ?              |  6,566.10 μs |  44.127 μs |  41.276 μs |  0.43 |    0.00 |  546.8750 | 234.3750 |  9021.84 KB |        0.32 |
| Expression_ParametersSwitched | 10000       | Direct         | ?              | 13,953.11 μs |  78.394 μs |  69.494 μs |  0.91 |    0.01 | 1625.0000 | 546.8750 | 27031.19 KB |        0.96 |
| Query_ParametersSwitched      | 10000       | Direct         | ?              |  6,555.63 μs |  45.469 μs |  42.531 μs |  0.43 |    0.00 |  546.8750 | 234.3750 |  9018.54 KB |        0.32 |
|                               |             |                |                |              |            |            |       |         |           |          |             |             |
| **Expression_Normal_Baseline**    | **10000**       | **Direct**         | **SecurePassword** | **15,330.30 μs** |  **94.359 μs** |  **88.263 μs** |  **1.00** |    **0.01** | **1703.1250** | **609.3750** | **28263.27 KB** |        **1.00** |
| Query_Normal                  | 10000       | Direct         | SecurePassword |  6,530.84 μs |  39.994 μs |  37.411 μs |  0.43 |    0.00 |  546.8750 | 234.3750 |  9018.08 KB |        0.32 |
| Expression_ParametersSwitched | 10000       | Direct         | SecurePassword | 14,004.67 μs | 115.139 μs | 107.701 μs |  0.91 |    0.01 | 1625.0000 | 515.6250 | 27026.03 KB |        0.96 |
| Query_ParametersSwitched      | 10000       | Direct         | SecurePassword |  6,507.91 μs |  27.120 μs |  25.368 μs |  0.42 |    0.00 |  546.8750 | 234.3750 |  9017.98 KB |        0.32 |
