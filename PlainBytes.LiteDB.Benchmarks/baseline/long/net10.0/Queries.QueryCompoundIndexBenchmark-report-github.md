```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method                     | DatasetSize | ConnectionType | Password       | Mean         | Error     | StdDev    | Ratio | RatioSD | Gen0      | Gen1     | Allocated   | Alloc Ratio |
|--------------------------- |------------ |--------------- |--------------- |-------------:|----------:|----------:|------:|--------:|----------:|---------:|------------:|------------:|
| **Query_SimpleIndex_Baseline** | **10**          | **Direct**         | **?**              |     **21.88 μs** |  **0.117 μs** |  **0.091 μs** |  **1.00** |    **0.01** |    **2.5024** |   **0.0916** |    **40.98 KB** |        **1.00** |
| Query_CompoundIndexVariant | 10          | Direct         | ?              |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **10**          | **Direct**         | **SecurePassword** |     **21.93 μs** |  **0.104 μs** |  **0.087 μs** |  **1.00** |    **0.01** |    **2.4719** |   **0.0610** |    **40.87 KB** |        **1.00** |
| Query_CompoundIndexVariant | 10          | Direct         | SecurePassword |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **50**          | **Direct**         | **?**              |     **63.17 μs** |  **0.315 μs** |  **0.280 μs** |  **1.00** |    **0.01** |    **7.6904** |   **0.3662** |   **126.09 KB** |        **1.00** |
| Query_CompoundIndexVariant | 50          | Direct         | ?              |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **50**          | **Direct**         | **SecurePassword** |     **63.04 μs** |  **0.607 μs** |  **0.507 μs** |  **1.00** |    **0.01** |    **7.6904** |   **0.3662** |   **125.75 KB** |        **1.00** |
| Query_CompoundIndexVariant | 50          | Direct         | SecurePassword |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **100**         | **Direct**         | **?**              |    **120.77 μs** |  **0.470 μs** |  **0.417 μs** |  **1.00** |    **0.00** |   **15.1367** |   **1.0986** |    **247.6 KB** |        **1.00** |
| Query_CompoundIndexVariant | 100         | Direct         | ?              |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **100**         | **Direct**         | **SecurePassword** |    **120.39 μs** |  **0.723 μs** |  **0.677 μs** |  **1.00** |    **0.01** |   **15.1367** |   **1.0986** |   **247.62 KB** |        **1.00** |
| Query_CompoundIndexVariant | 100         | Direct         | SecurePassword |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **500**         | **Direct**         | **?**              |    **545.05 μs** |  **2.104 μs** |  **1.968 μs** |  **1.00** |    **0.00** |   **71.2891** |  **11.7188** |   **1168.6 KB** |        **1.00** |
| Query_CompoundIndexVariant | 500         | Direct         | ?              |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **500**         | **Direct**         | **SecurePassword** |    **542.36 μs** |  **1.893 μs** |  **1.678 μs** |  **1.00** |    **0.00** |   **71.2891** |  **10.7422** |  **1169.18 KB** |        **1.00** |
| Query_CompoundIndexVariant | 500         | Direct         | SecurePassword |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **1000**        | **Direct**         | **?**              |  **1,079.61 μs** |  **9.133 μs** |  **8.543 μs** |  **1.00** |    **0.01** |  **140.6250** |  **29.2969** |  **2307.64 KB** |        **1.00** |
| Query_CompoundIndexVariant | 1000        | Direct         | ?              |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **1000**        | **Direct**         | **SecurePassword** |  **1,077.00 μs** |  **5.803 μs** |  **4.846 μs** |  **1.00** |    **0.01** |  **140.6250** |  **29.2969** |  **2307.39 KB** |        **1.00** |
| Query_CompoundIndexVariant | 1000        | Direct         | SecurePassword |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **5000**        | **Direct**         | **?**              |  **5,622.68 μs** | **45.817 μs** | **42.857 μs** |  **1.00** |    **0.01** |  **695.3125** | **289.0625** | **11617.72 KB** |        **1.00** |
| Query_CompoundIndexVariant | 5000        | Direct         | ?              |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **5000**        | **Direct**         | **SecurePassword** |  **5,584.30 μs** | **54.517 μs** | **45.524 μs** |  **1.00** |    **0.01** |  **695.3125** | **289.0625** |  **11615.3 KB** |        **1.00** |
| Query_CompoundIndexVariant | 5000        | Direct         | SecurePassword |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **10000**       | **Direct**         | **?**              | **11,487.56 μs** | **38.044 μs** | **35.587 μs** |  **1.00** |    **0.00** | **1390.6250** | **375.0000** | **23202.29 KB** |        **1.00** |
| Query_CompoundIndexVariant | 10000       | Direct         | ?              |           NA |        NA |        NA |     ? |       ? |        NA |       NA |          NA |           ? |
|                            |             |                |                |              |           |           |       |         |           |          |             |             |
| **Query_SimpleIndex_Baseline** | **10000**       | **Direct**         | **SecurePassword** | **11,535.62 μs** | **46.170 μs** | **40.928 μs** |  **1.00** |    **0.00** | **1390.6250** | **484.3750** | **23202.94 KB** |        **1.00** |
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
