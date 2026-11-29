```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=net10.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method        | Strategy            | Mean     | Error    | StdDev   | Median   | Op/s     | Gen0   | Gen1   | Allocated |
|-------------- |-------------------- |---------:|---------:|---------:|---------:|---------:|-------:|-------:|----------:|
| PostMultipart | adapter-specialized | 44.68 μs | 5.401 μs | 4.217 μs | 45.43 μs | 22,380.4 | 4.0323 | 0.2880 |  51.28 KB |
| PostMultipart | native              | 45.37 μs | 6.303 μs | 4.921 μs | 45.89 μs | 22,042.3 | 3.9238 | 0.2803 |     51 KB |
