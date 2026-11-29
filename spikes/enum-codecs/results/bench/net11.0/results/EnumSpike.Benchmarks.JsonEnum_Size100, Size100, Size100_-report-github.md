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
| Read_Baseline                      |    55.01 ns |  0.638 ns |  0.498 ns |    54.88 ns | 18,179,464.9 |  1.00 |    0.01 | 0.0037 |      48 B |        1.00 |
| Read_Generic                       |    53.45 ns |  0.954 ns |  0.631 ns |    53.62 ns | 18,707,632.5 |  0.97 |    0.01 | 0.0036 |      48 B |        1.00 |
| Read_Specialized                   |    51.85 ns |  0.642 ns |  0.501 ns |    51.71 ns | 19,284,987.6 |  0.94 |    0.01 | 0.0034 |      48 B |        1.00 |
| Read_Specialized_ClrAlias          |    51.15 ns |  0.437 ns |  0.316 ns |    51.18 ns | 19,550,205.6 |  0.93 |    0.01 | 0.0035 |      48 B |        1.00 |
| Read_Baseline_MixedWithFailures    | 1,757.24 ns | 26.400 ns | 20.612 ns | 1,749.15 ns |    569,075.2 | 31.95 |    0.45 | 0.0465 |     633 B |       13.19 |
| Read_Specialized_MixedWithFailures | 1,308.11 ns | 24.714 ns | 17.870 ns | 1,308.47 ns |    764,464.1 | 23.78 |    0.37 | 0.0174 |     288 B |        6.00 |
| Write_Baseline                     |    23.94 ns |  0.252 ns |  0.182 ns |    23.95 ns | 41,772,239.5 |  0.44 |    0.00 |      - |         - |        0.00 |
| Write_Generic                      |    21.98 ns |  0.512 ns |  0.400 ns |    21.91 ns | 45,497,912.0 |  0.40 |    0.01 |      - |         - |        0.00 |
| Write_Specialized                  |    22.46 ns |  0.239 ns |  0.187 ns |    22.45 ns | 44,529,048.1 |  0.41 |    0.00 |      - |         - |        0.00 |
