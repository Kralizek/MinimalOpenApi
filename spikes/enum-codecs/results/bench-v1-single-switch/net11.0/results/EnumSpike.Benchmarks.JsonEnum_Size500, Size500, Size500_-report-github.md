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
| Read_Baseline                      |    61.95 ns |  0.419 ns |  0.303 ns |    61.91 ns | 16,141,935.0 |  1.00 |    0.01 | 0.0033 |      48 B |        1.00 |
| Read_Generic                       |   817.40 ns |  8.274 ns |  6.460 ns |   814.11 ns |  1,223,396.8 | 13.19 |    0.12 |      - |      48 B |        1.00 |
| Read_Specialized                   |   819.81 ns | 19.439 ns | 15.177 ns |   814.41 ns |  1,219,797.1 | 13.23 |    0.24 |      - |      48 B |        1.00 |
| Read_Specialized_ClrAlias          |   804.79 ns | 12.111 ns |  9.455 ns |   802.29 ns |  1,242,559.4 | 12.99 |    0.16 |      - |      48 B |        1.00 |
| Read_Baseline_MixedWithFailures    | 1,974.48 ns | 45.116 ns | 35.223 ns | 1,979.90 ns |    506,463.0 | 31.87 |    0.57 | 0.0396 |     652 B |       13.58 |
| Read_Specialized_MixedWithFailures | 2,085.92 ns | 24.074 ns | 18.796 ns | 2,087.63 ns |    479,405.3 | 33.67 |    0.33 | 0.0138 |     288 B |        6.00 |
| Write_Baseline                     |    21.10 ns |  0.148 ns |  0.098 ns |    21.09 ns | 47,397,463.8 |  0.34 |    0.00 |      - |         - |        0.00 |
| Write_Generic                      |    22.08 ns |  0.436 ns |  0.341 ns |    22.14 ns | 45,299,093.4 |  0.36 |    0.01 |      - |         - |        0.00 |
| Write_Specialized                  |    21.90 ns |  0.319 ns |  0.249 ns |    21.94 ns | 45,668,560.0 |  0.35 |    0.00 |      - |         - |        0.00 |
