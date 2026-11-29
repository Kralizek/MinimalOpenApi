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
| FirstRoundTrip_Baseline    | 1.138 μs | 0.0171 μs | 0.0134 μs | 1.138 μs | 878,536.8 |  1.00 |    0.02 | 0.1029 | 0.0074 |   1.36 KB |        1.00 |
| FirstRoundTrip_Generic     | 1.910 μs | 0.0268 μs | 0.0209 μs | 1.905 μs | 523,606.3 |  1.68 |    0.03 | 0.1011 | 0.0126 |   1.36 KB |        1.00 |
| FirstRoundTrip_Specialized | 1.884 μs | 0.0409 μs | 0.0320 μs | 1.886 μs | 530,919.6 |  1.65 |    0.03 | 0.1007 | 0.0126 |   1.35 KB |        1.00 |
