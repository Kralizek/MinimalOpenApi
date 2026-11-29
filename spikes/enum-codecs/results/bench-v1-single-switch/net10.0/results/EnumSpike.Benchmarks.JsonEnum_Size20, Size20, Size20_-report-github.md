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
| Read_Baseline                      |    57.78 ns |  0.814 ns |  0.636 ns |    57.57 ns | 17,308,163.5 |  1.00 |    0.01 | 0.0034 |      48 B |        1.00 |
| Read_Generic                       |    47.82 ns |  0.801 ns |  0.625 ns |    47.77 ns | 20,910,077.9 |  0.83 |    0.01 | 0.0035 |      48 B |        1.00 |
| Read_Specialized                   |    49.00 ns |  0.802 ns |  0.626 ns |    48.88 ns | 20,408,575.7 |  0.85 |    0.01 | 0.0036 |      48 B |        1.00 |
| Read_Specialized_ClrAlias          |    46.57 ns |  1.008 ns |  0.729 ns |    46.73 ns | 21,471,398.1 |  0.81 |    0.01 | 0.0037 |      48 B |        1.00 |
| Read_Baseline_MixedWithFailures    | 1,745.20 ns | 22.892 ns | 17.872 ns | 1,742.41 ns |    573,000.3 | 30.21 |    0.43 | 0.0460 |     649 B |       13.52 |
| Read_Specialized_MixedWithFailures | 1,365.47 ns | 24.791 ns | 19.355 ns | 1,366.56 ns |    732,346.0 | 23.64 |    0.41 | 0.0178 |     288 B |        6.00 |
| Write_Baseline                     |    19.50 ns |  0.103 ns |  0.075 ns |    19.52 ns | 51,272,860.9 |  0.34 |    0.00 |      - |         - |        0.00 |
| Write_Generic                      |    22.16 ns |  0.150 ns |  0.099 ns |    22.19 ns | 45,121,843.9 |  0.38 |    0.00 |      - |         - |        0.00 |
| Write_Specialized                  |    22.29 ns |  0.383 ns |  0.299 ns |    22.20 ns | 44,868,375.9 |  0.39 |    0.01 |      - |         - |        0.00 |
