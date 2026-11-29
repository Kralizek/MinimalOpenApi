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
| Enum.ToString                            | 5.699 ns | 0.0716 ns | 0.0474 ns | 5.689 ns | 175,458,104.9 |  1.00 | 0.0018 |      24 B |        1.00 |
| &#39;Specialized codec Format&#39;               | 2.223 ns | 0.0385 ns | 0.0278 ns | 2.225 ns | 449,932,449.2 |  0.39 |      - |         - |        0.00 |
| &#39;Generic codec Format (static abstract)&#39; | 2.240 ns | 0.0506 ns | 0.0395 ns | 2.252 ns | 446,445,059.0 |  0.39 |      - |         - |        0.00 |
