```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=net10.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                                   | Mean     | Error     | StdDev    | Median   | Op/s          | Ratio | Gen0   | Allocated | Alloc Ratio |
|----------------------------------------- |---------:|----------:|----------:|---------:|--------------:|------:|-------:|----------:|------------:|
| Enum.ToString                            | 5.603 ns | 0.0734 ns | 0.0573 ns | 5.599 ns | 178,487,345.0 |  1.00 | 0.0018 |      24 B |        1.00 |
| &#39;Specialized codec Format&#39;               | 1.911 ns | 0.0285 ns | 0.0188 ns | 1.919 ns | 523,323,385.9 |  0.34 |      - |         - |        0.00 |
| &#39;Generic codec Format (static abstract)&#39; | 2.154 ns | 0.0264 ns | 0.0191 ns | 2.156 ns | 464,277,212.3 |  0.38 |      - |         - |        0.00 |
