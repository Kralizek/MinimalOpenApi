```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=net11.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method         | Strategy            | Mean     | Error     | StdDev    | Median   | Op/s      | Gen0   | Allocated |
|--------------- |-------------------- |---------:|----------:|----------:|---------:|----------:|-------:|----------:|
| InvokeEndpoint | adapter-generic     | 2.314 μs | 0.0202 μs | 0.0146 μs | 2.315 μs | 432,069.8 | 0.2808 |   3.66 KB |
| InvokeEndpoint | adapter-shim        | 2.369 μs | 0.0449 μs | 0.0325 μs | 2.377 μs | 422,176.1 | 0.2850 |   3.74 KB |
| InvokeEndpoint | adapter-specialized | 2.311 μs | 0.0547 μs | 0.0427 μs | 2.300 μs | 432,782.5 | 0.2863 |   3.66 KB |
| InvokeEndpoint | native              | 1.858 μs | 0.0463 μs | 0.0334 μs | 1.856 μs | 538,157.4 | 0.2751 |   3.54 KB |
| InvokeEndpoint | string              | 2.366 μs | 0.0164 μs | 0.0128 μs | 2.368 μs | 422,664.2 | 0.2821 |   3.63 KB |
