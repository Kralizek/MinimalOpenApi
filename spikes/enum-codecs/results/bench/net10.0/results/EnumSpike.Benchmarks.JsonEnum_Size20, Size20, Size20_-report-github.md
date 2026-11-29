```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=net10.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                             | Mean        | Error     | StdDev    | Median      | Op/s         | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|----------------------------------- |------------:|----------:|----------:|------------:|-------------:|------:|--------:|-------:|----------:|------------:|
| Read_Baseline                      |    59.04 ns |  0.461 ns |  0.360 ns |    58.97 ns | 16,937,027.3 |  1.00 |    0.01 | 0.0035 |      48 B |        1.00 |
| Read_Generic                       |    52.74 ns |  0.349 ns |  0.272 ns |    52.72 ns | 18,960,282.8 |  0.89 |    0.01 | 0.0035 |      48 B |        1.00 |
| Read_Specialized                   |    52.05 ns |  0.759 ns |  0.593 ns |    52.21 ns | 19,212,506.9 |  0.88 |    0.01 | 0.0034 |      48 B |        1.00 |
| Read_Specialized_ClrAlias          |    51.20 ns |  0.347 ns |  0.251 ns |    51.22 ns | 19,529,790.6 |  0.87 |    0.01 | 0.0034 |      48 B |        1.00 |
| Read_Baseline_MixedWithFailures    | 1,841.71 ns | 42.516 ns | 30.742 ns | 1,836.49 ns |    542,974.1 | 31.19 |    0.53 | 0.0488 |     649 B |       13.52 |
| Read_Specialized_MixedWithFailures | 1,414.06 ns | 18.435 ns | 14.393 ns | 1,413.84 ns |    707,182.0 | 23.95 |    0.27 | 0.0186 |     288 B |        6.00 |
| Write_Baseline                     |    20.67 ns |  0.259 ns |  0.187 ns |    20.63 ns | 48,383,475.2 |  0.35 |    0.00 |      - |         - |        0.00 |
| Write_Generic                      |    23.86 ns |  0.333 ns |  0.220 ns |    23.81 ns | 41,909,480.8 |  0.40 |    0.00 |      - |         - |        0.00 |
| Write_Specialized                  |    23.86 ns |  0.563 ns |  0.407 ns |    23.73 ns | 41,916,495.5 |  0.40 |    0.01 |      - |         - |        0.00 |
