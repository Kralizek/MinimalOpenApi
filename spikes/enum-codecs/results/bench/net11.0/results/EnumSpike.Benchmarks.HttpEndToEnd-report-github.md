```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=net11.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                | Strategy            | Mean     | Error     | StdDev    | Median   | Op/s     | Gen0   | Allocated |
|---------------------- |-------------------- |---------:|----------:|----------:|---------:|---------:|-------:|----------:|
| GetWithEnumParameters | adapter-generic     | 40.11 μs | 17.834 μs | 13.923 μs | 42.32 μs | 24,933.2 | 0.8562 |  13.32 KB |
| GetWithEnumParameters | adapter-shim        | 21.37 μs |  3.403 μs |  2.657 μs | 21.80 μs | 46,784.2 | 1.0292 |  13.47 KB |
| GetWithEnumParameters | adapter-specialized | 25.09 μs |  1.209 μs |  0.944 μs | 25.16 μs | 39,862.5 | 0.9940 |  13.41 KB |
| GetWithEnumParameters | native              | 18.14 μs |  5.475 μs |  4.274 μs | 19.18 μs | 55,121.3 | 0.9446 |  13.12 KB |
| GetWithEnumParameters | string              | 16.67 μs |  3.256 μs |  2.542 μs | 16.45 μs | 59,981.4 | 1.0348 |  13.17 KB |
