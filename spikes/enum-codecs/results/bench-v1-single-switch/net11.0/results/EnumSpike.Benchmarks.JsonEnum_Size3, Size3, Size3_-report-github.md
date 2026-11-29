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
| Read_Baseline                      |    60.90 ns |  0.448 ns |  0.324 ns |    60.98 ns | 16,419,786.4 |  1.00 |    0.01 | 0.0036 |      48 B |        1.00 |
| Read_Generic                       |    51.64 ns |  0.594 ns |  0.429 ns |    51.80 ns | 19,364,036.9 |  0.85 |    0.01 | 0.0034 |      48 B |        1.00 |
| Read_Specialized                   |    50.01 ns |  0.637 ns |  0.497 ns |    49.92 ns | 19,996,086.2 |  0.82 |    0.01 | 0.0034 |      48 B |        1.00 |
| Read_Specialized_ClrAlias          |    52.86 ns |  0.822 ns |  0.642 ns |    52.79 ns | 18,919,061.9 |  0.87 |    0.01 | 0.0035 |      48 B |        1.00 |
| Read_Baseline_MixedWithFailures    | 1,884.03 ns | 29.120 ns | 21.056 ns | 1,874.89 ns |    530,778.3 | 30.94 |    0.37 | 0.0501 |     668 B |       13.92 |
| Read_Specialized_MixedWithFailures | 1,352.49 ns | 24.990 ns | 19.510 ns | 1,347.36 ns |    739,374.6 | 22.21 |    0.33 | 0.0174 |     288 B |        6.00 |
| Write_Baseline                     |    21.49 ns |  0.276 ns |  0.182 ns |    21.51 ns | 46,528,191.3 |  0.35 |    0.00 |      - |         - |        0.00 |
| Write_Generic                      |    22.18 ns |  0.154 ns |  0.112 ns |    22.23 ns | 45,078,317.3 |  0.36 |    0.00 |      - |         - |        0.00 |
| Write_Specialized                  |    22.42 ns |  0.173 ns |  0.114 ns |    22.44 ns | 44,604,502.4 |  0.37 |    0.00 |      - |         - |        0.00 |
