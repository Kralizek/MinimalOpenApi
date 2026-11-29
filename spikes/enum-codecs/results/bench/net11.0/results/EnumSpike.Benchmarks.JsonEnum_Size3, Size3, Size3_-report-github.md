```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=net11.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                             | Mean        | Error     | StdDev    | Median      | Op/s         | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|----------------------------------- |------------:|----------:|----------:|------------:|-------------:|------:|--------:|-------:|----------:|------------:|
| Read_Baseline                      |    57.15 ns |  0.611 ns |  0.442 ns |    57.21 ns | 17,497,465.1 |  1.00 |    0.01 | 0.0034 |      48 B |        1.00 |
| Read_Generic                       |    49.53 ns |  0.592 ns |  0.391 ns |    49.38 ns | 20,190,293.3 |  0.87 |    0.01 | 0.0034 |      48 B |        1.00 |
| Read_Specialized                   |    48.98 ns |  1.829 ns |  1.428 ns |    49.37 ns | 20,416,298.9 |  0.86 |    0.02 | 0.0034 |      48 B |        1.00 |
| Read_Specialized_ClrAlias          |    51.93 ns |  1.655 ns |  1.292 ns |    51.46 ns | 19,257,267.8 |  0.91 |    0.02 | 0.0034 |      48 B |        1.00 |
| Read_Baseline_MixedWithFailures    | 1,800.71 ns | 56.030 ns | 43.744 ns | 1,792.45 ns |    555,336.3 | 31.51 |    0.77 | 0.0482 |     668 B |       13.92 |
| Read_Specialized_MixedWithFailures | 1,316.88 ns | 39.038 ns | 30.478 ns | 1,313.20 ns |    759,368.6 | 23.04 |    0.54 | 0.0170 |     288 B |        6.00 |
| Write_Baseline                     |    21.01 ns |  0.742 ns |  0.579 ns |    21.00 ns | 47,601,745.1 |  0.37 |    0.01 |      - |         - |        0.00 |
| Write_Generic                      |    21.91 ns |  0.756 ns |  0.590 ns |    21.89 ns | 45,640,684.0 |  0.38 |    0.01 |      - |         - |        0.00 |
| Write_Specialized                  |    21.64 ns |  0.602 ns |  0.470 ns |    21.57 ns | 46,208,114.8 |  0.38 |    0.01 |      - |         - |        0.00 |
