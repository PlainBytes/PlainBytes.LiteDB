```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  InvocationCount=1  UnrollFactor=1  

```
| Method            | DatasetSize | ConnectionType | Password       | Mean       | Error      | StdDev     | Median     | Ratio | RatioSD | Gen0       | Gen1      | Gen2      | Allocated    | Alloc Ratio |
|------------------ |------------ |--------------- |--------------- |-----------:|-----------:|-----------:|-----------:|------:|--------:|-----------:|----------:|----------:|-------------:|------------:|
| **Insertion**         | **10**          | **Direct**         | **?**              |   **1.302 ms** |  **0.0254 ms** |  **0.0364 ms** |   **1.301 ms** |  **1.00** |    **0.04** |          **-** |         **-** |         **-** |      **97.1 KB** |        **1.00** |
| InsertionWithLoop | 10          | Direct         | ?              |   1.538 ms |  0.0300 ms |  0.0379 ms |   1.545 ms |  1.18 |    0.04 |          - |         - |         - |    542.89 KB |        5.59 |
| Upsertion         | 10          | Direct         | ?              |   1.289 ms |  0.0254 ms |  0.0282 ms |   1.295 ms |  0.99 |    0.03 |          - |         - |         - |    107.27 KB |        1.10 |
| UpsertionWithLoop | 10          | Direct         | ?              |   1.512 ms |  0.0298 ms |  0.0319 ms |   1.509 ms |  1.16 |    0.04 |          - |         - |         - |    557.96 KB |        5.75 |
|                   |             |                |                |            |            |            |            |       |         |            |           |           |              |             |
| **Insertion**         | **10**          | **Direct**         | **SecurePassword** |         **NA** |         **NA** |         **NA** |         **NA** |     **?** |       **?** |         **NA** |        **NA** |        **NA** |           **NA** |           **?** |
| InsertionWithLoop | 10          | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| Upsertion         | 10          | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| UpsertionWithLoop | 10          | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
|                   |             |                |                |            |            |            |            |       |         |            |           |           |              |             |
| **Insertion**         | **50**          | **Direct**         | **?**              |   **1.455 ms** |  **0.0271 ms** |  **0.0227 ms** |   **1.451 ms** |  **1.00** |    **0.02** |          **-** |         **-** |         **-** |    **334.64 KB** |        **1.00** |
| InsertionWithLoop | 50          | Direct         | ?              |   2.947 ms |  0.0670 ms |  0.1966 ms |   3.014 ms |  2.03 |    0.14 |          - |         - |         - |   1773.32 KB |        5.30 |
| Upsertion         | 50          | Direct         | ?              |   1.506 ms |  0.0294 ms |  0.0302 ms |   1.511 ms |  1.04 |    0.03 |          - |         - |         - |    405.31 KB |        1.21 |
| UpsertionWithLoop | 50          | Direct         | ?              |   3.028 ms |  0.0633 ms |  0.1856 ms |   3.103 ms |  2.08 |    0.13 |          - |         - |         - |   1901.24 KB |        5.68 |
|                   |             |                |                |            |            |            |            |       |         |            |           |           |              |             |
| **Insertion**         | **50**          | **Direct**         | **SecurePassword** |         **NA** |         **NA** |         **NA** |         **NA** |     **?** |       **?** |         **NA** |        **NA** |        **NA** |           **NA** |           **?** |
| InsertionWithLoop | 50          | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| Upsertion         | 50          | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| UpsertionWithLoop | 50          | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
|                   |             |                |                |            |            |            |            |       |         |            |           |           |              |             |
| **Insertion**         | **100**         | **Direct**         | **?**              |   **1.870 ms** |  **0.0560 ms** |  **0.1642 ms** |   **1.876 ms** |  **1.01** |    **0.12** |          **-** |         **-** |         **-** |    **694.16 KB** |        **1.00** |
| InsertionWithLoop | 100         | Direct         | ?              |   5.494 ms |  0.0999 ms |  0.1697 ms |   5.491 ms |  2.96 |    0.27 |          - |         - |         - |   6461.59 KB |        9.31 |
| Upsertion         | 100         | Direct         | ?              |   1.997 ms |  0.0634 ms |  0.1860 ms |   1.933 ms |  1.08 |    0.14 |          - |         - |         - |    811.98 KB |        1.17 |
| UpsertionWithLoop | 100         | Direct         | ?              |   5.637 ms |  0.1115 ms |  0.1327 ms |   5.641 ms |  3.04 |    0.27 |          - |         - |         - |   6615.02 KB |        9.53 |
|                   |             |                |                |            |            |            |            |       |         |            |           |           |              |             |
| **Insertion**         | **100**         | **Direct**         | **SecurePassword** |         **NA** |         **NA** |         **NA** |         **NA** |     **?** |       **?** |         **NA** |        **NA** |        **NA** |           **NA** |           **?** |
| InsertionWithLoop | 100         | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| Upsertion         | 100         | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| UpsertionWithLoop | 100         | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
|                   |             |                |                |            |            |            |            |       |         |            |           |           |              |             |
| **Insertion**         | **500**         | **Direct**         | **?**              |   **3.618 ms** |  **0.0682 ms** |  **0.0638 ms** |   **3.623 ms** |  **1.00** |    **0.02** |          **-** |         **-** |         **-** |   **3989.66 KB** |        **1.00** |
| InsertionWithLoop | 500         | Direct         | ?              |  27.242 ms |  0.9480 ms |  2.7953 ms |  28.584 ms |  7.53 |    0.78 |          - |         - |         - |  19989.84 KB |        5.01 |
| Upsertion         | 500         | Direct         | ?              |   4.358 ms |  0.0676 ms |  0.0599 ms |   4.342 ms |  1.20 |    0.03 |          - |         - |         - |   4926.16 KB |        1.23 |
| UpsertionWithLoop | 500         | Direct         | ?              |  27.866 ms |  0.8625 ms |  2.5431 ms |  29.682 ms |  7.70 |    0.71 |          - |         - |         - |  21155.35 KB |        5.30 |
|                   |             |                |                |            |            |            |            |       |         |            |           |           |              |             |
| **Insertion**         | **500**         | **Direct**         | **SecurePassword** |         **NA** |         **NA** |         **NA** |         **NA** |     **?** |       **?** |         **NA** |        **NA** |        **NA** |           **NA** |           **?** |
| InsertionWithLoop | 500         | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| Upsertion         | 500         | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| UpsertionWithLoop | 500         | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
|                   |             |                |                |            |            |            |            |       |         |            |           |           |              |             |
| **Insertion**         | **1000**        | **Direct**         | **?**              |   **6.294 ms** |  **0.1233 ms** |  **0.1211 ms** |   **6.316 ms** |  **1.00** |    **0.03** |          **-** |         **-** |         **-** |   **8511.05 KB** |        **1.00** |
| InsertionWithLoop | 1000        | Direct         | ?              |  60.067 ms |  1.2006 ms |  2.6605 ms |  60.166 ms |  9.55 |    0.46 |          - |         - |         - |   27072.1 KB |        3.18 |
| Upsertion         | 1000        | Direct         | ?              |   7.918 ms |  0.1557 ms |  0.2025 ms |   7.930 ms |  1.26 |    0.04 |          - |         - |         - |  11359.48 KB |        1.33 |
| UpsertionWithLoop | 1000        | Direct         | ?              |  62.310 ms |  1.2455 ms |  2.7599 ms |  62.616 ms |  9.90 |    0.47 |  2000.0000 | 1000.0000 | 1000.0000 |  30237.01 KB |        3.55 |
|                   |             |                |                |            |            |            |            |       |         |            |           |           |              |             |
| **Insertion**         | **1000**        | **Direct**         | **SecurePassword** |         **NA** |         **NA** |         **NA** |         **NA** |     **?** |       **?** |         **NA** |        **NA** |        **NA** |           **NA** |           **?** |
| InsertionWithLoop | 1000        | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| Upsertion         | 1000        | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| UpsertionWithLoop | 1000        | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
|                   |             |                |                |            |            |            |            |       |         |            |           |           |              |             |
| **Insertion**         | **5000**        | **Direct**         | **?**              |  **28.860 ms** |  **0.5403 ms** |  **0.5054 ms** |  **28.947 ms** |  **1.00** |    **0.02** |  **2000.0000** |         **-** |         **-** |  **45340.24 KB** |        **1.00** |
| InsertionWithLoop | 5000        | Direct         | ?              | 351.662 ms |  2.7587 ms |  2.4455 ms | 351.544 ms | 12.19 |    0.22 |  4000.0000 | 1000.0000 |         - |  92703.29 KB |        2.04 |
| Upsertion         | 5000        | Direct         | ?              |  40.274 ms |  0.7707 ms |  1.0804 ms |  40.244 ms |  1.40 |    0.04 |  3000.0000 |         - |         - |  59459.35 KB |        1.31 |
| UpsertionWithLoop | 5000        | Direct         | ?              | 371.908 ms |  5.3891 ms |  5.0410 ms | 372.617 ms | 12.89 |    0.28 |  6000.0000 | 1000.0000 |         - | 112730.67 KB |        2.49 |
|                   |             |                |                |            |            |            |            |       |         |            |           |           |              |             |
| **Insertion**         | **5000**        | **Direct**         | **SecurePassword** |         **NA** |         **NA** |         **NA** |         **NA** |     **?** |       **?** |         **NA** |        **NA** |        **NA** |           **NA** |           **?** |
| InsertionWithLoop | 5000        | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| Upsertion         | 5000        | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| UpsertionWithLoop | 5000        | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
|                   |             |                |                |            |            |            |            |       |         |            |           |           |              |             |
| **Insertion**         | **10000**       | **Direct**         | **?**              |  **56.650 ms** |  **0.7302 ms** |  **0.6098 ms** |  **56.638 ms** |  **1.00** |    **0.01** |  **5000.0000** |         **-** |         **-** |  **88574.13 KB** |        **1.00** |
| InsertionWithLoop | 10000       | Direct         | ?              | 776.103 ms | 15.0933 ms | 14.1183 ms | 777.105 ms | 13.70 |    0.28 | 10000.0000 | 1000.0000 |         - | 185102.23 KB |        2.09 |
| Upsertion         | 10000       | Direct         | ?              |  81.677 ms |  1.3998 ms |  1.3093 ms |  81.640 ms |  1.44 |    0.03 |  7000.0000 |         - |         - | 130136.33 KB |        1.47 |
| UpsertionWithLoop | 10000       | Direct         | ?              | 798.163 ms |  6.2884 ms |  5.5745 ms | 796.429 ms | 14.09 |    0.17 | 12000.0000 | 1000.0000 |         - | 219587.77 KB |        2.48 |
|                   |             |                |                |            |            |            |            |       |         |            |           |           |              |             |
| **Insertion**         | **10000**       | **Direct**         | **SecurePassword** |         **NA** |         **NA** |         **NA** |         **NA** |     **?** |       **?** |         **NA** |        **NA** |        **NA** |           **NA** |           **?** |
| InsertionWithLoop | 10000       | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| Upsertion         | 10000       | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |
| UpsertionWithLoop | 10000       | Direct         | SecurePassword |         NA |         NA |         NA |         NA |     ? |       ? |         NA |        NA |        NA |           NA |           ? |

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
