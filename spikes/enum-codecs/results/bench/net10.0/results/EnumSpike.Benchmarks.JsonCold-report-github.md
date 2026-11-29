```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=net10.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                     | Mean     | Error     | StdDev    | Median   | Op/s      | Ratio | RatioSD | Gen0   | Gen1   | Allocated | Alloc Ratio |
|--------------------------- |---------:|----------:|----------:|---------:|----------:|------:|--------:|-------:|-------:|----------:|------------:|
| FirstRoundTrip_Baseline    | 1.230 μs | 0.0141 μs | 0.0110 μs | 1.232 μs | 812,839.2 |  1.00 |    0.01 | 0.0992 | 0.0076 |   1.35 KB |        1.00 |
| FirstRoundTrip_Generic     | 1.372 μs | 0.0895 μs | 0.0699 μs | 1.408 μs | 729,084.9 |  1.11 |    0.06 | 0.0988 | 0.0082 |   1.35 KB |        1.00 |
| FirstRoundTrip_Specialized | 1.377 μs | 0.0286 μs | 0.0207 μs | 1.378 μs | 726,123.6 |  1.12 |    0.02 | 0.1009 | 0.0092 |   1.35 KB |        1.00 |
