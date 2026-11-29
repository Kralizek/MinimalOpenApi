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
| InvokeEndpoint | adapter-generic     | 1.603 μs | 0.0994 μs | 0.0719 μs | 1.576 μs | 623,891.6 | 0.2771 |   3.63 KB |
| InvokeEndpoint | adapter-shim        | 1.595 μs | 0.0197 μs | 0.0143 μs | 1.594 μs | 626,985.3 | 0.2848 |   3.71 KB |
| InvokeEndpoint | adapter-specialized | 1.579 μs | 0.0513 μs | 0.0371 μs | 1.565 μs | 633,351.2 | 0.2798 |   3.63 KB |
| InvokeEndpoint | native              | 2.011 μs | 0.0778 μs | 0.0563 μs | 2.003 μs | 497,294.0 | 0.2668 |   3.51 KB |
| InvokeEndpoint | string              | 1.542 μs | 0.0572 μs | 0.0414 μs | 1.539 μs | 648,498.2 | 0.2752 |   3.59 KB |
