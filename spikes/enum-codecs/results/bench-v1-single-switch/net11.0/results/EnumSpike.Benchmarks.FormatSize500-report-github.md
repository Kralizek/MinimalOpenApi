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
| Enum.ToString                            | 5.662 ns | 0.3421 ns | 0.2474 ns | 5.778 ns | 176,620,839.7 |  1.00 |    0.06 | 0.0018 |      24 B |        1.00 |
| &#39;Specialized codec Format&#39;               | 2.485 ns | 0.0577 ns | 0.0450 ns | 2.495 ns | 402,372,411.9 |  0.44 |    0.02 |      - |         - |        0.00 |
| &#39;Generic codec Format (static abstract)&#39; | 2.278 ns | 0.0531 ns | 0.0415 ns | 2.279 ns | 438,916,455.0 |  0.40 |    0.02 |      - |         - |        0.00 |
