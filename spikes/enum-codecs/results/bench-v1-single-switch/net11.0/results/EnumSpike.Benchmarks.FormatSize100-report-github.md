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
| Enum.ToString                            | 5.722 ns | 0.0706 ns | 0.0510 ns | 5.705 ns | 174,772,018.7 |  1.00 | 0.0018 |      24 B |        1.00 |
| &#39;Specialized codec Format&#39;               | 2.007 ns | 0.0397 ns | 0.0310 ns | 2.004 ns | 498,195,097.7 |  0.35 |      - |         - |        0.00 |
| &#39;Generic codec Format (static abstract)&#39; | 2.404 ns | 0.0343 ns | 0.0268 ns | 2.392 ns | 415,931,988.9 |  0.42 |      - |         - |        0.00 |
