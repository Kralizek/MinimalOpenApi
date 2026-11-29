```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=net11.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                     | Mean     | Error     | StdDev    | Median   | Op/s      | Ratio | RatioSD | Gen0   | Gen1   | Allocated | Alloc Ratio |
|--------------------------- |---------:|----------:|----------:|---------:|----------:|------:|--------:|-------:|-------:|----------:|------------:|
| FirstRoundTrip_Baseline    | 1.251 μs | 0.0188 μs | 0.0112 μs | 1.246 μs | 799,639.9 |  1.00 |    0.01 | 0.0897 | 0.0224 |   1.35 KB |        1.00 |
| FirstRoundTrip_Generic     | 1.219 μs | 0.0236 μs | 0.0171 μs | 1.213 μs | 820,187.9 |  0.98 |    0.02 | 0.0981 | 0.0082 |   1.36 KB |        1.00 |
| FirstRoundTrip_Specialized | 1.203 μs | 0.0221 μs | 0.0173 μs | 1.200 μs | 831,054.8 |  0.96 |    0.02 | 0.0966 | 0.0081 |   1.36 KB |        1.00 |
