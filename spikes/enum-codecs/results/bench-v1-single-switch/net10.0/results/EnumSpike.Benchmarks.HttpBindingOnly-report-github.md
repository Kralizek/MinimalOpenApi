```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=net10.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method         | Strategy            | Mean     | Error     | StdDev    | Median   | Op/s      | Gen0   | Allocated |
|--------------- |-------------------- |---------:|----------:|----------:|---------:|----------:|-------:|----------:|
| InvokeEndpoint | adapter-generic     | 2.252 μs | 0.0398 μs | 0.0311 μs | 2.259 μs | 444,061.9 | 0.2772 |   3.63 KB |
| InvokeEndpoint | adapter-shim        | 2.423 μs | 0.0730 μs | 0.0570 μs | 2.429 μs | 412,714.9 | 0.2810 |   3.71 KB |
| InvokeEndpoint | adapter-specialized | 2.280 μs | 0.0529 μs | 0.0413 μs | 2.273 μs | 438,595.9 | 0.2735 |   3.63 KB |
| InvokeEndpoint | native              | 1.921 μs | 0.0493 μs | 0.0385 μs | 1.911 μs | 520,516.4 | 0.2639 |   3.51 KB |
| InvokeEndpoint | string              | 2.273 μs | 0.0762 μs | 0.0595 μs | 2.259 μs | 439,906.4 | 0.2681 |   3.59 KB |
