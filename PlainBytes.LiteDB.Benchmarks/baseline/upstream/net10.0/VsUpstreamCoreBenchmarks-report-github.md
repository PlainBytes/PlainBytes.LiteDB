```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method                   | Categories               | Document | Mean          | Error        | StdDev       | Ratio | RatioSD | Gen0     | Gen1    | Gen2    | Allocated | Alloc Ratio |
|------------------------- |------------------------- |--------- |--------------:|-------------:|-------------:|------:|--------:|---------:|--------:|--------:|----------:|------------:|
| **Upstream_BsonDeserialize** | **BsonDeserialize,UPSTREAM** | **large**    | **328,654.69 ns** | **2,228.929 ns** | **2,084.942 ns** |  **1.00** |    **0.01** |  **52.2461** | **17.5781** |       **-** |  **880384 B** |        **1.00** |
| Current_BsonDeserialize  | BsonDeserialize,UPSTREAM | large    | 248,755.82 ns | 2,407.447 ns | 2,134.139 ns |  0.76 |    0.01 |  41.9922 | 16.6016 |       - |  705947 B |        0.80 |
|                          |                          |          |               |              |              |       |         |          |         |         |           |             |
| **Upstream_BsonDeserialize** | **BsonDeserialize,UPSTREAM** | **small**    |   **1,158.98 ns** |     **3.665 ns** |     **3.248 ns** |  **1.00** |    **0.00** |   **0.1793** |       **-** |       **-** |    **3016 B** |        **1.00** |
| Current_BsonDeserialize  | BsonDeserialize,UPSTREAM | small    |     904.16 ns |     4.428 ns |     3.926 ns |  0.78 |    0.00 |   0.1488 |  0.0010 |       - |    2496 B |        0.83 |
|                          |                          |          |               |              |              |       |         |          |         |         |           |             |
| **Upstream_BsonSerialize**   | **BsonSerialize,UPSTREAM**   | **large**    | **315,390.61 ns** | **2,242.933 ns** | **1,988.302 ns** |  **1.00** |    **0.01** |  **41.5039** | **30.7617** | **30.7617** |  **308784 B** |        **1.00** |
| Current_BsonSerialize    | BsonSerialize,UPSTREAM   | large    | 262,887.00 ns | 3,123.420 ns | 2,768.831 ns |  0.83 |    0.01 |  36.6211 | 30.7617 | 30.7617 |  219162 B |        0.71 |
|                          |                          |          |               |              |              |       |         |          |         |         |           |             |
| **Upstream_BsonSerialize**   | **BsonSerialize,UPSTREAM**   | **small**    |   **1,055.87 ns** |     **3.803 ns** |     **3.558 ns** |  **1.00** |    **0.00** |   **0.0439** |       **-** |       **-** |     **760 B** |        **1.00** |
| Current_BsonSerialize    | BsonSerialize,UPSTREAM   | small    |     787.82 ns |     4.477 ns |     4.188 ns |  0.75 |    0.00 |   0.0324 |       - |       - |     544 B |        0.72 |
|                          |                          |          |               |              |              |       |         |          |         |         |           |             |
| **Upstream_ExprEvaluate**    | **ExprEvaluate,UPSTREAM**    | **large**    |      **35.80 ns** |     **0.374 ns** |     **0.313 ns** |  **1.00** |    **0.01** |   **0.0110** |       **-** |       **-** |     **184 B** |        **1.00** |
| Current_ExprEvaluate     | ExprEvaluate,UPSTREAM    | large    |      35.08 ns |     0.060 ns |     0.050 ns |  0.98 |    0.01 |   0.0110 |       - |       - |     184 B |        1.00 |
|                          |                          |          |               |              |              |       |         |          |         |         |           |             |
| **Upstream_ExprEvaluate**    | **ExprEvaluate,UPSTREAM**    | **small**    |     **260.38 ns** |     **2.008 ns** |     **1.879 ns** |  **1.00** |    **0.01** |   **0.0477** |       **-** |       **-** |     **800 B** |        **1.00** |
| Current_ExprEvaluate     | ExprEvaluate,UPSTREAM    | small    |     156.64 ns |     0.742 ns |     0.694 ns |  0.60 |    0.00 |   0.0191 |       - |       - |     320 B |        0.40 |
|                          |                          |          |               |              |              |       |         |          |         |         |           |             |
| **Upstream_ExprParse**       | **ExprParse,UPSTREAM**       | **large**    |  **13,196.01 ns** |    **10.992 ns** |     **9.744 ns** |  **1.00** |    **0.00** |   **1.3123** |  **0.0305** |       **-** |   **22035 B** |        **1.00** |
| Current_ExprParse        | ExprParse,UPSTREAM       | large    |   1,725.19 ns |     3.191 ns |     2.665 ns |  0.13 |    0.00 |   0.2327 |  0.0019 |       - |    3896 B |        0.18 |
|                          |                          |          |               |              |              |       |         |          |         |         |           |             |
| **Upstream_ExprParse**       | **ExprParse,UPSTREAM**       | **small**    |  **13,114.21 ns** |    **29.819 ns** |    **27.893 ns** |  **1.00** |    **0.00** |   **1.3123** |  **0.0305** |       **-** |   **22035 B** |        **1.00** |
| Current_ExprParse        | ExprParse,UPSTREAM       | small    |   1,729.47 ns |     2.940 ns |     2.750 ns |  0.13 |    0.00 |   0.2327 |  0.0019 |       - |    3896 B |        0.18 |
|                          |                          |          |               |              |              |       |         |          |         |         |           |             |
| **Upstream_ExprProjection**  | **ExprProjection,UPSTREAM**  | **large**    |     **184.80 ns** |     **0.347 ns** |     **0.324 ns** |  **1.00** |    **0.00** |   **0.0362** |       **-** |       **-** |     **608 B** |        **1.00** |
| Current_ExprProjection   | ExprProjection,UPSTREAM  | large    |     182.52 ns |     1.376 ns |     1.287 ns |  0.99 |    0.01 |   0.0353 |       - |       - |     592 B |        0.97 |
|                          |                          |          |               |              |              |       |         |          |         |         |           |             |
| **Upstream_ExprProjection**  | **ExprProjection,UPSTREAM**  | **small**    |     **321.26 ns** |     **0.784 ns** |     **0.733 ns** |  **1.00** |    **0.00** |   **0.0534** |       **-** |       **-** |     **896 B** |        **1.00** |
| Current_ExprProjection   | ExprProjection,UPSTREAM  | small    |     276.90 ns |     0.862 ns |     0.764 ns |  0.86 |    0.00 |   0.0486 |       - |       - |     816 B |        0.91 |
|                          |                          |          |               |              |              |       |         |          |         |         |           |             |
| **Upstream_JsonDeserialize** | **JsonDeserialize,UPSTREAM** | **large**    | **995,734.44 ns** | **2,600.412 ns** | **2,030.231 ns** |  **1.00** |    **0.00** | **183.5938** | **74.2188** |       **-** | **3091522 B** |        **1.00** |
| Current_JsonDeserialize  | JsonDeserialize,UPSTREAM | large    | 956,950.22 ns | 1,697.406 ns | 1,504.706 ns |  0.96 |    0.00 | 180.6641 | 87.8906 |       - | 3033949 B |        0.98 |
|                          |                          |          |               |              |              |       |         |          |         |         |           |             |
| **Upstream_JsonDeserialize** | **JsonDeserialize,UPSTREAM** | **small**    |   **3,071.12 ns** |    **12.029 ns** |    **10.664 ns** |  **1.00** |    **0.00** |   **0.6828** |  **0.0038** |       **-** |   **11440 B** |        **1.00** |
| Current_JsonDeserialize  | JsonDeserialize,UPSTREAM | small    |   2,951.82 ns |    13.181 ns |    12.330 ns |  0.96 |    0.01 |   0.6638 |  0.0038 |       - |   11152 B |        0.97 |
|                          |                          |          |               |              |              |       |         |          |         |         |           |             |
| **Upstream_JsonSerialize**   | **JsonSerialize,UPSTREAM**   | **large**    | **464,514.12 ns** | **3,394.234 ns** | **3,174.968 ns** |  **1.00** |    **0.01** |  **90.8203** | **68.8477** | **59.0820** |  **789830 B** |        **1.00** |
| Current_JsonSerialize    | JsonSerialize,UPSTREAM   | large    | 325,778.06 ns | 6,395.487 ns | 7,365.053 ns |  0.70 |    0.02 |  83.4961 | 64.4531 | 56.1523 |  713655 B |        0.90 |
|                          |                          |          |               |              |              |       |         |          |         |         |           |             |
| **Upstream_JsonSerialize**   | **JsonSerialize,UPSTREAM**   | **small**    |   **1,438.73 ns** |    **13.438 ns** |    **11.913 ns** |  **1.00** |    **0.01** |   **0.1869** |       **-** |       **-** |    **3144 B** |        **1.00** |
| Current_JsonSerialize    | JsonSerialize,UPSTREAM   | small    |   1,007.24 ns |     6.946 ns |     6.498 ns |  0.70 |    0.01 |   0.1659 |       - |       - |    2776 B |        0.88 |
|                          |                          |          |               |              |              |       |         |          |         |         |           |             |
| **Upstream_MapToDocument**   | **MapToDocument,UPSTREAM**   | **large**    |   **1,645.94 ns** |    **19.724 ns** |    **20.255 ns** |  **1.00** |    **0.02** |   **0.1831** |       **-** |       **-** |    **3072 B** |        **1.00** |
| Current_MapToDocument    | MapToDocument,UPSTREAM   | large    |   1,435.06 ns |     9.329 ns |     8.726 ns |  0.87 |    0.01 |   0.1774 |       - |       - |    2976 B |        0.97 |
|                          |                          |          |               |              |              |       |         |          |         |         |           |             |
| **Upstream_MapToDocument**   | **MapToDocument,UPSTREAM**   | **small**    |   **1,665.36 ns** |    **13.706 ns** |    **12.821 ns** |  **1.00** |    **0.01** |   **0.1831** |       **-** |       **-** |    **3072 B** |        **1.00** |
| Current_MapToDocument    | MapToDocument,UPSTREAM   | small    |   1,433.82 ns |    11.746 ns |    10.988 ns |  0.86 |    0.01 |   0.1774 |       - |       - |    2976 B |        0.97 |
|                          |                          |          |               |              |              |       |         |          |         |         |           |             |
| **Upstream_MapToObject**     | **MapToObject,UPSTREAM**     | **large**    |   **1,606.16 ns** |    **10.024 ns** |     **9.377 ns** |  **1.00** |    **0.01** |   **0.0668** |       **-** |       **-** |    **1128 B** |        **1.00** |
| Current_MapToObject      | MapToObject,UPSTREAM     | large    |   1,210.64 ns |     7.965 ns |     7.450 ns |  0.75 |    0.01 |   0.0439 |       - |       - |     744 B |        0.66 |
|                          |                          |          |               |              |              |       |         |          |         |         |           |             |
| **Upstream_MapToObject**     | **MapToObject,UPSTREAM**     | **small**    |   **1,593.65 ns** |    **10.956 ns** |    **10.248 ns** |  **1.00** |    **0.01** |   **0.0668** |       **-** |       **-** |    **1128 B** |        **1.00** |
| Current_MapToObject      | MapToObject,UPSTREAM     | small    |   1,213.44 ns |     8.260 ns |     7.726 ns |  0.76 |    0.01 |   0.0439 |       - |       - |     744 B |        0.66 |
