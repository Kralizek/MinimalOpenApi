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
| Read_Baseline                      |    57.99 ns |  0.741 ns |  0.536 ns |    58.04 ns | 17,243,563.0 |  1.00 |    0.01 | 0.0033 |      48 B |        1.00 |
| Read_Generic                       |    52.34 ns |  0.533 ns |  0.416 ns |    52.26 ns | 19,106,139.4 |  0.90 |    0.01 | 0.0034 |      48 B |        1.00 |
| Read_Specialized                   |    50.96 ns |  0.379 ns |  0.274 ns |    51.06 ns | 19,622,873.0 |  0.88 |    0.01 | 0.0036 |      48 B |        1.00 |
| Read_Specialized_ClrAlias          |    54.31 ns |  0.997 ns |  0.721 ns |    54.42 ns | 18,411,964.7 |  0.94 |    0.01 | 0.0036 |      48 B |        1.00 |
| Read_Baseline_MixedWithFailures    | 1,891.51 ns | 70.555 ns | 55.085 ns | 1,880.57 ns |    528,679.5 | 32.62 |    0.96 | 0.0494 |     668 B |       13.92 |
| Read_Specialized_MixedWithFailures | 1,427.33 ns | 31.277 ns | 22.616 ns | 1,426.53 ns |    700,606.4 | 24.61 |    0.43 | 0.0191 |     288 B |        6.00 |
| Write_Baseline                     |    21.84 ns |  0.454 ns |  0.354 ns |    21.92 ns | 45,788,965.6 |  0.38 |    0.01 |      - |         - |        0.00 |
| Write_Generic                      |    23.02 ns |  0.115 ns |  0.083 ns |    23.01 ns | 43,449,500.8 |  0.40 |    0.00 |      - |         - |        0.00 |
| Write_Specialized                  |    22.85 ns |  0.155 ns |  0.112 ns |    22.87 ns | 43,757,960.3 |  0.39 |    0.00 |      - |         - |        0.00 |
