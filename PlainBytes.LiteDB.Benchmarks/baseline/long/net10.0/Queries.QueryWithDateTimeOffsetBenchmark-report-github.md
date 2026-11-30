```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method                        | DatasetSize | ConnectionType | Password       | Mean         | Error     | StdDev    | Ratio | Gen0      | Gen1     | Allocated   | Alloc Ratio |
|------------------------------ |------------ |--------------- |--------------- |-------------:|----------:|----------:|------:|----------:|---------:|------------:|------------:|
| **Expression_Normal_Baseline**    | **10**          | **Direct**         | **?**              |     **30.05 μs** |  **0.093 μs** |  **0.082 μs** |  **1.00** |    **2.7466** |   **0.1221** |    **44.92 KB** |        **1.00** |
| Query_Normal                  | 10          | Direct         | ?              |     23.72 μs |  0.087 μs |  0.081 μs |  0.79 |    2.2278 |   0.0610 |    36.59 KB |        0.81 |
| Expression_ParametersSwitched | 10          | Direct         | ?              |     29.07 μs |  0.076 μs |  0.068 μs |  0.97 |    2.6855 |   0.0916 |    44.28 KB |        0.99 |
| Query_ParametersSwitched      | 10          | Direct         | ?              |     23.95 μs |  0.088 μs |  0.083 μs |  0.80 |    2.2583 |   0.0610 |    37.02 KB |        0.82 |
|                               |             |                |                |              |           |           |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **10**          | **Direct**         | **SecurePassword** |     **29.98 μs** |  **0.080 μs** |  **0.067 μs** |  **1.00** |    **2.7466** |   **0.1221** |     **44.9 KB** |        **1.00** |
| Query_Normal                  | 10          | Direct         | SecurePassword |     24.05 μs |  0.027 μs |  0.024 μs |  0.80 |    2.2278 |   0.0610 |    36.84 KB |        0.82 |
| Expression_ParametersSwitched | 10          | Direct         | SecurePassword |     29.09 μs |  0.056 μs |  0.052 μs |  0.97 |    2.6855 |   0.0916 |    44.22 KB |        0.98 |
| Query_ParametersSwitched      | 10          | Direct         | SecurePassword |     23.63 μs |  0.106 μs |  0.099 μs |  0.79 |    2.2278 |   0.0610 |    36.51 KB |        0.81 |
|                               |             |                |                |              |           |           |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **50**          | **Direct**         | **?**              |     **89.16 μs** |  **0.179 μs** |  **0.168 μs** |  **1.00** |    **9.6436** |   **0.6104** |   **157.63 KB** |        **1.00** |
| Query_Normal                  | 50          | Direct         | ?              |     52.04 μs |  0.081 μs |  0.076 μs |  0.58 |    4.4556 |   0.1831 |    72.95 KB |        0.46 |
| Expression_ParametersSwitched | 50          | Direct         | ?              |     81.84 μs |  0.082 μs |  0.072 μs |  0.92 |    9.2773 |   0.6104 |      152 KB |        0.96 |
| Query_ParametersSwitched      | 50          | Direct         | ?              |     52.31 μs |  0.178 μs |  0.166 μs |  0.59 |    4.4556 |   0.1831 |    72.81 KB |        0.46 |
|                               |             |                |                |              |           |           |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **50**          | **Direct**         | **SecurePassword** |     **89.92 μs** |  **0.083 μs** |  **0.074 μs** |  **1.00** |    **9.6436** |   **0.6104** |   **157.64 KB** |        **1.00** |
| Query_Normal                  | 50          | Direct         | SecurePassword |     52.33 μs |  0.067 μs |  0.063 μs |  0.58 |    4.4556 |   0.1831 |    73.06 KB |        0.46 |
| Expression_ParametersSwitched | 50          | Direct         | SecurePassword |     82.30 μs |  0.090 μs |  0.080 μs |  0.92 |    9.2773 |   0.6104 |    152.1 KB |        0.96 |
| Query_ParametersSwitched      | 50          | Direct         | SecurePassword |     52.35 μs |  0.098 μs |  0.092 μs |  0.58 |    4.4556 |   0.1831 |    72.89 KB |        0.46 |
|                               |             |                |                |              |           |           |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **100**         | **Direct**         | **?**              |    **162.75 μs** |  **0.089 μs** |  **0.079 μs** |  **1.00** |   **18.3105** |   **1.4648** |    **299.6 KB** |        **1.00** |
| Query_Normal                  | 100         | Direct         | ?              |     90.00 μs |  0.086 μs |  0.076 μs |  0.55 |    7.3242 |   0.3662 |   120.07 KB |        0.40 |
| Expression_ParametersSwitched | 100         | Direct         | ?              |    146.95 μs |  0.085 μs |  0.071 μs |  0.90 |   17.5781 |   1.4648 |   287.88 KB |        0.96 |
| Query_ParametersSwitched      | 100         | Direct         | ?              |     89.92 μs |  0.106 μs |  0.094 μs |  0.55 |    7.3242 |   0.3662 |   120.06 KB |        0.40 |
|                               |             |                |                |              |           |           |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **100**         | **Direct**         | **SecurePassword** |    **163.45 μs** |  **0.820 μs** |  **0.727 μs** |  **1.00** |   **18.3105** |   **1.4648** |   **299.19 KB** |        **1.00** |
| Query_Normal                  | 100         | Direct         | SecurePassword |     89.31 μs |  0.218 μs |  0.182 μs |  0.55 |    7.3242 |   0.3662 |   119.81 KB |        0.40 |
| Expression_ParametersSwitched | 100         | Direct         | SecurePassword |    146.99 μs |  0.242 μs |  0.227 μs |  0.90 |   17.5781 |   1.2207 |   287.85 KB |        0.96 |
| Query_ParametersSwitched      | 100         | Direct         | SecurePassword |     89.86 μs |  0.268 μs |  0.237 μs |  0.55 |    7.3242 |   0.3662 |   120.54 KB |        0.40 |
|                               |             |                |                |              |           |           |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **500**         | **Direct**         | **?**              |    **741.69 μs** |  **1.671 μs** |  **1.563 μs** |  **1.00** |   **86.9141** |  **15.6250** |  **1427.96 KB** |        **1.00** |
| Query_Normal                  | 500         | Direct         | ?              |    362.45 μs |  0.621 μs |  0.550 μs |  0.49 |   28.8086 |   4.3945 |   473.52 KB |        0.33 |
| Expression_ParametersSwitched | 500         | Direct         | ?              |    662.40 μs |  1.210 μs |  1.072 μs |  0.89 |   83.0078 |  14.6484 |  1367.94 KB |        0.96 |
| Query_ParametersSwitched      | 500         | Direct         | ?              |    362.82 μs |  0.260 μs |  0.231 μs |  0.49 |   28.8086 |   3.9063 |   473.08 KB |        0.33 |
|                               |             |                |                |              |           |           |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **500**         | **Direct**         | **SecurePassword** |    **740.34 μs** |  **2.133 μs** |  **1.995 μs** |  **1.00** |   **86.9141** |  **15.6250** |  **1427.62 KB** |        **1.00** |
| Query_Normal                  | 500         | Direct         | SecurePassword |    362.95 μs |  0.413 μs |  0.366 μs |  0.49 |   28.8086 |   3.9063 |   473.22 KB |        0.33 |
| Expression_ParametersSwitched | 500         | Direct         | SecurePassword |    663.41 μs |  0.598 μs |  0.530 μs |  0.90 |   83.0078 |  14.6484 |  1367.37 KB |        0.96 |
| Query_ParametersSwitched      | 500         | Direct         | SecurePassword |    363.93 μs |  0.355 μs |  0.332 μs |  0.49 |   28.8086 |   3.9063 |   473.83 KB |        0.33 |
|                               |             |                |                |              |           |           |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **1000**        | **Direct**         | **?**              |  **1,464.05 μs** |  **2.484 μs** |  **2.202 μs** |  **1.00** |  **173.8281** |  **42.9688** |  **2845.04 KB** |        **1.00** |
| Query_Normal                  | 1000        | Direct         | ?              |    697.15 μs |  0.644 μs |  0.571 μs |  0.48 |   54.6875 |  10.7422 |   901.63 KB |        0.32 |
| Expression_ParametersSwitched | 1000        | Direct         | ?              |  1,293.39 μs |  1.592 μs |  1.489 μs |  0.88 |  166.0156 |  29.2969 |   2721.5 KB |        0.96 |
| Query_ParametersSwitched      | 1000        | Direct         | ?              |    691.01 μs |  1.522 μs |  1.349 μs |  0.47 |   54.6875 |  10.7422 |   901.72 KB |        0.32 |
|                               |             |                |                |              |           |           |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **1000**        | **Direct**         | **SecurePassword** |  **1,455.30 μs** |  **3.379 μs** |  **3.161 μs** |  **1.00** |  **173.8281** |  **42.9688** |  **2846.26 KB** |        **1.00** |
| Query_Normal                  | 1000        | Direct         | SecurePassword |    693.32 μs |  1.828 μs |  1.620 μs |  0.48 |   54.6875 |  10.7422 |   900.97 KB |        0.32 |
| Expression_ParametersSwitched | 1000        | Direct         | SecurePassword |  1,294.19 μs |  2.629 μs |  2.459 μs |  0.89 |  166.0156 |  33.2031 |  2720.62 KB |        0.96 |
| Query_ParametersSwitched      | 1000        | Direct         | SecurePassword |    696.98 μs |  0.982 μs |  0.918 μs |  0.48 |   54.6875 |  10.7422 |   901.31 KB |        0.32 |
|                               |             |                |                |              |           |           |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **5000**        | **Direct**         | **?**              |  **7,681.31 μs** |  **7.898 μs** |  **6.595 μs** |  **1.00** |  **851.5625** | **296.8750** | **14131.73 KB** |        **1.00** |
| Query_Normal                  | 5000        | Direct         | ?              |  3,573.98 μs |  4.696 μs |  4.163 μs |  0.47 |  273.4375 | 109.3750 |  4527.89 KB |        0.32 |
| Expression_ParametersSwitched | 5000        | Direct         | ?              |  6,910.86 μs | 13.321 μs | 12.460 μs |  0.90 |  812.5000 | 359.3750 | 13507.88 KB |        0.96 |
| Query_ParametersSwitched      | 5000        | Direct         | ?              |  3,553.30 μs |  4.328 μs |  4.048 μs |  0.46 |  273.4375 | 105.4688 |  4526.65 KB |        0.32 |
|                               |             |                |                |              |           |           |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **5000**        | **Direct**         | **SecurePassword** |  **7,631.77 μs** | **10.179 μs** |  **8.500 μs** |  **1.00** |  **851.5625** | **320.3125** | **14130.19 KB** |        **1.00** |
| Query_Normal                  | 5000        | Direct         | SecurePassword |  3,542.87 μs |  4.248 μs |  3.317 μs |  0.46 |  273.4375 | 105.4688 |  4527.11 KB |        0.32 |
| Expression_ParametersSwitched | 5000        | Direct         | SecurePassword |  6,900.75 μs |  6.289 μs |  5.575 μs |  0.90 |  812.5000 | 359.3750 |  13510.4 KB |        0.96 |
| Query_ParametersSwitched      | 5000        | Direct         | SecurePassword |  3,570.27 μs |  5.013 μs |  4.444 μs |  0.47 |  273.4375 | 109.3750 |  4527.49 KB |        0.32 |
|                               |             |                |                |              |           |           |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **10000**       | **Direct**         | **?**              | **16,117.01 μs** | **18.773 μs** | **17.560 μs** |  **1.00** | **1687.5000** | **593.7500** | **28263.11 KB** |        **1.00** |
| Query_Normal                  | 10000       | Direct         | ?              |  7,263.64 μs | 33.280 μs | 31.130 μs |  0.45 |  546.8750 | 234.3750 |  9021.17 KB |        0.32 |
| Expression_ParametersSwitched | 10000       | Direct         | ?              | 14,382.61 μs | 48.754 μs | 45.604 μs |  0.89 | 1625.0000 | 515.6250 | 27026.03 KB |        0.96 |
| Query_ParametersSwitched      | 10000       | Direct         | ?              |  7,266.65 μs |  5.011 μs |  4.442 μs |  0.45 |  546.8750 | 234.3750 |  9019.94 KB |        0.32 |
|                               |             |                |                |              |           |           |       |           |          |             |             |
| **Expression_Normal_Baseline**    | **10000**       | **Direct**         | **SecurePassword** | **16,130.66 μs** | **21.527 μs** | **20.136 μs** |  **1.00** | **1687.5000** | **593.7500** | **28260.04 KB** |        **1.00** |
| Query_Normal                  | 10000       | Direct         | SecurePassword |  7,250.72 μs | 12.397 μs | 11.596 μs |  0.45 |  546.8750 | 234.3750 |  9020.38 KB |        0.32 |
| Expression_ParametersSwitched | 10000       | Direct         | SecurePassword | 14,474.24 μs | 16.151 μs | 14.317 μs |  0.90 | 1625.0000 | 546.8750 | 27028.94 KB |        0.96 |
| Query_ParametersSwitched      | 10000       | Direct         | SecurePassword |  7,246.53 μs | 22.027 μs | 20.604 μs |  0.45 |  546.8750 | 234.3750 |  9019.53 KB |        0.32 |
