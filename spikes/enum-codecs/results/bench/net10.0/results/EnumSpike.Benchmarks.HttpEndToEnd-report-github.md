```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=net10.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                | Strategy            | Mean     | Error     | StdDev    | Median   | Op/s     | Gen0   | Allocated |
|---------------------- |-------------------- |---------:|----------:|----------:|---------:|---------:|-------:|----------:|
| GetWithEnumParameters | adapter-generic     | 66.62 μs | 22.539 μs | 17.597 μs | 71.78 μs | 15,010.0 | 0.7353 |  13.17 KB |
| GetWithEnumParameters | adapter-shim        | 24.81 μs |  3.961 μs |  3.093 μs | 25.17 μs | 40,310.9 | 0.9470 |  13.21 KB |
| GetWithEnumParameters | adapter-specialized | 22.01 μs |  4.343 μs |  3.391 μs | 21.00 μs | 45,425.1 | 0.9921 |  13.16 KB |
| GetWithEnumParameters | native              | 15.56 μs |  1.991 μs |  1.317 μs | 15.51 μs | 64,266.9 | 1.0106 |  12.93 KB |
| GetWithEnumParameters | string              | 13.06 μs |  2.329 μs |  1.684 μs | 13.17 μs | 76,572.9 | 1.0218 |  13.04 KB |
