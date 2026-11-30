```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  InvocationCount=1  UnrollFactor=1  

```
| Method                  | DatasetSize | ConnectionType | Password       | Mean      | Error     | StdDev    | Ratio | RatioSD | Gen0      | Allocated    | Alloc Ratio |
|------------------------ |------------ |--------------- |--------------- |----------:|----------:|----------:|------:|--------:|----------:|-------------:|------------:|
| **Insertion**               | **10**          | **Direct**         | **?**              |  **1.382 ms** | **0.0268 ms** | **0.0376 ms** |  **1.00** |    **0.04** |         **-** |    **121.44 KB** |        **1.00** |
| InsertionWithBsonIgnore | 10          | Direct         | ?              |  1.406 ms | 0.0269 ms | 0.0288 ms |  1.02 |    0.03 |         - |     115.3 KB |        0.95 |
|                         |             |                |                |           |           |           |       |         |           |              |             |
| **Insertion**               | **10**          | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |           **NA** |           **?** |
| InsertionWithBsonIgnore | 10          | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |           NA |           ? |
|                         |             |                |                |           |           |           |       |         |           |              |             |
| **Insertion**               | **50**          | **Direct**         | **?**              |  **1.596 ms** | **0.0310 ms** | **0.0535 ms** |  **1.00** |    **0.05** |         **-** |    **464.26 KB** |        **1.00** |
| InsertionWithBsonIgnore | 50          | Direct         | ?              |  1.582 ms | 0.0189 ms | 0.0167 ms |  0.99 |    0.03 |         - |    497.14 KB |        1.07 |
|                         |             |                |                |           |           |           |       |         |           |              |             |
| **Insertion**               | **50**          | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |           **NA** |           **?** |
| InsertionWithBsonIgnore | 50          | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |           NA |           ? |
|                         |             |                |                |           |           |           |       |         |           |              |             |
| **Insertion**               | **100**         | **Direct**         | **?**              |  **2.031 ms** | **0.0470 ms** | **0.1309 ms** |  **1.00** |    **0.09** |         **-** |    **961.18 KB** |        **1.00** |
| InsertionWithBsonIgnore | 100         | Direct         | ?              |  1.962 ms | 0.0387 ms | 0.0873 ms |  0.97 |    0.07 |         - |   1017.48 KB |        1.06 |
|                         |             |                |                |           |           |           |       |         |           |              |             |
| **Insertion**               | **100**         | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |           **NA** |           **?** |
| InsertionWithBsonIgnore | 100         | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |           NA |           ? |
|                         |             |                |                |           |           |           |       |         |           |              |             |
| **Insertion**               | **500**         | **Direct**         | **?**              |  **4.744 ms** | **0.0900 ms** | **0.2140 ms** |  **1.00** |    **0.06** |         **-** |   **5620.87 KB** |        **1.00** |
| InsertionWithBsonIgnore | 500         | Direct         | ?              |  4.723 ms | 0.0941 ms | 0.1190 ms |  1.00 |    0.05 |         - |   5511.62 KB |        0.98 |
|                         |             |                |                |           |           |           |       |         |           |              |             |
| **Insertion**               | **500**         | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |           **NA** |           **?** |
| InsertionWithBsonIgnore | 500         | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |           NA |           ? |
|                         |             |                |                |           |           |           |       |         |           |              |             |
| **Insertion**               | **1000**        | **Direct**         | **?**              |  **8.563 ms** | **0.1698 ms** | **0.3062 ms** |  **1.00** |    **0.05** |         **-** |   **12243.1 KB** |        **1.00** |
| InsertionWithBsonIgnore | 1000        | Direct         | ?              |  8.183 ms | 0.1539 ms | 0.1365 ms |  0.96 |    0.04 |         - |  11938.42 KB |        0.98 |
|                         |             |                |                |           |           |           |       |         |           |              |             |
| **Insertion**               | **1000**        | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |           **NA** |           **?** |
| InsertionWithBsonIgnore | 1000        | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |           NA |           ? |
|                         |             |                |                |           |           |           |       |         |           |              |             |
| **Insertion**               | **5000**        | **Direct**         | **?**              | **42.011 ms** | **0.7795 ms** | **1.3855 ms** |  **1.00** |    **0.05** | **3000.0000** |   **64117.2 KB** |        **1.00** |
| InsertionWithBsonIgnore | 5000        | Direct         | ?              | 41.307 ms | 0.8246 ms | 1.2342 ms |  0.98 |    0.04 | 3000.0000 |  64950.83 KB |        1.01 |
|                         |             |                |                |           |           |           |       |         |           |              |             |
| **Insertion**               | **5000**        | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |           **NA** |           **?** |
| InsertionWithBsonIgnore | 5000        | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |           NA |           ? |
|                         |             |                |                |           |           |           |       |         |           |              |             |
| **Insertion**               | **10000**       | **Direct**         | **?**              | **82.432 ms** | **1.4589 ms** | **1.9476 ms** |  **1.00** |    **0.03** | **7000.0000** | **135776.65 KB** |        **1.00** |
| InsertionWithBsonIgnore | 10000       | Direct         | ?              | 80.207 ms | 1.4106 ms | 1.1780 ms |  0.97 |    0.03 | 7000.0000 | 130494.52 KB |        0.96 |
|                         |             |                |                |           |           |           |       |         |           |              |             |
| **Insertion**               | **10000**       | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |           **NA** |           **?** |
| InsertionWithBsonIgnore | 10000       | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |           NA |           ? |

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
