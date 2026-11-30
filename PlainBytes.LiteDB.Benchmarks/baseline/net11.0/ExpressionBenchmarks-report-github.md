```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD Ryzen 9 5900X 1.73GHz, 1 CPU, 24 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  

```
| Method             | Mean        | Error     | StdDev    | Gen0   | Gen1   | Allocated |
|------------------- |------------:|----------:|----------:|-------:|-------:|----------:|
| ParseSimple        |   339.58 ns |  0.815 ns |  0.681 ns | 0.0601 |      - |    1008 B |
| ParseComplex       | 1,587.30 ns |  3.987 ns |  3.329 ns | 0.2327 | 0.0019 |    3896 B |
| EvaluateSimple     |    29.93 ns |  0.109 ns |  0.097 ns | 0.0052 |      - |      88 B |
| EvaluateComplex    |   151.55 ns |  0.405 ns |  0.359 ns | 0.0191 |      - |     320 B |
| EvaluateProjection |   242.55 ns |  1.315 ns |  1.098 ns | 0.0486 |      - |     816 B |
| ParseAndEvaluate   | 1,767.96 ns |  2.005 ns |  1.777 ns | 0.2518 | 0.0019 |    4216 B |
| LinqToExpression   | 6,807.84 ns | 16.869 ns | 14.954 ns | 0.7706 | 0.0076 |   13009 B |
