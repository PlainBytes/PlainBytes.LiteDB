```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  InvocationCount=1  UnrollFactor=1  

```
| Method            | DatasetSize | ConnectionType | Password       | Mean         | Error      | StdDev     | Median       | Ratio | RatioSD | Gen0       | Gen1      | Gen2      | Allocated    | Alloc Ratio |
|------------------ |------------ |--------------- |--------------- |-------------:|-----------:|-----------:|-------------:|------:|--------:|-----------:|----------:|----------:|-------------:|------------:|
| **Insertion**         | **10**          | **Direct**         | **?**              |     **1.352 ms** |  **0.0244 ms** |  **0.0342 ms** |     **1.358 ms** |  **1.00** |    **0.04** |          **-** |         **-** |         **-** |    **100.61 KB** |        **1.00** |
| InsertionWithLoop | 10          | Direct         | ?              |     1.791 ms |  0.0379 ms |  0.1081 ms |     1.763 ms |  1.33 |    0.09 |          - |         - |         - |    546.47 KB |        5.43 |
| Upsertion         | 10          | Direct         | ?              |     1.324 ms |  0.0250 ms |  0.0257 ms |     1.325 ms |  0.98 |    0.03 |          - |         - |         - |    104.48 KB |        1.04 |
| UpsertionWithLoop | 10          | Direct         | ?              |     1.803 ms |  0.0363 ms |  0.1035 ms |     1.772 ms |  1.33 |    0.08 |          - |         - |         - |    571.69 KB |        5.68 |
|                   |             |                |                |              |            |            |              |       |         |            |           |           |              |             |
| **Insertion**         | **10**          | **Direct**         | **SecurePassword** |           **NA** |         **NA** |         **NA** |           **NA** |     **?** |       **?** |         **NA** |        **NA** |        **NA** |           **NA** |           **?** |
| InsertionWithLoop | 10          | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| Upsertion         | 10          | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| UpsertionWithLoop | 10          | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
|                   |             |                |                |              |            |            |              |       |         |            |           |           |              |             |
| **Insertion**         | **50**          | **Direct**         | **?**              |     **1.575 ms** |  **0.0311 ms** |  **0.0740 ms** |     **1.564 ms** |  **1.00** |    **0.07** |          **-** |         **-** |         **-** |     **385.1 KB** |        **1.00** |
| InsertionWithLoop | 50          | Direct         | ?              |     4.051 ms |  0.1163 ms |  0.3375 ms |     3.905 ms |  2.58 |    0.24 |          - |         - |         - |   1785.61 KB |        4.64 |
| Upsertion         | 50          | Direct         | ?              |     1.605 ms |  0.0319 ms |  0.0558 ms |     1.602 ms |  1.02 |    0.06 |          - |         - |         - |    424.53 KB |        1.10 |
| UpsertionWithLoop | 50          | Direct         | ?              |     3.931 ms |  0.0715 ms |  0.1214 ms |     3.920 ms |  2.50 |    0.14 |          - |         - |         - |    1869.1 KB |        4.85 |
|                   |             |                |                |              |            |            |              |       |         |            |           |           |              |             |
| **Insertion**         | **50**          | **Direct**         | **SecurePassword** |           **NA** |         **NA** |         **NA** |           **NA** |     **?** |       **?** |         **NA** |        **NA** |        **NA** |           **NA** |           **?** |
| InsertionWithLoop | 50          | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| Upsertion         | 50          | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| UpsertionWithLoop | 50          | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
|                   |             |                |                |              |            |            |              |       |         |            |           |           |              |             |
| **Insertion**         | **100**         | **Direct**         | **?**              |     **1.857 ms** |  **0.0349 ms** |  **0.0906 ms** |     **1.841 ms** |  **1.00** |    **0.07** |          **-** |         **-** |         **-** |    **704.49 KB** |        **1.00** |
| InsertionWithLoop | 100         | Direct         | ?              |     7.968 ms |  0.2430 ms |  0.7051 ms |     7.847 ms |  4.30 |    0.43 |          - |         - |         - |   6445.15 KB |        9.15 |
| Upsertion         | 100         | Direct         | ?              |     1.914 ms |  0.0375 ms |  0.0537 ms |     1.911 ms |  1.03 |    0.06 |          - |         - |         - |    950.02 KB |        1.35 |
| UpsertionWithLoop | 100         | Direct         | ?              |     8.167 ms |  0.2943 ms |  0.8539 ms |     7.964 ms |  4.41 |    0.50 |          - |         - |         - |   6677.02 KB |        9.48 |
|                   |             |                |                |              |            |            |              |       |         |            |           |           |              |             |
| **Insertion**         | **100**         | **Direct**         | **SecurePassword** |           **NA** |         **NA** |         **NA** |           **NA** |     **?** |       **?** |         **NA** |        **NA** |        **NA** |           **NA** |           **?** |
| InsertionWithLoop | 100         | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| Upsertion         | 100         | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| UpsertionWithLoop | 100         | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
|                   |             |                |                |              |            |            |              |       |         |            |           |           |              |             |
| **Insertion**         | **500**         | **Direct**         | **?**              |     **3.965 ms** |  **0.0712 ms** |  **0.1129 ms** |     **3.960 ms** |  **1.00** |    **0.04** |          **-** |         **-** |         **-** |   **4057.07 KB** |        **1.00** |
| InsertionWithLoop | 500         | Direct         | ?              |    45.773 ms |  1.4906 ms |  4.3952 ms |    45.868 ms | 11.55 |    1.15 |          - |         - |         - |  19962.05 KB |        4.92 |
| Upsertion         | 500         | Direct         | ?              |     4.842 ms |  0.0963 ms |  0.1582 ms |     4.830 ms |  1.22 |    0.05 |          - |         - |         - |   5132.08 KB |        1.26 |
| UpsertionWithLoop | 500         | Direct         | ?              |    46.676 ms |  1.4636 ms |  4.3154 ms |    46.741 ms | 11.78 |    1.13 |          - |         - |         - |   21138.9 KB |        5.21 |
|                   |             |                |                |              |            |            |              |       |         |            |           |           |              |             |
| **Insertion**         | **500**         | **Direct**         | **SecurePassword** |           **NA** |         **NA** |         **NA** |           **NA** |     **?** |       **?** |         **NA** |        **NA** |        **NA** |           **NA** |           **?** |
| InsertionWithLoop | 500         | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| Upsertion         | 500         | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| UpsertionWithLoop | 500         | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
|                   |             |                |                |              |            |            |              |       |         |            |           |           |              |             |
| **Insertion**         | **1000**        | **Direct**         | **?**              |     **7.096 ms** |  **0.1389 ms** |  **0.2930 ms** |     **7.082 ms** |  **1.00** |    **0.06** |          **-** |         **-** |         **-** |    **8467.9 KB** |        **1.00** |
| InsertionWithLoop | 1000        | Direct         | ?              |    98.525 ms |  2.2931 ms |  6.7612 ms |    98.031 ms | 13.91 |    1.10 |          - |         - |         - |  27408.92 KB |        3.24 |
| Upsertion         | 1000        | Direct         | ?              |     8.722 ms |  0.1732 ms |  0.2942 ms |     8.707 ms |  1.23 |    0.06 |          - |         - |         - |  11978.37 KB |        1.41 |
| UpsertionWithLoop | 1000        | Direct         | ?              |   105.012 ms |  2.1002 ms |  5.9237 ms |   104.626 ms | 14.82 |    1.02 |  2000.0000 | 1000.0000 | 1000.0000 |  30382.14 KB |        3.59 |
|                   |             |                |                |              |            |            |              |       |         |            |           |           |              |             |
| **Insertion**         | **1000**        | **Direct**         | **SecurePassword** |           **NA** |         **NA** |         **NA** |           **NA** |     **?** |       **?** |         **NA** |        **NA** |        **NA** |           **NA** |           **?** |
| InsertionWithLoop | 1000        | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| Upsertion         | 1000        | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| UpsertionWithLoop | 1000        | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
|                   |             |                |                |              |            |            |              |       |         |            |           |           |              |             |
| **Insertion**         | **5000**        | **Direct**         | **?**              |    **33.083 ms** |  **0.6460 ms** |  **1.0247 ms** |    **32.886 ms** |  **1.00** |    **0.04** |  **2000.0000** |         **-** |         **-** |   **44672.8 KB** |        **1.00** |
| InsertionWithLoop | 5000        | Direct         | ?              |   588.979 ms | 11.6226 ms | 19.4188 ms |   589.272 ms | 17.82 |    0.79 |  4000.0000 | 1000.0000 |         - |  93255.09 KB |        2.09 |
| Upsertion         | 5000        | Direct         | ?              |    44.811 ms |  0.8865 ms |  1.9273 ms |    44.312 ms |  1.36 |    0.07 |  3000.0000 |         - |         - |   62439.7 KB |        1.40 |
| UpsertionWithLoop | 5000        | Direct         | ?              |   586.797 ms | 11.3678 ms | 15.1757 ms |   582.889 ms | 17.75 |    0.70 |  6000.0000 | 1000.0000 |         - | 111795.69 KB |        2.50 |
|                   |             |                |                |              |            |            |              |       |         |            |           |           |              |             |
| **Insertion**         | **5000**        | **Direct**         | **SecurePassword** |           **NA** |         **NA** |         **NA** |           **NA** |     **?** |       **?** |         **NA** |        **NA** |        **NA** |           **NA** |           **?** |
| InsertionWithLoop | 5000        | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| Upsertion         | 5000        | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| UpsertionWithLoop | 5000        | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
|                   |             |                |                |              |            |            |              |       |         |            |           |           |              |             |
| **Insertion**         | **10000**       | **Direct**         | **?**              |    **63.065 ms** |  **1.0352 ms** |  **0.9683 ms** |    **62.855 ms** |  **1.00** |    **0.02** |  **5000.0000** |         **-** |         **-** |  **88349.78 KB** |        **1.00** |
| InsertionWithLoop | 10000       | Direct         | ?              | 1,239.591 ms | 24.2501 ms | 23.8168 ms | 1,236.592 ms | 19.66 |    0.47 | 10000.0000 | 1000.0000 |         - | 182709.23 KB |        2.07 |
| Upsertion         | 10000       | Direct         | ?              |    90.168 ms |  1.7791 ms |  2.9724 ms |    89.685 ms |  1.43 |    0.05 |  7000.0000 |         - |         - | 124857.85 KB |        1.41 |
| UpsertionWithLoop | 10000       | Direct         | ?              | 1,278.757 ms | 25.2540 ms | 31.9382 ms | 1,277.895 ms | 20.28 |    0.58 | 12000.0000 | 1000.0000 |         - | 225132.68 KB |        2.55 |
|                   |             |                |                |              |            |            |              |       |         |            |           |           |              |             |
| **Insertion**         | **10000**       | **Direct**         | **SecurePassword** |           **NA** |         **NA** |         **NA** |           **NA** |     **?** |       **?** |         **NA** |        **NA** |        **NA** |           **NA** |           **?** |
| InsertionWithLoop | 10000       | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| Upsertion         | 10000       | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| UpsertionWithLoop | 10000       | Direct         | SecurePassword |           NA |         NA |         NA |           NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |

Benchmarks with issues:
  InsertionBasicBenchmark.Insertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=10, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.InsertionWithLoop: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=10, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.Upsertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=10, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.UpsertionWithLoop: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=10, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.Insertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=50, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.InsertionWithLoop: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=50, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.Upsertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=50, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.UpsertionWithLoop: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=50, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.Insertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=100, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.InsertionWithLoop: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=100, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.Upsertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=100, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.UpsertionWithLoop: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=100, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.Insertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=500, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.InsertionWithLoop: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=500, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.Upsertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=500, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.UpsertionWithLoop: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=500, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.Insertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=1000, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.InsertionWithLoop: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=1000, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.Upsertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=1000, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.UpsertionWithLoop: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=1000, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.Insertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=5000, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.InsertionWithLoop: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=5000, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.Upsertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=5000, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.UpsertionWithLoop: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=5000, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.Insertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=10000, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.InsertionWithLoop: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=10000, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.Upsertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=10000, ConnectionType=Direct, Password=SecurePassword]
  InsertionBasicBenchmark.UpsertionWithLoop: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=10000, ConnectionType=Direct, Password=SecurePassword]
