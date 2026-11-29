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
| Enum.ToString                            | 4.763 ns | 0.2239 ns | 0.1619 ns | 4.682 ns | 209,953,401.7 |  1.00 |    0.05 | 0.0017 |      24 B |        1.00 |
| &#39;Specialized codec Format&#39;               | 1.876 ns | 0.0086 ns | 0.0062 ns | 1.877 ns | 532,955,740.0 |  0.39 |    0.01 |      - |         - |        0.00 |
| &#39;Generic codec Format (static abstract)&#39; | 2.186 ns | 0.0250 ns | 0.0195 ns | 2.187 ns | 457,481,369.0 |  0.46 |    0.01 |      - |         - |        0.00 |
