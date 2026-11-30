```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  InvocationCount=1  UnrollFactor=1  

```
| Method            | DatasetSize | ConnectionType | Password       | Mean      | Error     | StdDev    | Ratio | RatioSD | Gen0      | Allocated   | Alloc Ratio |
|------------------ |------------ |--------------- |--------------- |----------:|----------:|----------:|------:|--------:|----------:|------------:|------------:|
| **InsertionNormal**   | **10**          | **Direct**         | **?**              |  **1.350 ms** | **0.0261 ms** | **0.0366 ms** |  **1.00** |    **0.04** |         **-** |   **103.98 KB** |        **1.00** |
| InsertionInMemory | 10          | Direct         | ?              |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **10**          | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |          **NA** |           **?** |
| InsertionInMemory | 10          | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **50**          | **Direct**         | **?**              |  **1.560 ms** | **0.0298 ms** | **0.0387 ms** |  **1.00** |    **0.03** |         **-** |   **342.29 KB** |        **1.00** |
| InsertionInMemory | 50          | Direct         | ?              |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **50**          | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |          **NA** |           **?** |
| InsertionInMemory | 50          | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **100**         | **Direct**         | **?**              |  **1.827 ms** | **0.0353 ms** | **0.0760 ms** |  **1.00** |    **0.06** |         **-** |      **708 KB** |        **1.00** |
| InsertionInMemory | 100         | Direct         | ?              |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **100**         | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |          **NA** |           **?** |
| InsertionInMemory | 100         | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **500**         | **Direct**         | **?**              |  **3.998 ms** | **0.0757 ms** | **0.1613 ms** |  **1.00** |    **0.06** |         **-** |  **3955.54 KB** |        **1.00** |
| InsertionInMemory | 500         | Direct         | ?              |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **500**         | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |          **NA** |           **?** |
| InsertionInMemory | 500         | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **1000**        | **Direct**         | **?**              |  **6.737 ms** | **0.1329 ms** | **0.1365 ms** |  **1.00** |    **0.03** |         **-** |  **8368.38 KB** |        **1.00** |
| InsertionInMemory | 1000        | Direct         | ?              |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **1000**        | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |          **NA** |           **?** |
| InsertionInMemory | 1000        | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **5000**        | **Direct**         | **?**              | **32.652 ms** | **0.5958 ms** | **1.2170 ms** |  **1.00** |    **0.05** | **2000.0000** |  **46506.5 KB** |        **1.00** |
| InsertionInMemory | 5000        | Direct         | ?              |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **5000**        | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |          **NA** |           **?** |
| InsertionInMemory | 5000        | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **10000**       | **Direct**         | **?**              | **64.524 ms** | **1.2530 ms** | **1.7970 ms** |  **1.00** |    **0.04** | **4000.0000** | **86131.16 KB** |        **1.00** |
| InsertionInMemory | 10000       | Direct         | ?              |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **10000**       | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |          **NA** |           **?** |
| InsertionInMemory | 10000       | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |

Benchmarks with issues:
  InsertionInMemoryBenchmark.InsertionInMemory: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=10, ConnectionType=Direct, Password=?]
  InsertionInMemoryBenchmark.InsertionNormal: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=10, ConnectionType=Direct, Password=SecurePassword]
  InsertionInMemoryBenchmark.InsertionInMemory: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=10, ConnectionType=Direct, Password=SecurePassword]
  InsertionInMemoryBenchmark.InsertionInMemory: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=50, ConnectionType=Direct, Password=?]
  InsertionInMemoryBenchmark.InsertionNormal: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=50, ConnectionType=Direct, Password=SecurePassword]
  InsertionInMemoryBenchmark.InsertionInMemory: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=50, ConnectionType=Direct, Password=SecurePassword]
  InsertionInMemoryBenchmark.InsertionInMemory: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=100, ConnectionType=Direct, Password=?]
  InsertionInMemoryBenchmark.InsertionNormal: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=100, ConnectionType=Direct, Password=SecurePassword]
  InsertionInMemoryBenchmark.InsertionInMemory: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=100, ConnectionType=Direct, Password=SecurePassword]
  InsertionInMemoryBenchmark.InsertionInMemory: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=500, ConnectionType=Direct, Password=?]
  InsertionInMemoryBenchmark.InsertionNormal: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=500, ConnectionType=Direct, Password=SecurePassword]
  InsertionInMemoryBenchmark.InsertionInMemory: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=500, ConnectionType=Direct, Password=SecurePassword]
  InsertionInMemoryBenchmark.InsertionInMemory: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=1000, ConnectionType=Direct, Password=?]
  InsertionInMemoryBenchmark.InsertionNormal: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=1000, ConnectionType=Direct, Password=SecurePassword]
  InsertionInMemoryBenchmark.InsertionInMemory: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=1000, ConnectionType=Direct, Password=SecurePassword]
  InsertionInMemoryBenchmark.InsertionInMemory: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=5000, ConnectionType=Direct, Password=?]
  InsertionInMemoryBenchmark.InsertionNormal: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=5000, ConnectionType=Direct, Password=SecurePassword]
  InsertionInMemoryBenchmark.InsertionInMemory: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=5000, ConnectionType=Direct, Password=SecurePassword]
  InsertionInMemoryBenchmark.InsertionInMemory: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=10000, ConnectionType=Direct, Password=?]
  InsertionInMemoryBenchmark.InsertionNormal: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=10000, ConnectionType=Direct, Password=SecurePassword]
  InsertionInMemoryBenchmark.InsertionInMemory: Job-VLPMSV(Toolchain=InProcessEmitToolchain, InvocationCount=1, UnrollFactor=1) [DatasetSize=10000, ConnectionType=Direct, Password=SecurePassword]
