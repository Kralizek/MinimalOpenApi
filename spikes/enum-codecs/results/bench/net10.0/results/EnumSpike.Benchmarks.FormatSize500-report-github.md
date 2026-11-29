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
| Enum.ToString                            | 5.638 ns | 0.0739 ns | 0.0534 ns | 5.621 ns | 177,372,200.9 |  1.00 | 0.0018 |      24 B |        1.00 |
| &#39;Specialized codec Format&#39;               | 2.234 ns | 0.0196 ns | 0.0153 ns | 2.229 ns | 447,582,150.0 |  0.40 |      - |         - |        0.00 |
| &#39;Generic codec Format (static abstract)&#39; | 2.254 ns | 0.0352 ns | 0.0275 ns | 2.246 ns | 443,607,562.9 |  0.40 |      - |         - |        0.00 |
