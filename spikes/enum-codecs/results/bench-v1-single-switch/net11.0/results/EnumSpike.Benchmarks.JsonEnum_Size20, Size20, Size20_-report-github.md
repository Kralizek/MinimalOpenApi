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
| Read_Baseline                      |    60.16 ns |  0.556 ns |  0.434 ns |    60.15 ns | 16,621,121.6 |  1.00 |    0.01 | 0.0036 |      48 B |        1.00 |
| Read_Generic                       |    53.65 ns |  2.149 ns |  1.678 ns |    53.21 ns | 18,639,770.5 |  0.89 |    0.03 | 0.0035 |      48 B |        1.00 |
| Read_Specialized                   |    51.36 ns |  2.147 ns |  1.676 ns |    51.53 ns | 19,470,341.6 |  0.85 |    0.03 | 0.0036 |      48 B |        1.00 |
| Read_Specialized_ClrAlias          |    50.86 ns |  1.226 ns |  0.957 ns |    51.17 ns | 19,662,914.1 |  0.85 |    0.02 | 0.0034 |      48 B |        1.00 |
| Read_Baseline_MixedWithFailures    | 1,826.58 ns | 29.698 ns | 19.643 ns | 1,832.31 ns |    547,470.7 | 30.36 |    0.38 | 0.0488 |     649 B |       13.52 |
| Read_Specialized_MixedWithFailures | 1,360.79 ns | 16.476 ns | 11.913 ns | 1,359.19 ns |    734,865.8 | 22.62 |    0.25 | 0.0215 |     288 B |        6.00 |
| Write_Baseline                     |    20.32 ns |  0.205 ns |  0.148 ns |    20.28 ns | 49,202,120.5 |  0.34 |    0.00 |      - |         - |        0.00 |
| Write_Generic                      |    22.10 ns |  0.325 ns |  0.254 ns |    22.16 ns | 45,247,387.9 |  0.37 |    0.00 |      - |         - |        0.00 |
| Write_Specialized                  |    22.95 ns |  0.190 ns |  0.137 ns |    22.92 ns | 43,577,641.4 |  0.38 |    0.00 |      - |         - |        0.00 |
