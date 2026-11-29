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
| Read_Baseline                      |    60.66 ns |  1.628 ns |  1.077 ns |    60.66 ns | 16,485,058.5 |  1.00 |    0.02 | 0.0033 |      48 B |        1.00 |
| Read_Generic                       |   771.72 ns |  8.929 ns |  5.906 ns |   771.68 ns |  1,295,809.8 | 12.73 |    0.24 |      - |      48 B |        1.00 |
| Read_Specialized                   |   795.88 ns |  5.880 ns |  4.252 ns |   794.36 ns |  1,256,475.9 | 13.12 |    0.23 |      - |      48 B |        1.00 |
| Read_Specialized_ClrAlias          |   798.54 ns | 12.173 ns |  9.504 ns |   794.19 ns |  1,252,279.3 | 13.17 |    0.27 |      - |      48 B |        1.00 |
| Read_Baseline_MixedWithFailures    | 1,891.67 ns | 28.190 ns | 22.009 ns | 1,891.38 ns |    528,632.9 | 31.19 |    0.63 | 0.0391 |     652 B |       13.58 |
| Read_Specialized_MixedWithFailures | 2,112.75 ns | 29.164 ns | 21.087 ns | 2,113.58 ns |    473,316.4 | 34.84 |    0.68 | 0.0141 |     288 B |        6.00 |
| Write_Baseline                     |    20.67 ns |  0.304 ns |  0.238 ns |    20.73 ns | 48,390,878.2 |  0.34 |    0.01 |      - |         - |        0.00 |
| Write_Generic                      |    21.90 ns |  0.245 ns |  0.191 ns |    21.92 ns | 45,655,324.6 |  0.36 |    0.01 |      - |         - |        0.00 |
| Write_Specialized                  |    22.02 ns |  0.282 ns |  0.220 ns |    21.97 ns | 45,423,082.8 |  0.36 |    0.01 |      - |         - |        0.00 |
