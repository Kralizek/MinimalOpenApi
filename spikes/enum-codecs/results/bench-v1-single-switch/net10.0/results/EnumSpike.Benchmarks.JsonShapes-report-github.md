```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=net10.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                              | Mean        | Error      | StdDev     | Median      | Op/s         | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|------------------------------------ |------------:|-----------:|-----------:|------------:|-------------:|------:|--------:|-------:|----------:|------------:|
| Order_Read_Baseline                 | 1,780.49 ns |  30.159 ns |  23.546 ns | 1,778.39 ns |    561,641.9 |  1.00 |    0.02 | 0.1624 |    2208 B |        1.00 |
| Order_Read_Generic                  | 2,754.99 ns |  26.820 ns |  20.940 ns | 2,752.23 ns |    362,977.6 |  1.55 |    0.02 | 0.1644 |    2208 B |        1.00 |
| Order_Read_Specialized              | 2,541.76 ns |  18.594 ns |  13.444 ns | 2,536.16 ns |    393,427.7 |  1.43 |    0.02 | 0.1535 |    2208 B |        1.00 |
| Order_Write_Baseline                |   558.15 ns |   4.773 ns |   3.451 ns |   557.91 ns |  1,791,618.8 |  0.31 |    0.00 | 0.0223 |     312 B |        0.14 |
| Order_Write_Generic                 |   712.36 ns |   6.103 ns |   4.765 ns |   713.22 ns |  1,403,779.3 |  0.40 |    0.01 | 0.0236 |     312 B |        0.14 |
| Order_Write_Specialized             |   740.06 ns |  17.806 ns |  13.902 ns |   736.42 ns |  1,351,233.4 |  0.42 |    0.01 | 0.0194 |     312 B |        0.14 |
| Array16_Read_Baseline               |   568.44 ns |  10.621 ns |   7.680 ns |   568.58 ns |  1,759,196.4 |  0.32 |    0.01 | 0.0225 |     304 B |        0.14 |
| Array16_Read_Specialized            |   752.23 ns |  18.816 ns |  12.446 ns |   753.02 ns |  1,329,378.9 |  0.42 |    0.01 | 0.0194 |     304 B |        0.14 |
| DictionaryKeys20_Write_Baseline     |   238.53 ns |   3.420 ns |   2.670 ns |   237.42 ns |  4,192,379.0 |  0.13 |    0.00 |      - |         - |        0.00 |
| DictionaryKeys20_Write_Specialized  |   334.52 ns |  29.182 ns |  22.783 ns |   326.18 ns |  2,989,391.8 |  0.19 |    0.01 |      - |         - |        0.00 |
| Union_ReadEnumCase_Baseline         |    91.90 ns |   1.053 ns |   0.697 ns |    91.91 ns | 10,880,853.7 |  0.05 |    0.00 | 0.0051 |      72 B |        0.03 |
| Union_ReadEnumCase_Specialized      |   139.34 ns |   3.011 ns |   2.177 ns |   139.60 ns |  7,176,543.9 |  0.08 |    0.00 | 0.0051 |      72 B |        0.03 |
| Union_ReadObjectCase_Baseline       |   591.75 ns | 164.932 ns | 128.768 ns |   579.68 ns |  1,689,916.5 |  0.33 |    0.07 | 0.0473 |     656 B |        0.30 |
| Union_ReadObjectCase_Specialized    |   448.88 ns |   6.326 ns |   4.939 ns |   447.15 ns |  2,227,783.8 |  0.25 |    0.00 | 0.0475 |     656 B |        0.30 |
| TokenUnion_ReadEnumCase_Baseline    |   154.25 ns |   4.611 ns |   3.334 ns |   154.65 ns |  6,483,097.9 |  0.09 |    0.00 | 0.0053 |      72 B |        0.03 |
| TokenUnion_ReadEnumCase_Specialized |   156.41 ns |   3.037 ns |   2.371 ns |   157.01 ns |  6,393,618.6 |  0.09 |    0.00 | 0.0051 |      72 B |        0.03 |
