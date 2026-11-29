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
| Read_Baseline                      |    56.78 ns |  0.547 ns |  0.395 ns |    56.76 ns | 17,612,140.4 |  1.00 |    0.01 | 0.0034 |      48 B |        1.00 |
| Read_Generic                       |    75.80 ns |  0.785 ns |  0.520 ns |    75.78 ns | 13,192,570.9 |  1.34 |    0.01 | 0.0035 |      48 B |        1.00 |
| Read_Specialized                   |    66.79 ns |  0.568 ns |  0.443 ns |    66.72 ns | 14,971,480.4 |  1.18 |    0.01 | 0.0036 |      48 B |        1.00 |
| Read_Specialized_ClrAlias          |    68.05 ns |  0.632 ns |  0.494 ns |    68.02 ns | 14,695,079.1 |  1.20 |    0.01 | 0.0036 |      48 B |        1.00 |
| Read_Baseline_MixedWithFailures    | 1,747.40 ns | 33.206 ns | 25.925 ns | 1,744.88 ns |    572,278.4 | 30.78 |    0.48 | 0.0465 |     633 B |       13.19 |
| Read_Specialized_MixedWithFailures | 1,390.89 ns | 36.393 ns | 28.413 ns | 1,384.86 ns |    718,966.3 | 24.50 |    0.51 | 0.0184 |     288 B |        6.00 |
| Write_Baseline                     |    20.41 ns |  0.263 ns |  0.190 ns |    20.33 ns | 48,988,611.9 |  0.36 |    0.00 |      - |         - |        0.00 |
| Write_Generic                      |    22.20 ns |  0.143 ns |  0.104 ns |    22.22 ns | 45,051,105.9 |  0.39 |    0.00 |      - |         - |        0.00 |
| Write_Specialized                  |    22.68 ns |  0.577 ns |  0.451 ns |    22.63 ns | 44,089,097.3 |  0.40 |    0.01 |      - |         - |        0.00 |
