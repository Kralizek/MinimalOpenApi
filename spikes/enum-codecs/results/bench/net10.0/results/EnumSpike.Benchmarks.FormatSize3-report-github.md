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
| Enum.ToString                            | 5.511 ns | 0.1536 ns | 0.1110 ns | 5.504 ns | 181,463,355.3 |  1.00 |    0.03 | 0.0018 |      24 B |        1.00 |
| &#39;Specialized codec Format&#39;               | 1.464 ns | 0.0099 ns | 0.0077 ns | 1.467 ns | 682,951,375.7 |  0.27 |    0.01 |      - |         - |        0.00 |
| &#39;Generic codec Format (static abstract)&#39; | 1.553 ns | 0.0083 ns | 0.0055 ns | 1.552 ns | 643,931,027.7 |  0.28 |    0.01 |      - |         - |        0.00 |
