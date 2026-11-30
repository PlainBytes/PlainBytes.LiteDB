```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method             | Mean        | Error     | StdDev    | Gen0   | Gen1   | Allocated |
|------------------- |------------:|----------:|----------:|-------:|-------:|----------:|
| ParseSimple        |   369.13 ns |  1.903 ns |  1.687 ns | 0.0601 |      - |    1008 B |
| ParseComplex       | 1,735.97 ns |  8.227 ns |  7.696 ns | 0.2327 | 0.0019 |    3896 B |
| EvaluateSimple     |    31.56 ns |  0.050 ns |  0.042 ns | 0.0052 |      - |      88 B |
| EvaluateComplex    |   166.66 ns |  2.578 ns |  2.411 ns | 0.0191 |      - |     320 B |
| EvaluateProjection |   249.34 ns |  0.987 ns |  0.923 ns | 0.0486 |      - |     816 B |
| ParseAndEvaluate   | 1,907.19 ns |  3.307 ns |  2.932 ns | 0.2518 |      - |    4216 B |
| LinqToExpression   | 7,114.03 ns | 27.057 ns | 25.309 ns | 0.7629 | 0.0076 |   12889 B |
