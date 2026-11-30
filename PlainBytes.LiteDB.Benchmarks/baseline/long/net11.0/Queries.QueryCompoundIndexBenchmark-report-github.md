```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method                     | DatasetSize | ConnectionType | Password       | Mean         | Error     | StdDev    | Ratio | RatioSD | Gen0      | Gen1     | Allocated   | Alloc Ratio |
|--------------------------- |------------ |--------------- |--------------- |-------------:|----------:|----------:|------:|--------:|----------:|---------:|------------:|------------:|
| **Query_SimpleIndex_Baseline** | **10**          | **Direct**         | **?**              |     **19.90 μs** |  **0.033 μs** |  **0.031 μs** |  **1.00** |    **0.00** |    **2.4719** |   **0.0916** |     **40.7 KB** |        **1.00** |
| Query_CompoundIndexVariant | 10          | Direct         | ?              |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **10**          | **Direct**         | **SecurePassword** |     **19.83 μs** |  **0.048 μs** |  **0.045 μs** |  **1.00** |    **0.00** |    **2.4719** |   **0.0916** |    **40.73 KB** |        **1.00** |
| Query_CompoundIndexVariant | 10          | Direct         | SecurePassword |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **50**          | **Direct**         | **?**              |     **58.36 μs** |  **0.065 μs** |  **0.057 μs** |  **1.00** |    **0.00** |    **7.6904** |   **0.4272** |   **126.06 KB** |        **1.00** |
| Query_CompoundIndexVariant | 50          | Direct         | ?              |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **50**          | **Direct**         | **SecurePassword** |     **57.58 μs** |  **0.132 μs** |  **0.123 μs** |  **1.00** |    **0.00** |    **7.6904** |   **0.4272** |   **125.96 KB** |        **1.00** |
| Query_CompoundIndexVariant | 50          | Direct         | SecurePassword |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **100**         | **Direct**         | **?**              |    **111.26 μs** |  **0.122 μs** |  **0.108 μs** |  **1.00** |    **0.00** |   **15.1367** |   **1.0986** |   **247.62 KB** |        **1.00** |
| Query_CompoundIndexVariant | 100         | Direct         | ?              |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **100**         | **Direct**         | **SecurePassword** |    **111.70 μs** |  **0.376 μs** |  **0.333 μs** |  **1.00** |    **0.00** |   **15.0146** |   **1.0986** |   **247.05 KB** |        **1.00** |
| Query_CompoundIndexVariant | 100         | Direct         | SecurePassword |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **500**         | **Direct**         | **?**              |    **504.63 μs** |  **0.886 μs** |  **0.740 μs** |  **1.00** |    **0.00** |   **71.2891** |  **11.7188** |  **1167.95 KB** |        **1.00** |
| Query_CompoundIndexVariant | 500         | Direct         | ?              |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **500**         | **Direct**         | **SecurePassword** |    **507.14 μs** |  **1.005 μs** |  **0.891 μs** |  **1.00** |    **0.00** |   **71.2891** |  **11.7188** |   **1167.8 KB** |        **1.00** |
| Query_CompoundIndexVariant | 500         | Direct         | SecurePassword |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **1000**        | **Direct**         | **?**              |  **1,005.49 μs** |  **0.884 μs** |  **0.738 μs** |  **1.00** |    **0.00** |  **140.6250** |  **29.2969** |  **2306.95 KB** |        **1.00** |
| Query_CompoundIndexVariant | 1000        | Direct         | ?              |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **1000**        | **Direct**         | **SecurePassword** |  **1,003.41 μs** |  **1.441 μs** |  **1.277 μs** |  **1.00** |    **0.00** |  **140.6250** |  **29.2969** |  **2308.09 KB** |        **1.00** |
| Query_CompoundIndexVariant | 1000        | Direct         | SecurePassword |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **5000**        | **Direct**         | **?**              |  **5,256.35 μs** | **10.386 μs** |  **9.715 μs** |  **1.00** |    **0.00** |  **695.3125** | **289.0625** | **11617.42 KB** |        **1.00** |
| Query_CompoundIndexVariant | 5000        | Direct         | ?              |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **5000**        | **Direct**         | **SecurePassword** |  **5,238.07 μs** | **13.601 μs** | **12.723 μs** |  **1.00** |    **0.00** |  **703.1250** | **296.8750** | **11618.87 KB** |        **1.00** |
| Query_CompoundIndexVariant | 5000        | Direct         | SecurePassword |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **10000**       | **Direct**         | **?**              | **10,877.94 μs** | **20.870 μs** | **18.501 μs** |  **1.00** |    **0.00** | **1390.6250** | **375.0000** | **23199.44 KB** |        **1.00** |
| Query_CompoundIndexVariant | 10000       | Direct         | ?              |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **10000**       | **Direct**         | **SecurePassword** | **10,867.10 μs** | **36.224 μs** | **32.112 μs** |  **1.00** |    **0.00** | **1390.6250** | **375.0000** | **23199.92 KB** |        **1.00** |
| Query_CompoundIndexVariant | 10000       | Direct         | SecurePassword |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |

Benchmarks with issues:
  QueryCompoundIndexBenchmark.Query_CompoundIndexVariant: Job-JWQWGO(Toolchain=InProcessEmitToolchain) [DatasetSize=10, ConnectionType=Direct, Password=?]
  QueryCompoundIndexBenchmark.Query_CompoundIndexVariant: Job-JWQWGO(Toolchain=InProcessEmitToolchain) [DatasetSize=10, ConnectionType=Direct, Password=SecurePassword]
  QueryCompoundIndexBenchmark.Query_CompoundIndexVariant: Job-JWQWGO(Toolchain=InProcessEmitToolchain) [DatasetSize=50, ConnectionType=Direct, Password=?]
  QueryCompoundIndexBenchmark.Query_CompoundIndexVariant: Job-JWQWGO(Toolchain=InProcessEmitToolchain) [DatasetSize=50, ConnectionType=Direct, Password=SecurePassword]
  QueryCompoundIndexBenchmark.Query_CompoundIndexVariant: Job-JWQWGO(Toolchain=InProcessEmitToolchain) [DatasetSize=100, ConnectionType=Direct, Password=?]
  QueryCompoundIndexBenchmark.Query_CompoundIndexVariant: Job-JWQWGO(Toolchain=InProcessEmitToolchain) [DatasetSize=100, ConnectionType=Direct, Password=SecurePassword]
  QueryCompoundIndexBenchmark.Query_CompoundIndexVariant: Job-JWQWGO(Toolchain=InProcessEmitToolchain) [DatasetSize=500, ConnectionType=Direct, Password=?]
  QueryCompoundIndexBenchmark.Query_CompoundIndexVariant: Job-JWQWGO(Toolchain=InProcessEmitToolchain) [DatasetSize=500, ConnectionType=Direct, Password=SecurePassword]
  QueryCompoundIndexBenchmark.Query_CompoundIndexVariant: Job-JWQWGO(Toolchain=InProcessEmitToolchain) [DatasetSize=1000, ConnectionType=Direct, Password=?]
  QueryCompoundIndexBenchmark.Query_CompoundIndexVariant: Job-JWQWGO(Toolchain=InProcessEmitToolchain) [DatasetSize=1000, ConnectionType=Direct, Password=SecurePassword]
  QueryCompoundIndexBenchmark.Query_CompoundIndexVariant: Job-JWQWGO(Toolchain=InProcessEmitToolchain) [DatasetSize=5000, ConnectionType=Direct, Password=?]
  QueryCompoundIndexBenchmark.Query_CompoundIndexVariant: Job-JWQWGO(Toolchain=InProcessEmitToolchain) [DatasetSize=5000, ConnectionType=Direct, Password=SecurePassword]
  QueryCompoundIndexBenchmark.Query_CompoundIndexVariant: Job-JWQWGO(Toolchain=InProcessEmitToolchain) [DatasetSize=10000, ConnectionType=Direct, Password=?]
  QueryCompoundIndexBenchmark.Query_CompoundIndexVariant: Job-JWQWGO(Toolchain=InProcessEmitToolchain) [DatasetSize=10000, ConnectionType=Direct, Password=SecurePassword]
