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
| Read_Baseline                      |    56.98 ns |  0.808 ns |  0.631 ns |    56.92 ns | 17,551,202.0 |  1.00 |    0.02 | 0.0034 |      48 B |        1.00 |
| Read_Generic                       |    49.80 ns |  0.817 ns |  0.638 ns |    49.79 ns | 20,079,993.4 |  0.87 |    0.01 | 0.0036 |      48 B |        1.00 |
| Read_Specialized                   |    48.62 ns |  0.845 ns |  0.660 ns |    48.73 ns | 20,568,206.2 |  0.85 |    0.01 | 0.0036 |      48 B |        1.00 |
| Read_Specialized_ClrAlias          |    52.09 ns |  0.461 ns |  0.333 ns |    52.19 ns | 19,198,401.8 |  0.91 |    0.01 | 0.0034 |      48 B |        1.00 |
| Read_Baseline_MixedWithFailures    | 1,829.08 ns | 19.698 ns | 15.379 ns | 1,829.73 ns |    546,722.0 | 32.11 |    0.43 | 0.0391 |     668 B |       13.92 |
| Read_Specialized_MixedWithFailures | 1,370.70 ns | 33.360 ns | 26.045 ns | 1,379.17 ns |    729,555.3 | 24.06 |    0.51 | 0.0179 |     288 B |        6.00 |
| Write_Baseline                     |    20.65 ns |  0.185 ns |  0.145 ns |    20.58 ns | 48,424,471.8 |  0.36 |    0.00 |      - |         - |        0.00 |
| Write_Generic                      |    21.88 ns |  0.170 ns |  0.123 ns |    21.82 ns | 45,694,062.4 |  0.38 |    0.00 |      - |         - |        0.00 |
| Write_Specialized                  |    22.18 ns |  0.195 ns |  0.152 ns |    22.15 ns | 45,089,246.4 |  0.39 |    0.00 |      - |         - |        0.00 |
