```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=net11.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                                   | Mean     | Error     | StdDev    | Median   | Op/s          | Ratio | Gen0   | Allocated | Alloc Ratio |
|----------------------------------------- |---------:|----------:|----------:|---------:|--------------:|------:|-------:|----------:|------------:|
| Enum.ToString                            | 5.882 ns | 0.0653 ns | 0.0472 ns | 5.883 ns | 170,002,792.5 |  1.00 | 0.0018 |      24 B |        1.00 |
| &#39;Specialized codec Format&#39;               | 2.057 ns | 0.0340 ns | 0.0265 ns | 2.066 ns | 486,112,803.1 |  0.35 |      - |         - |        0.00 |
| &#39;Generic codec Format (static abstract)&#39; | 2.010 ns | 0.0250 ns | 0.0196 ns | 2.018 ns | 497,601,229.8 |  0.34 |      - |         - |        0.00 |
