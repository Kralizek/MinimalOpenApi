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
| Read_Baseline                      |    59.55 ns |  0.619 ns |  0.447 ns |    59.47 ns | 16,792,023.9 |  1.00 |    0.01 | 0.0036 |      48 B |        1.00 |
| Read_Generic                       |    57.99 ns |  0.985 ns |  0.712 ns |    57.77 ns | 17,243,569.6 |  0.97 |    0.01 | 0.0035 |      48 B |        1.00 |
| Read_Specialized                   |    56.22 ns |  0.577 ns |  0.450 ns |    56.06 ns | 17,788,332.8 |  0.94 |    0.01 | 0.0034 |      48 B |        1.00 |
| Read_Specialized_ClrAlias          |    57.05 ns |  0.551 ns |  0.431 ns |    56.97 ns | 17,529,899.7 |  0.96 |    0.01 | 0.0034 |      48 B |        1.00 |
| Read_Baseline_MixedWithFailures    | 1,978.61 ns | 28.680 ns | 20.737 ns | 1,988.90 ns |    505,404.2 | 33.23 |    0.41 | 0.0396 |     652 B |       13.58 |
| Read_Specialized_MixedWithFailures | 1,479.40 ns | 25.756 ns | 18.623 ns | 1,484.01 ns |    675,948.6 | 24.84 |    0.35 | 0.0197 |     288 B |        6.00 |
| Write_Baseline                     |    20.97 ns |  0.140 ns |  0.102 ns |    20.96 ns | 47,676,379.4 |  0.35 |    0.00 |      - |         - |        0.00 |
| Write_Generic                      |    23.42 ns |  0.327 ns |  0.256 ns |    23.45 ns | 42,690,234.9 |  0.39 |    0.00 |      - |         - |        0.00 |
| Write_Specialized                  |    22.82 ns |  0.367 ns |  0.287 ns |    22.91 ns | 43,816,926.6 |  0.38 |    0.01 |      - |         - |        0.00 |
