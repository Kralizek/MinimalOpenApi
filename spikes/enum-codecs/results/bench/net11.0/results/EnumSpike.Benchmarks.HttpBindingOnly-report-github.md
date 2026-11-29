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
| InvokeEndpoint | adapter-generic     | 1.484 μs | 0.0206 μs | 0.0149 μs | 1.480 μs | 673,999.3 | 0.2804 |   3.66 KB |
| InvokeEndpoint | adapter-shim        | 1.552 μs | 0.0149 μs | 0.0116 μs | 1.552 μs | 644,474.3 | 0.2894 |   3.74 KB |
| InvokeEndpoint | adapter-specialized | 1.496 μs | 0.0251 μs | 0.0196 μs | 1.494 μs | 668,499.4 | 0.2797 |   3.66 KB |
| InvokeEndpoint | native              | 2.014 μs | 0.0259 μs | 0.0202 μs | 2.007 μs | 496,492.0 | 0.2709 |   3.54 KB |
| InvokeEndpoint | string              | 1.450 μs | 0.0174 μs | 0.0136 μs | 1.454 μs | 689,485.3 | 0.2804 |   3.63 KB |
