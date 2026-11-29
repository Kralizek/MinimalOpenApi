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
| Enum.ToString                            | 5.620 ns | 0.1023 ns | 0.0677 ns | 5.640 ns | 177,925,680.6 |  1.00 |    0.02 | 0.0018 |      24 B |        1.00 |
| &#39;Specialized codec Format&#39;               | 1.470 ns | 0.0173 ns | 0.0135 ns | 1.472 ns | 680,125,713.6 |  0.26 |    0.00 |      - |         - |        0.00 |
| &#39;Generic codec Format (static abstract)&#39; | 1.917 ns | 0.0585 ns | 0.0457 ns | 1.932 ns | 521,641,498.7 |  0.34 |    0.01 |      - |         - |        0.00 |
