```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  InvocationCount=1  UnrollFactor=1  

```
| Method            | DatasetSize | ConnectionType | Password       | Mean      | Error     | StdDev    | Ratio | RatioSD | Gen0      | Allocated   | Alloc Ratio |
|------------------ |------------ |--------------- |--------------- |----------:|----------:|----------:|------:|--------:|----------:|------------:|------------:|
| **InsertionNormal**   | **10**          | **Direct**         | **?**              |  **1.319 ms** | **0.0254 ms** | **0.0272 ms** |  **1.00** |    **0.03** |         **-** |   **114.77 KB** |        **1.00** |
| InsertionInMemory | 10          | Direct         | ?              |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **10**          | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |          **NA** |           **?** |
| InsertionInMemory | 10          | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **50**          | **Direct**         | **?**              |  **1.516 ms** | **0.0302 ms** | **0.0643 ms** |  **1.00** |    **0.06** |         **-** |   **320.84 KB** |        **1.00** |
| InsertionInMemory | 50          | Direct         | ?              |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **50**          | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |          **NA** |           **?** |
| InsertionInMemory | 50          | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **100**         | **Direct**         | **?**              |  **1.894 ms** | **0.0443 ms** | **0.1293 ms** |  **1.00** |    **0.10** |         **-** |   **697.47 KB** |        **1.00** |
| InsertionInMemory | 100         | Direct         | ?              |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **100**         | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |          **NA** |           **?** |
| InsertionInMemory | 100         | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **500**         | **Direct**         | **?**              |  **3.653 ms** | **0.0718 ms** | **0.0737 ms** |  **1.00** |    **0.03** |         **-** |  **3872.16 KB** |        **1.00** |
| InsertionInMemory | 500         | Direct         | ?              |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **500**         | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |          **NA** |           **?** |
| InsertionInMemory | 500         | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **1000**        | **Direct**         | **?**              |  **6.298 ms** | **0.1244 ms** | **0.1743 ms** |  **1.00** |    **0.04** |         **-** |  **8752.51 KB** |        **1.00** |
| InsertionInMemory | 1000        | Direct         | ?              |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **1000**        | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |          **NA** |           **?** |
| InsertionInMemory | 1000        | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **5000**        | **Direct**         | **?**              | **28.697 ms** | **0.5716 ms** | **0.8013 ms** |  **1.00** |    **0.04** | **2000.0000** | **47074.22 KB** |        **1.00** |
| InsertionInMemory | 5000        | Direct         | ?              |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **5000**        | **Direct**         | **SecurePassword** |        **NA** |        **NA** |        **NA** |     **?** |       **?** |        **NA** |          **NA** |           **?** |
| InsertionInMemory | 5000        | Direct         | SecurePassword |        NA |        NA |        NA |     ? |       ? |        NA |          NA |           ? |
|                   |             |                |                |           |           |           |       |         |           |             |             |
| **InsertionNormal**   | **10000**       | **Direct**         | **?**              | **56.483 ms** | **1.0500 ms** | **0.9308 ms** |  **1.00** |    **0.02** | **5000.0000** | **87771.52 KB** |        **1.00** |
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
