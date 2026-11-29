```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=net10.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                | Strategy            | Mean     | Error     | StdDev   | Median   | Op/s     | Gen0   | Allocated |
|---------------------- |-------------------- |---------:|----------:|---------:|---------:|---------:|-------:|----------:|
| GetWithEnumParameters | adapter-generic     | 35.06 μs | 11.489 μs | 8.970 μs | 33.84 μs | 28,521.0 | 0.7440 |  13.18 KB |
| GetWithEnumParameters | adapter-shim        | 20.43 μs |  0.680 μs | 0.531 μs | 20.20 μs | 48,955.6 | 1.0367 |  13.24 KB |
| GetWithEnumParameters | adapter-specialized | 20.92 μs |  1.285 μs | 0.929 μs | 20.61 μs | 47,812.4 | 1.0267 |  13.21 KB |
| GetWithEnumParameters | native              | 20.75 μs |  2.846 μs | 2.222 μs | 20.92 μs | 48,190.3 | 0.9989 |  12.97 KB |
| GetWithEnumParameters | string              | 20.82 μs |  1.231 μs | 0.961 μs | 21.15 μs | 48,035.0 | 1.0127 |  13.09 KB |
