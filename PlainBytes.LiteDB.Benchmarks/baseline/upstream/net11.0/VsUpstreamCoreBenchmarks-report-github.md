```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method                   | Categories               | Document | Mean          | Error        | StdDev       | Ratio | Gen0     | Gen1    | Gen2    | Allocated | Alloc Ratio |
|------------------------- |------------------------- |--------- |--------------:|-------------:|-------------:|------:|---------:|--------:|--------:|----------:|------------:|
| **Upstream_BsonDeserialize** | **BsonDeserialize,UPSTREAM** | **large**    | **309,587.00 ns** | **1,033.626 ns** |   **966.855 ns** |  **1.00** |  **52.2461** | **17.5781** |       **-** |  **880384 B** |        **1.00** |
| Current_BsonDeserialize  | BsonDeserialize,UPSTREAM | large    | 229,194.19 ns |   800.989 ns |   749.246 ns |  0.74 |  41.9922 | 16.6016 |       - |  705945 B |        0.80 |
|                          |                          |          |               |              |              |       |          |         |         |           |             |
| **Upstream_BsonDeserialize** | **BsonDeserialize,UPSTREAM** | **small**    |   **1,085.31 ns** |     **3.173 ns** |     **2.813 ns** |  **1.00** |   **0.1793** |       **-** |       **-** |    **3016 B** |        **1.00** |
| Current_BsonDeserialize  | BsonDeserialize,UPSTREAM | small    |     834.49 ns |     2.095 ns |     1.857 ns |  0.77 |   0.1488 |  0.0010 |       - |    2496 B |        0.83 |
|                          |                          |          |               |              |              |       |          |         |         |           |             |
| **Upstream_BsonSerialize**   | **BsonSerialize,UPSTREAM**   | **large**    | **373,572.58 ns** |   **351.585 ns** |   **328.873 ns** |  **1.00** |  **35.6445** | **35.6445** | **35.6445** |  **308809 B** |        **1.00** |
| Current_BsonSerialize    | BsonSerialize,UPSTREAM   | large    | 319,422.06 ns |   641.636 ns |   600.187 ns |  0.86 |  35.6445 | 35.6445 | 35.6445 |  219185 B |        0.71 |
|                          |                          |          |               |              |              |       |          |         |         |           |             |
| **Upstream_BsonSerialize**   | **BsonSerialize,UPSTREAM**   | **small**    |     **900.52 ns** |     **1.812 ns** |     **1.513 ns** |  **1.00** |   **0.0448** |       **-** |       **-** |     **760 B** |        **1.00** |
| Current_BsonSerialize    | BsonSerialize,UPSTREAM   | small    |     738.06 ns |     0.662 ns |     0.586 ns |  0.82 |   0.0324 |       - |       - |     544 B |        0.72 |
|                          |                          |          |               |              |              |       |          |         |         |           |             |
| **Upstream_ExprEvaluate**    | **ExprEvaluate,UPSTREAM**    | **large**    |      **35.46 ns** |     **0.100 ns** |     **0.078 ns** |  **1.00** |   **0.0110** |       **-** |       **-** |     **184 B** |        **1.00** |
| Current_ExprEvaluate     | ExprEvaluate,UPSTREAM    | large    |      34.75 ns |     0.109 ns |     0.096 ns |  0.98 |   0.0110 |       - |       - |     184 B |        1.00 |
|                          |                          |          |               |              |              |       |          |         |         |           |             |
| **Upstream_ExprEvaluate**    | **ExprEvaluate,UPSTREAM**    | **small**    |     **234.81 ns** |     **0.673 ns** |     **0.562 ns** |  **1.00** |   **0.0477** |       **-** |       **-** |     **800 B** |        **1.00** |
| Current_ExprEvaluate     | ExprEvaluate,UPSTREAM    | small    |     147.33 ns |     1.276 ns |     1.193 ns |  0.63 |   0.0191 |       - |       - |     320 B |        0.40 |
|                          |                          |          |               |              |              |       |          |         |         |           |             |
| **Upstream_ExprParse**       | **ExprParse,UPSTREAM**       | **large**    |  **12,431.34 ns** |    **27.822 ns** |    **24.663 ns** |  **1.00** |   **1.2817** |  **0.0305** |       **-** |   **21459 B** |        **1.00** |
| Current_ExprParse        | ExprParse,UPSTREAM       | large    |   1,639.38 ns |     5.538 ns |     5.180 ns |  0.13 |   0.2327 |  0.0019 |       - |    3896 B |        0.18 |
|                          |                          |          |               |              |              |       |          |         |         |           |             |
| **Upstream_ExprParse**       | **ExprParse,UPSTREAM**       | **small**    |  **12,410.33 ns** |    **37.173 ns** |    **34.772 ns** |  **1.00** |   **1.2817** |  **0.0305** |       **-** |   **21459 B** |        **1.00** |
| Current_ExprParse        | ExprParse,UPSTREAM       | small    |   1,632.21 ns |     6.278 ns |     5.872 ns |  0.13 |   0.2327 |  0.0019 |       - |    3896 B |        0.18 |
|                          |                          |          |               |              |              |       |          |         |         |           |             |
| **Upstream_ExprProjection**  | **ExprProjection,UPSTREAM**  | **large**    |     **161.07 ns** |     **0.552 ns** |     **0.516 ns** |  **1.00** |   **0.0362** |       **-** |       **-** |     **608 B** |        **1.00** |
| Current_ExprProjection   | ExprProjection,UPSTREAM  | large    |     157.62 ns |     0.350 ns |     0.328 ns |  0.98 |   0.0353 |       - |       - |     592 B |        0.97 |
|                          |                          |          |               |              |              |       |          |         |         |           |             |
| **Upstream_ExprProjection**  | **ExprProjection,UPSTREAM**  | **small**    |     **339.32 ns** |     **0.908 ns** |     **0.849 ns** |  **1.00** |   **0.0534** |       **-** |       **-** |     **896 B** |        **1.00** |
| Current_ExprProjection   | ExprProjection,UPSTREAM  | small    |     290.58 ns |     0.658 ns |     0.616 ns |  0.86 |   0.0486 |       - |       - |     816 B |        0.91 |
|                          |                          |          |               |              |              |       |          |         |         |           |             |
| **Upstream_JsonDeserialize** | **JsonDeserialize,UPSTREAM** | **large**    | **966,305.57 ns** | **3,772.215 ns** | **3,528.532 ns** |  **1.00** | **184.5703** | **75.1953** |       **-** | **3091517 B** |        **1.00** |
| Current_JsonDeserialize  | JsonDeserialize,UPSTREAM | large    | 935,697.27 ns | 3,186.028 ns | 2,980.213 ns |  0.97 | 180.6641 | 87.8906 |       - | 3033949 B |        0.98 |
|                          |                          |          |               |              |              |       |          |         |         |           |             |
| **Upstream_JsonDeserialize** | **JsonDeserialize,UPSTREAM** | **small**    |   **2,947.57 ns** |    **11.012 ns** |    **10.301 ns** |  **1.00** |   **0.6828** |  **0.0038** |       **-** |   **11440 B** |        **1.00** |
| Current_JsonDeserialize  | JsonDeserialize,UPSTREAM | small    |   2,914.77 ns |     9.249 ns |     8.651 ns |  0.99 |   0.6638 |  0.0038 |       - |   11152 B |        0.97 |
|                          |                          |          |               |              |              |       |          |         |         |           |             |
| **Upstream_JsonSerialize**   | **JsonSerialize,UPSTREAM**   | **large**    | **453,519.41 ns** | **3,302.910 ns** | **3,089.544 ns** |  **1.00** |  **90.8203** | **68.8477** | **59.0820** |  **789691 B** |        **1.00** |
| Current_JsonSerialize    | JsonSerialize,UPSTREAM   | large    | 322,828.85 ns | 5,460.723 ns | 5,107.964 ns |  0.71 |  83.0078 | 63.4766 | 55.6641 |  713672 B |        0.90 |
|                          |                          |          |               |              |              |       |          |         |         |           |             |
| **Upstream_JsonSerialize**   | **JsonSerialize,UPSTREAM**   | **small**    |   **1,284.02 ns** |     **1.023 ns** |     **0.957 ns** |  **1.00** |   **0.1869** |       **-** |       **-** |    **3144 B** |        **1.00** |
| Current_JsonSerialize    | JsonSerialize,UPSTREAM   | small    |     913.12 ns |     1.913 ns |     1.696 ns |  0.71 |   0.1659 |  0.0010 |       - |    2776 B |        0.88 |
|                          |                          |          |               |              |              |       |          |         |         |           |             |
| **Upstream_MapToDocument**   | **MapToDocument,UPSTREAM**   | **large**    |   **1,456.68 ns** |     **3.511 ns** |     **2.741 ns** |  **1.00** |   **0.1831** |       **-** |       **-** |    **3072 B** |        **1.00** |
| Current_MapToDocument    | MapToDocument,UPSTREAM   | large    |   1,420.22 ns |     2.056 ns |     1.823 ns |  0.97 |   0.1774 |       - |       - |    2976 B |        0.97 |
|                          |                          |          |               |              |              |       |          |         |         |           |             |
| **Upstream_MapToDocument**   | **MapToDocument,UPSTREAM**   | **small**    |   **1,468.76 ns** |     **6.533 ns** |     **6.111 ns** |  **1.00** |   **0.1831** |       **-** |       **-** |    **3072 B** |        **1.00** |
| Current_MapToDocument    | MapToDocument,UPSTREAM   | small    |   1,410.94 ns |     6.153 ns |     5.454 ns |  0.96 |   0.1774 |       - |       - |    2976 B |        0.97 |
|                          |                          |          |               |              |              |       |          |         |         |           |             |
| **Upstream_MapToObject**     | **MapToObject,UPSTREAM**     | **large**    |   **1,582.34 ns** |     **3.610 ns** |     **3.377 ns** |  **1.00** |   **0.0668** |       **-** |       **-** |    **1128 B** |        **1.00** |
| Current_MapToObject      | MapToObject,UPSTREAM     | large    |   1,321.38 ns |     3.483 ns |     3.258 ns |  0.84 |   0.0439 |       - |       - |     744 B |        0.66 |
|                          |                          |          |               |              |              |       |          |         |         |           |             |
| **Upstream_MapToObject**     | **MapToObject,UPSTREAM**     | **small**    |   **1,589.54 ns** |     **4.445 ns** |     **4.158 ns** |  **1.00** |   **0.0668** |       **-** |       **-** |    **1128 B** |        **1.00** |
| Current_MapToObject      | MapToObject,UPSTREAM     | small    |   1,294.76 ns |     6.806 ns |     6.366 ns |  0.81 |   0.0439 |       - |       - |     744 B |        0.66 |
