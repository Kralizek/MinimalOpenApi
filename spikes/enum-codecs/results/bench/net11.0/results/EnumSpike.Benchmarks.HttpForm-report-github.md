```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=net11.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method        | Strategy            | Mean     | Error    | StdDev   | Median   | Op/s     | Gen0   | Gen1   | Allocated |
|-------------- |-------------------- |---------:|---------:|---------:|---------:|---------:|-------:|-------:|----------:|
| PostMultipart | adapter-specialized | 44.91 μs | 1.052 μs | 0.626 μs | 44.69 μs | 22,265.5 | 4.1274 | 0.2948 |  51.66 KB |
| PostMultipart | native              | 44.34 μs | 1.714 μs | 1.134 μs | 44.29 μs | 22,550.7 | 3.8507 | 0.2962 |  51.39 KB |
