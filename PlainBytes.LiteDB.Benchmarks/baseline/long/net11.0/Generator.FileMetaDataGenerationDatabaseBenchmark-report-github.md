```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method                       | N     | Mean         | Error      | StdDev     | Gen0     | Gen1     | Gen2    | Allocated  |
|----------------------------- |------ |-------------:|-----------:|-----------:|---------:|---------:|--------:|-----------:|
| **DataGeneration**               | **10**    |     **2.211 μs** |  **0.0027 μs** |  **0.0025 μs** |   **0.2327** |        **-** |       **-** |    **3.82 KB** |
| DataWithExclusionsGeneration | 10    |     2.240 μs |  0.0060 μs |  0.0053 μs |   0.2327 |        - |       - |    3.82 KB |
| **DataGeneration**               | **50**    |     **9.660 μs** |  **0.0147 μs** |  **0.0130 μs** |   **1.0376** |   **0.0458** |       **-** |   **17.13 KB** |
| DataWithExclusionsGeneration | 50    |     9.849 μs |  0.0331 μs |  0.0310 μs |   1.0376 |   0.0458 |       - |   17.13 KB |
| **DataGeneration**               | **100**   |    **18.526 μs** |  **0.0389 μs** |  **0.0345 μs** |   **2.0752** |   **0.1831** |       **-** |   **34.06 KB** |
| DataWithExclusionsGeneration | 100   |    18.951 μs |  0.0364 μs |  0.0341 μs |   2.0752 |   0.1831 |       - |   34.06 KB |
| **DataGeneration**               | **500**   |    **90.650 μs** |  **0.1248 μs** |  **0.1168 μs** |  **10.1318** |   **2.6855** |       **-** |  **166.92 KB** |
| DataWithExclusionsGeneration | 500   |    92.562 μs |  0.1860 μs |  0.1739 μs |  10.1318 |   2.8076 |       - |  166.92 KB |
| **DataGeneration**               | **1000**  |   **182.113 μs** |  **0.2688 μs** |  **0.2514 μs** |  **20.2637** |   **7.5684** |       **-** |  **334.69 KB** |
| DataWithExclusionsGeneration | 1000  |   186.480 μs |  0.3509 μs |  0.3282 μs |  20.2637 |   7.5684 |       - |  334.69 KB |
| **DataGeneration**               | **5000**  |   **958.771 μs** |  **0.6800 μs** |  **0.6028 μs** | **104.4922** |  **52.7344** |       **-** |  **1720.9 KB** |
| DataWithExclusionsGeneration | 5000  |   979.684 μs |  2.2169 μs |  2.0737 μs | 103.5156 |  52.7344 |       - | 1720.94 KB |
| **DataGeneration**               | **10000** | **3,497.790 μs** | **30.0494 μs** | **28.1083 μs** | **265.6250** | **261.7188** | **66.4063** | **3439.34 KB** |
| DataWithExclusionsGeneration | 10000 | 3,521.126 μs | 36.6110 μs | 34.2460 μs | 265.6250 | 261.7188 | 66.4063 | 3439.37 KB |
