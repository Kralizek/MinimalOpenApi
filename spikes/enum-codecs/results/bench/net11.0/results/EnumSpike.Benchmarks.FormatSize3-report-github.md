```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=net11.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                                   | Mean     | Error     | StdDev    | Median   | Op/s          | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|----------------------------------------- |---------:|----------:|----------:|---------:|--------------:|------:|--------:|-------:|----------:|------------:|
| Enum.ToString                            | 5.176 ns | 0.1819 ns | 0.1315 ns | 5.181 ns | 193,199,703.9 |  1.00 |    0.03 | 0.0018 |      24 B |        1.00 |
| &#39;Specialized codec Format&#39;               | 1.654 ns | 0.0209 ns | 0.0151 ns | 1.656 ns | 604,603,995.0 |  0.32 |    0.01 |      - |         - |        0.00 |
| &#39;Generic codec Format (static abstract)&#39; | 1.450 ns | 0.0253 ns | 0.0183 ns | 1.455 ns | 689,667,921.3 |  0.28 |    0.01 |      - |         - |        0.00 |
