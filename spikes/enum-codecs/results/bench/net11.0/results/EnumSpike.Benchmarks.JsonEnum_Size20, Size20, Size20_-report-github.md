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
| Read_Baseline                      |    56.21 ns |  0.770 ns |  0.557 ns |    56.23 ns | 17,789,489.0 |  1.00 |    0.01 | 0.0033 |      48 B |        1.00 |
| Read_Generic                       |    49.94 ns |  1.818 ns |  1.419 ns |    49.31 ns | 20,022,786.6 |  0.89 |    0.03 | 0.0035 |      48 B |        1.00 |
| Read_Specialized                   |    55.36 ns |  0.623 ns |  0.412 ns |    55.51 ns | 18,062,308.4 |  0.98 |    0.01 | 0.0034 |      48 B |        1.00 |
| Read_Specialized_ClrAlias          |    48.19 ns |  0.553 ns |  0.432 ns |    48.20 ns | 20,751,804.8 |  0.86 |    0.01 | 0.0035 |      48 B |        1.00 |
| Read_Baseline_MixedWithFailures    | 1,742.51 ns | 24.581 ns | 19.191 ns | 1,745.41 ns |    573,883.8 | 31.00 |    0.44 | 0.0465 |     649 B |       13.52 |
| Read_Specialized_MixedWithFailures | 1,307.90 ns | 20.588 ns | 16.074 ns | 1,307.53 ns |    764,583.9 | 23.27 |    0.35 | 0.0170 |     288 B |        6.00 |
| Write_Baseline                     |    19.71 ns |  0.317 ns |  0.229 ns |    19.61 ns | 50,724,364.0 |  0.35 |    0.01 |      - |         - |        0.00 |
| Write_Generic                      |    21.61 ns |  0.355 ns |  0.257 ns |    21.61 ns | 46,277,160.8 |  0.38 |    0.01 |      - |         - |        0.00 |
| Write_Specialized                  |    22.52 ns |  0.276 ns |  0.215 ns |    22.52 ns | 44,397,945.3 |  0.40 |    0.01 |      - |         - |        0.00 |
