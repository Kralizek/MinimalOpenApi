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
| PostMultipart | adapter-specialized | 32.77 μs | 0.740 μs | 0.490 μs | 32.73 μs | 30,518.2 | 3.9063 | 0.2170 |  51.28 KB |
| PostMultipart | native              | 33.76 μs | 0.990 μs | 0.773 μs | 33.49 μs | 29,622.8 | 3.8357 | 0.2256 |     51 KB |
