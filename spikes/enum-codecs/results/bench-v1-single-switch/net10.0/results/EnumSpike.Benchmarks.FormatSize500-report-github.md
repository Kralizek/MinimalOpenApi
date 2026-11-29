```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=net10.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                                   | Mean     | Error     | StdDev    | Median   | Op/s          | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|----------------------------------------- |---------:|----------:|----------:|---------:|--------------:|------:|--------:|-------:|----------:|------------:|
| Enum.ToString                            | 4.765 ns | 0.1888 ns | 0.1249 ns | 4.708 ns | 209,864,168.3 |  1.00 |    0.03 | 0.0018 |      24 B |        1.00 |
| &#39;Specialized codec Format&#39;               | 1.974 ns | 0.0424 ns | 0.0331 ns | 1.970 ns | 506,677,530.9 |  0.41 |    0.01 |      - |         - |        0.00 |
| &#39;Generic codec Format (static abstract)&#39; | 1.962 ns | 0.0378 ns | 0.0295 ns | 1.953 ns | 509,774,124.2 |  0.41 |    0.01 |      - |         - |        0.00 |
