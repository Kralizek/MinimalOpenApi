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
| PostMultipart | adapter-specialized | 46.74 μs | 3.932 μs | 2.843 μs | 47.01 μs | 21,395.8 | 4.0625 | 0.3125 |  51.73 KB |
| PostMultipart | native              | 46.08 μs | 5.438 μs | 3.932 μs | 45.65 μs | 21,703.7 | 3.9251 | 0.3019 |  51.41 KB |
