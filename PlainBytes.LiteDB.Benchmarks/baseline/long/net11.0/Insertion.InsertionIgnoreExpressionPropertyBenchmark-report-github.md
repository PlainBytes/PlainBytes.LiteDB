```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  InvocationCount=1  UnrollFactor=1  

```
| Method                  | DatasetSize | ConnectionType | Password       | Mean      | Error     | StdDev    | Median    | Ratio | RatioSD | Gen0      | Allocated    | Alloc Ratio |
|------------------------ |------------ |--------------- |--------------- |----------:|----------:|----------:|----------:|------:|--------:|----------:|-------------:|------------:|
| **Insertion**               | **10**          | **Direct**         | **?**              |  **1.348 ms** | **0.0264 ms** | **0.0324 ms** |  **1.356 ms** |  **1.00** |    **0.03** |         **-** |    **125.39 KB** |        **1.00** |
| InsertionWithBsonIgnore | 10          | Direct         | ?              |  1.371 ms | 0.0269 ms | 0.0350 ms |  1.377 ms |  1.02 |    0.04 |         - |    113.34 KB |        0.90 |
|                         |             |                |                |           |           |           |           |       |         |           |              |             |
| **Insertion**               | **10**          | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |           **NA** |           **?** |
| InsertionWithBsonIgnore | 10          | Direct         | SecurePassword |        NA |        NA |        NA |        NA |     ? |       ? |        NA |           NA |           ? |
|                         |             |                |                |           |           |           |           |       |         |           |              |             |
| **Insertion**               | **50**          | **Direct**         | **?**              |  **1.638 ms** | **0.0327 ms** | **0.0938 ms** |  **1.624 ms** |  **1.00** |    **0.08** |         **-** |     **475.8 KB** |        **1.00** |
| InsertionWithBsonIgnore | 50          | Direct         | ?              |  1.598 ms | 0.0336 ms | 0.0986 ms |  1.564 ms |  0.98 |    0.08 |         - |     440.4 KB |        0.93 |
|                         |             |                |                |           |           |           |           |       |         |           |              |             |
| **Insertion**               | **50**          | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |           **NA** |           **?** |
| InsertionWithBsonIgnore | 50          | Direct         | SecurePassword |        NA |        NA |        NA |        NA |     ? |       ? |        NA |           NA |           ? |
|                         |             |                |                |           |           |           |           |       |         |           |              |             |
| **Insertion**               | **100**         | **Direct**         | **?**              |  **1.952 ms** | **0.0707 ms** | **0.2062 ms** |  **1.896 ms** |  **1.01** |    **0.15** |         **-** |    **953.84 KB** |        **1.00** |
| InsertionWithBsonIgnore | 100         | Direct         | ?              |  1.796 ms | 0.0350 ms | 0.0502 ms |  1.782 ms |  0.93 |    0.10 |         - |    945.83 KB |        0.99 |
|                         |             |                |                |           |           |           |           |       |         |           |              |             |
| **Insertion**               | **100**         | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |           **NA** |           **?** |
| InsertionWithBsonIgnore | 100         | Direct         | SecurePassword |        NA |        NA |        NA |        NA |     ? |       ? |        NA |           NA |           ? |
|                         |             |                |                |           |           |           |           |       |         |           |              |             |
| **Insertion**               | **500**         | **Direct**         | **?**              |  **4.276 ms** | **0.0495 ms** | **0.0589 ms** |  **4.283 ms** |  **1.00** |    **0.02** |         **-** |   **5590.78 KB** |        **1.00** |
| InsertionWithBsonIgnore | 500         | Direct         | ?              |  4.262 ms | 0.0807 ms | 0.0929 ms |  4.257 ms |  1.00 |    0.03 |         - |    5823.3 KB |        1.04 |
|                         |             |                |                |           |           |           |           |       |         |           |              |             |
| **Insertion**               | **500**         | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |           **NA** |           **?** |
| InsertionWithBsonIgnore | 500         | Direct         | SecurePassword |        NA |        NA |        NA |        NA |     ? |       ? |        NA |           NA |           ? |
|                         |             |                |                |           |           |           |           |       |         |           |              |             |
| **Insertion**               | **1000**        | **Direct**         | **?**              |  **7.710 ms** | **0.1408 ms** | **0.1248 ms** |  **7.709 ms** |  **1.00** |    **0.02** |         **-** |  **12109.95 KB** |        **1.00** |
| InsertionWithBsonIgnore | 1000        | Direct         | ?              |  7.581 ms | 0.1459 ms | 0.1498 ms |  7.563 ms |  0.98 |    0.02 |         - |  11917.58 KB |        0.98 |
|                         |             |                |                |           |           |           |           |       |         |           |              |             |
| **Insertion**               | **1000**        | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |           **NA** |           **?** |
| InsertionWithBsonIgnore | 1000        | Direct         | SecurePassword |        NA |        NA |        NA |        NA |     ? |       ? |        NA |           NA |           ? |
|                         |             |                |                |           |           |           |           |       |         |           |              |             |
| **Insertion**               | **5000**        | **Direct**         | **?**              | **37.839 ms** | **0.7452 ms** | **1.2654 ms** | **37.580 ms** |  **1.00** |    **0.05** | **3000.0000** |  **64460.13 KB** |        **1.00** |
| InsertionWithBsonIgnore | 5000        | Direct         | ?              | 37.220 ms | 0.7166 ms | 1.0046 ms | 37.146 ms |  0.98 |    0.04 | 3000.0000 |  64212.62 KB |        1.00 |
|                         |             |                |                |           |           |           |           |       |         |           |              |             |
| **Insertion**               | **5000**        | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |           **NA** |           **?** |
| InsertionWithBsonIgnore | 5000        | Direct         | SecurePassword |        NA |        NA |        NA |        NA |     ? |       ? |        NA |           NA |           ? |
|                         |             |                |                |           |           |           |           |       |         |           |              |             |
| **Insertion**               | **10000**       | **Direct**         | **?**              | **74.781 ms** | **0.9740 ms** | **0.8634 ms** | **74.750 ms** |  **1.00** |    **0.02** | **7000.0000** | **140296.77 KB** |        **1.00** |
| InsertionWithBsonIgnore | 10000       | Direct         | ?              | 73.806 ms | 1.4467 ms | 1.9802 ms | 73.905 ms |  0.99 |    0.03 | 7000.0000 | 126550.87 KB |        0.90 |
|                         |             |                |                |           |           |           |           |       |         |           |              |             |
| **Insertion**               | **10000**       | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |           **NA** |           **?** |
| InsertionWithBsonIgnore | 10000       | Direct         | SecurePassword |        NA |        NA |        NA |        NA |     ? |       ? |        NA |           NA |           ? |

Benchmarks with issues:
  InsertionIgnoreExpressionPropertyBenchmark.Insertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=10, ConnectionType=Direct, Password=SecurePassword]
  InsertionIgnoreExpressionPropertyBenchmark.InsertionWithBsonIgnore: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=10, ConnectionType=Direct, Password=SecurePassword]
  InsertionIgnoreExpressionPropertyBenchmark.Insertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=50, ConnectionType=Direct, Password=SecurePassword]
  InsertionIgnoreExpressionPropertyBenchmark.InsertionWithBsonIgnore: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=50, ConnectionType=Direct, Password=SecurePassword]
  InsertionIgnoreExpressionPropertyBenchmark.Insertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=100, ConnectionType=Direct, Password=SecurePassword]
  InsertionIgnoreExpressionPropertyBenchmark.InsertionWithBsonIgnore: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=100, ConnectionType=Direct, Password=SecurePassword]
  InsertionIgnoreExpressionPropertyBenchmark.Insertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=500, ConnectionType=Direct, Password=SecurePassword]
  InsertionIgnoreExpressionPropertyBenchmark.InsertionWithBsonIgnore: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=500, ConnectionType=Direct, Password=SecurePassword]
  InsertionIgnoreExpressionPropertyBenchmark.Insertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=1000, ConnectionType=Direct, Password=SecurePassword]
  InsertionIgnoreExpressionPropertyBenchmark.InsertionWithBsonIgnore: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=1000, ConnectionType=Direct, Password=SecurePassword]
  InsertionIgnoreExpressionPropertyBenchmark.Insertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=5000, ConnectionType=Direct, Password=SecurePassword]
  InsertionIgnoreExpressionPropertyBenchmark.InsertionWithBsonIgnore: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=5000, ConnectionType=Direct, Password=SecurePassword]
  InsertionIgnoreExpressionPropertyBenchmark.Insertion: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=10000, ConnectionType=Direct, Password=SecurePassword]
  InsertionIgnoreExpressionPropertyBenchmark.InsertionWithBsonIgnore: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=10000, ConnectionType=Direct, Password=SecurePassword]
