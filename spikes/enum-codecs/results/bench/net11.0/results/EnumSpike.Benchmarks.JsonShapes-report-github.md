```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=net11.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                              | Mean        | Error     | StdDev    | Median      | Op/s         | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|------------------------------------ |------------:|----------:|----------:|------------:|-------------:|------:|--------:|-------:|----------:|------------:|
| Order_Read_Baseline                 | 1,649.50 ns | 20.692 ns | 16.155 ns | 1,648.79 ns |    606,244.7 |  1.00 |    0.01 | 0.1632 |    2208 B |        1.00 |
| Order_Read_Generic                  | 1,605.56 ns | 21.904 ns | 14.488 ns | 1,608.15 ns |    622,834.1 |  0.97 |    0.01 | 0.1623 |    2208 B |        1.00 |
| Order_Read_Specialized              | 1,587.70 ns | 31.668 ns | 24.724 ns | 1,584.13 ns |    629,842.4 |  0.96 |    0.02 | 0.1689 |    2208 B |        1.00 |
| Order_Write_Baseline                |   561.47 ns |  9.364 ns |  7.311 ns |   560.03 ns |  1,781,026.6 |  0.34 |    0.01 | 0.0228 |     312 B |        0.14 |
| Order_Write_Generic                 |   764.28 ns | 12.213 ns |  8.831 ns |   761.38 ns |  1,308,413.6 |  0.46 |    0.01 | 0.0206 |     312 B |        0.14 |
| Order_Write_Specialized             |   739.11 ns |  8.355 ns |  6.523 ns |   739.29 ns |  1,352,985.9 |  0.45 |    0.01 | 0.0198 |     312 B |        0.14 |
| Array16_Read_Baseline               |   529.41 ns |  7.970 ns |  5.272 ns |   530.36 ns |  1,888,883.7 |  0.32 |    0.00 | 0.0212 |     304 B |        0.14 |
| Array16_Read_Specialized            |   509.17 ns | 12.272 ns |  9.581 ns |   507.96 ns |  1,963,992.0 |  0.31 |    0.01 | 0.0201 |     304 B |        0.14 |
| DictionaryKeys20_Write_Baseline     |   237.76 ns |  2.795 ns |  2.182 ns |   238.08 ns |  4,205,883.0 |  0.14 |    0.00 |      - |         - |        0.00 |
| DictionaryKeys20_Write_Specialized  |   314.08 ns |  4.744 ns |  3.704 ns |   315.52 ns |  3,183,936.0 |  0.19 |    0.00 |      - |         - |        0.00 |
| Union_ReadEnumCase_Baseline         |    79.16 ns |  1.650 ns |  1.288 ns |    79.69 ns | 12,632,509.3 |  0.05 |    0.00 | 0.0054 |      72 B |        0.03 |
| Union_ReadEnumCase_Specialized      |    75.33 ns |  1.145 ns |  0.894 ns |    75.30 ns | 13,274,840.4 |  0.05 |    0.00 | 0.0052 |      72 B |        0.03 |
| Union_ReadObjectCase_Baseline       |   401.47 ns |  5.327 ns |  4.159 ns |   401.21 ns |  2,490,824.9 |  0.24 |    0.00 | 0.0491 |     656 B |        0.30 |
| Union_ReadObjectCase_Specialized    |   399.10 ns |  6.788 ns |  5.300 ns |   399.03 ns |  2,505,637.4 |  0.24 |    0.00 | 0.0476 |     656 B |        0.30 |
| TokenUnion_ReadEnumCase_Baseline    |    67.31 ns |  0.914 ns |  0.714 ns |    67.09 ns | 14,856,063.3 |  0.04 |    0.00 | 0.0052 |      72 B |        0.03 |
| TokenUnion_ReadEnumCase_Specialized |    68.21 ns |  0.774 ns |  0.605 ns |    68.10 ns | 14,661,663.1 |  0.04 |    0.00 | 0.0052 |      72 B |        0.03 |
