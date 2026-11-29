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
| Enum.ToString                            | 4.909 ns | 0.2067 ns | 0.1614 ns | 4.879 ns | 203,700,801.9 |  1.00 |    0.04 | 0.0018 |      24 B |        1.00 |
| &#39;Specialized codec Format&#39;               | 1.457 ns | 0.0273 ns | 0.0213 ns | 1.459 ns | 686,356,965.0 |  0.30 |    0.01 |      - |         - |        0.00 |
| &#39;Generic codec Format (static abstract)&#39; | 1.618 ns | 0.0248 ns | 0.0179 ns | 1.619 ns | 618,165,588.8 |  0.33 |    0.01 |      - |         - |        0.00 |
