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
| Enum.ToString                            | 4.753 ns | 0.2008 ns | 0.1568 ns | 4.722 ns | 210,372,545.5 |  1.00 |    0.04 | 0.0018 |      24 B |        1.00 |
| &#39;Specialized codec Format&#39;               | 2.064 ns | 0.0247 ns | 0.0193 ns | 2.063 ns | 484,484,647.9 |  0.43 |    0.01 |      - |         - |        0.00 |
| &#39;Generic codec Format (static abstract)&#39; | 1.826 ns | 0.0166 ns | 0.0129 ns | 1.825 ns | 547,653,218.5 |  0.38 |    0.01 |      - |         - |        0.00 |
