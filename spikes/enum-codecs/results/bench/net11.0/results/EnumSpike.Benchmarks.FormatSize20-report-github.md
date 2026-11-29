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
| Enum.ToString                            | 4.975 ns | 0.1236 ns | 0.0818 ns | 4.986 ns | 201,002,072.7 |  1.00 |    0.02 | 0.0018 |      24 B |        1.00 |
| &#39;Specialized codec Format&#39;               | 1.897 ns | 0.0198 ns | 0.0155 ns | 1.902 ns | 527,271,930.9 |  0.38 |    0.01 |      - |         - |        0.00 |
| &#39;Generic codec Format (static abstract)&#39; | 1.890 ns | 0.0359 ns | 0.0260 ns | 1.891 ns | 528,981,600.1 |  0.38 |    0.01 |      - |         - |        0.00 |
