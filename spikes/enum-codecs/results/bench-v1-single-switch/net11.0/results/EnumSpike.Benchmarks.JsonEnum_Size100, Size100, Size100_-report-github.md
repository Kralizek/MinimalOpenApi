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
| Read_Baseline                      |    57.80 ns |  0.272 ns |  0.212 ns |    57.77 ns | 17,300,528.7 |  1.00 |    0.00 | 0.0035 |      48 B |        1.00 |
| Read_Generic                       |    69.01 ns |  1.162 ns |  0.840 ns |    68.96 ns | 14,491,643.6 |  1.19 |    0.01 | 0.0036 |      48 B |        1.00 |
| Read_Specialized                   |    69.97 ns |  1.067 ns |  0.772 ns |    69.99 ns | 14,291,907.1 |  1.21 |    0.01 | 0.0032 |      48 B |        1.00 |
| Read_Specialized_ClrAlias          |    70.82 ns |  0.522 ns |  0.378 ns |    70.86 ns | 14,120,454.5 |  1.23 |    0.01 | 0.0033 |      48 B |        1.00 |
| Read_Baseline_MixedWithFailures    | 1,787.88 ns | 22.447 ns | 14.847 ns | 1,786.59 ns |    559,322.4 | 30.93 |    0.27 | 0.0471 |     633 B |       13.19 |
| Read_Specialized_MixedWithFailures | 1,409.18 ns | 19.626 ns | 15.323 ns | 1,410.85 ns |    709,632.6 | 24.38 |    0.27 | 0.0199 |     288 B |        6.00 |
| Write_Baseline                     |    21.26 ns |  0.407 ns |  0.318 ns |    21.23 ns | 47,029,896.7 |  0.37 |    0.01 |      - |         - |        0.00 |
| Write_Generic                      |    22.09 ns |  0.182 ns |  0.132 ns |    22.14 ns | 45,272,538.9 |  0.38 |    0.00 |      - |         - |        0.00 |
| Write_Specialized                  |    22.77 ns |  0.283 ns |  0.221 ns |    22.79 ns | 43,920,353.2 |  0.39 |    0.00 |      - |         - |        0.00 |
