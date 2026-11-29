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
| Enum.ToString                            | 5.838 ns | 0.1104 ns | 0.0862 ns | 5.848 ns | 171,284,588.5 |  1.00 |    0.02 | 0.0018 |      24 B |        1.00 |
| &#39;Specialized codec Format&#39;               | 2.126 ns | 0.0382 ns | 0.0299 ns | 2.117 ns | 470,309,963.0 |  0.36 |    0.01 |      - |         - |        0.00 |
| &#39;Generic codec Format (static abstract)&#39; | 2.104 ns | 0.0263 ns | 0.0174 ns | 2.103 ns | 475,246,330.7 |  0.36 |    0.01 |      - |         - |        0.00 |
