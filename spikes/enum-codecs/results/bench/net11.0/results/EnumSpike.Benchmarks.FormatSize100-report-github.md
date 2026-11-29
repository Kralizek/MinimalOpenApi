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
| Enum.ToString                            | 5.201 ns | 0.1032 ns | 0.0746 ns | 5.231 ns | 192,262,620.9 |  1.00 |    0.02 | 0.0018 |      24 B |        1.00 |
| &#39;Specialized codec Format&#39;               | 1.997 ns | 0.0450 ns | 0.0351 ns | 1.994 ns | 500,800,465.0 |  0.38 |    0.01 |      - |         - |        0.00 |
| &#39;Generic codec Format (static abstract)&#39; | 2.239 ns | 0.0162 ns | 0.0117 ns | 2.242 ns | 446,560,618.4 |  0.43 |    0.01 |      - |         - |        0.00 |
