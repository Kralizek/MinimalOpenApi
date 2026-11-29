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
| Order_Read_Baseline                 | 1,845.19 ns | 35.950 ns | 23.779 ns | 1,844.73 ns |    541,948.3 |  1.00 |    0.02 | 0.1601 |    2208 B |        1.00 |
| Order_Read_Generic                  | 2,734.07 ns | 52.505 ns | 37.964 ns | 2,727.62 ns |    365,755.2 |  1.48 |    0.03 | 0.1661 |    2208 B |        1.00 |
| Order_Read_Specialized              | 2,710.62 ns | 46.520 ns | 30.770 ns | 2,708.81 ns |    368,919.1 |  1.47 |    0.02 | 0.1615 |    2208 B |        1.00 |
| Order_Write_Baseline                |   573.10 ns |  8.076 ns |  6.305 ns |   571.97 ns |  1,744,885.2 |  0.31 |    0.00 | 0.0230 |     312 B |        0.14 |
| Order_Write_Generic                 |   776.65 ns | 11.652 ns |  9.097 ns |   780.87 ns |  1,287,576.7 |  0.42 |    0.01 | 0.0208 |     312 B |        0.14 |
| Order_Write_Specialized             |   776.86 ns | 15.911 ns | 12.423 ns |   776.74 ns |  1,287,230.0 |  0.42 |    0.01 | 0.0209 |     312 B |        0.14 |
| Array16_Read_Baseline               |   565.60 ns | 10.646 ns |  7.697 ns |   562.94 ns |  1,768,039.5 |  0.31 |    0.01 | 0.0195 |     304 B |        0.14 |
| Array16_Read_Specialized            |   778.63 ns | 10.504 ns |  8.201 ns |   780.01 ns |  1,284,302.0 |  0.42 |    0.01 | 0.0207 |     304 B |        0.14 |
| DictionaryKeys20_Write_Baseline     |   247.90 ns |  2.551 ns |  1.991 ns |   247.76 ns |  4,033,805.6 |  0.13 |    0.00 |      - |         - |        0.00 |
| DictionaryKeys20_Write_Specialized  |   324.77 ns |  3.694 ns |  2.884 ns |   325.63 ns |  3,079,140.1 |  0.18 |    0.00 |      - |         - |        0.00 |
| Union_ReadEnumCase_Baseline         |    86.89 ns |  4.530 ns |  3.537 ns |    87.12 ns | 11,509,425.9 |  0.05 |    0.00 | 0.0051 |      72 B |        0.03 |
| Union_ReadEnumCase_Specialized      |    82.96 ns |  0.844 ns |  0.659 ns |    82.76 ns | 12,054,532.5 |  0.04 |    0.00 | 0.0051 |      72 B |        0.03 |
| Union_ReadObjectCase_Baseline       |   433.10 ns |  3.515 ns |  2.744 ns |   433.00 ns |  2,308,948.7 |  0.23 |    0.00 | 0.0497 |     656 B |        0.30 |
| Union_ReadObjectCase_Specialized    |   438.20 ns |  4.519 ns |  2.989 ns |   436.39 ns |  2,282,055.7 |  0.24 |    0.00 | 0.0487 |     656 B |        0.30 |
| TokenUnion_ReadEnumCase_Baseline    |    76.02 ns |  1.700 ns |  1.229 ns |    75.76 ns | 13,153,975.3 |  0.04 |    0.00 | 0.0052 |      72 B |        0.03 |
| TokenUnion_ReadEnumCase_Specialized |    73.00 ns |  0.570 ns |  0.377 ns |    73.05 ns | 13,698,883.5 |  0.04 |    0.00 | 0.0051 |      72 B |        0.03 |
