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
| Read_Baseline                      |    58.16 ns |  0.940 ns |  0.734 ns |    57.88 ns | 17,194,998.9 |  1.00 |    0.02 | 0.0035 |      48 B |        1.00 |
| Read_Generic                       |    52.95 ns |  0.359 ns |  0.280 ns |    52.83 ns | 18,886,401.6 |  0.91 |    0.01 | 0.0036 |      48 B |        1.00 |
| Read_Specialized                   |    52.59 ns |  0.342 ns |  0.247 ns |    52.70 ns | 19,013,841.8 |  0.90 |    0.01 | 0.0035 |      48 B |        1.00 |
| Read_Specialized_ClrAlias          |    55.36 ns |  0.843 ns |  0.658 ns |    55.42 ns | 18,062,703.0 |  0.95 |    0.02 | 0.0037 |      48 B |        1.00 |
| Read_Baseline_MixedWithFailures    | 1,868.93 ns | 29.392 ns | 22.947 ns | 1,864.69 ns |    535,066.9 | 32.14 |    0.54 | 0.0376 |     652 B |       13.58 |
| Read_Specialized_MixedWithFailures | 1,310.72 ns | 18.443 ns | 14.399 ns | 1,306.93 ns |    762,940.0 | 22.54 |    0.36 | 0.0176 |     288 B |        6.00 |
| Write_Baseline                     |    20.41 ns |  0.182 ns |  0.142 ns |    20.39 ns | 48,983,906.1 |  0.35 |    0.00 |      - |         - |        0.00 |
| Write_Generic                      |    21.02 ns |  0.329 ns |  0.257 ns |    20.97 ns | 47,570,308.6 |  0.36 |    0.01 |      - |         - |        0.00 |
| Write_Specialized                  |    21.51 ns |  0.289 ns |  0.209 ns |    21.45 ns | 46,490,576.4 |  0.37 |    0.01 |      - |         - |        0.00 |
