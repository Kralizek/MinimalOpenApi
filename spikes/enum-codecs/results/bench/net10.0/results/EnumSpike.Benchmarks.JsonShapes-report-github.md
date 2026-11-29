```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=net10.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                              | Mean        | Error     | StdDev    | Median      | Op/s         | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|------------------------------------ |------------:|----------:|----------:|------------:|-------------:|------:|--------:|-------:|----------:|------------:|
| Order_Read_Baseline                 | 1,761.31 ns | 24.538 ns | 17.743 ns | 1,767.31 ns |    567,758.8 |  1.00 |    0.01 | 0.1645 |    2208 B |        1.00 |
| Order_Read_Generic                  | 1,694.87 ns | 25.413 ns | 19.841 ns | 1,691.56 ns |    590,015.1 |  0.96 |    0.01 | 0.1676 |    2208 B |        1.00 |
| Order_Read_Specialized              | 1,621.17 ns | 30.778 ns | 24.030 ns | 1,617.28 ns |    616,838.3 |  0.92 |    0.02 | 0.1647 |    2208 B |        1.00 |
| Order_Write_Baseline                |   562.48 ns |  5.770 ns |  4.505 ns |   562.50 ns |  1,777,842.0 |  0.32 |    0.00 | 0.0223 |     312 B |        0.14 |
| Order_Write_Generic                 |   776.52 ns |  7.375 ns |  4.878 ns |   776.95 ns |  1,287,801.6 |  0.44 |    0.01 | 0.0202 |     312 B |        0.14 |
| Order_Write_Specialized             |   757.30 ns | 19.309 ns | 13.962 ns |   748.20 ns |  1,320,481.1 |  0.43 |    0.01 | 0.0201 |     312 B |        0.14 |
| Array16_Read_Baseline               |   555.81 ns |  4.377 ns |  3.417 ns |   555.69 ns |  1,799,172.7 |  0.32 |    0.00 | 0.0195 |     304 B |        0.14 |
| Array16_Read_Specialized            |   532.23 ns |  5.100 ns |  3.982 ns |   531.62 ns |  1,878,890.8 |  0.30 |    0.00 | 0.0214 |     304 B |        0.14 |
| DictionaryKeys20_Write_Baseline     |   244.33 ns |  6.300 ns |  4.555 ns |   244.46 ns |  4,092,893.5 |  0.14 |    0.00 |      - |         - |        0.00 |
| DictionaryKeys20_Write_Specialized  |   326.64 ns |  5.716 ns |  3.781 ns |   325.77 ns |  3,061,463.5 |  0.19 |    0.00 |      - |         - |        0.00 |
| Union_ReadEnumCase_Baseline         |    82.65 ns |  1.512 ns |  1.180 ns |    82.23 ns | 12,098,962.7 |  0.05 |    0.00 | 0.0050 |      72 B |        0.03 |
| Union_ReadEnumCase_Specialized      |    84.76 ns |  0.510 ns |  0.368 ns |    84.79 ns | 11,798,608.6 |  0.05 |    0.00 | 0.0053 |      72 B |        0.03 |
| Union_ReadObjectCase_Baseline       |   428.23 ns | 12.349 ns |  9.641 ns |   426.58 ns |  2,335,197.8 |  0.24 |    0.01 | 0.0486 |     656 B |        0.30 |
| Union_ReadObjectCase_Specialized    |   441.09 ns | 14.192 ns | 11.080 ns |   442.51 ns |  2,267,116.9 |  0.25 |    0.01 | 0.0473 |     656 B |        0.30 |
| TokenUnion_ReadEnumCase_Baseline    |    76.12 ns |  0.881 ns |  0.637 ns |    76.00 ns | 13,137,954.6 |  0.04 |    0.00 | 0.0053 |      72 B |        0.03 |
| TokenUnion_ReadEnumCase_Specialized |    77.38 ns |  1.453 ns |  1.135 ns |    77.14 ns | 12,923,632.0 |  0.04 |    0.00 | 0.0054 |      72 B |        0.03 |
