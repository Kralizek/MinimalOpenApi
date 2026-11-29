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
| Read_Baseline                      |    58.26 ns |  0.884 ns |  0.639 ns |    58.02 ns | 17,163,497.6 |  1.00 |    0.01 | 0.0035 |      48 B |        1.00 |
| Read_Generic                       |    56.93 ns |  0.444 ns |  0.347 ns |    56.93 ns | 17,566,836.4 |  0.98 |    0.01 | 0.0034 |      48 B |        1.00 |
| Read_Specialized                   |    52.91 ns |  0.797 ns |  0.622 ns |    52.85 ns | 18,899,372.2 |  0.91 |    0.01 | 0.0035 |      48 B |        1.00 |
| Read_Specialized_ClrAlias          |    53.24 ns |  0.277 ns |  0.216 ns |    53.29 ns | 18,783,377.4 |  0.91 |    0.01 | 0.0036 |      48 B |        1.00 |
| Read_Baseline_MixedWithFailures    | 1,821.98 ns | 59.163 ns | 42.779 ns | 1,820.18 ns |    548,854.9 | 31.27 |    0.77 | 0.0413 |     633 B |       13.19 |
| Read_Specialized_MixedWithFailures | 1,453.92 ns | 36.861 ns | 26.653 ns | 1,452.20 ns |    687,796.7 | 24.96 |    0.51 | 0.0190 |     288 B |        6.00 |
| Write_Baseline                     |    21.34 ns |  0.199 ns |  0.132 ns |    21.39 ns | 46,861,380.1 |  0.37 |    0.00 |      - |         - |        0.00 |
| Write_Generic                      |    23.54 ns |  0.139 ns |  0.101 ns |    23.54 ns | 42,489,513.6 |  0.40 |    0.00 |      - |         - |        0.00 |
| Write_Specialized                  |    23.63 ns |  0.277 ns |  0.216 ns |    23.64 ns | 42,312,390.6 |  0.41 |    0.01 |      - |         - |        0.00 |
