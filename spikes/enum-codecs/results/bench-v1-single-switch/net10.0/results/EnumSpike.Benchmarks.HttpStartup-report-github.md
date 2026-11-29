```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=net10.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method               | Strategy            | Mean     | Error     | StdDev    | Median   | Op/s  | Gen0    | Gen1    | Allocated |
|--------------------- |-------------------- |---------:|----------:|----------:|---------:|------:|--------:|--------:|----------:|
| StartAndFirstRequest | adapter-generic     | 3.851 ms | 0.0891 ms | 0.0696 ms | 3.847 ms | 259.6 | 20.8333 |       - | 481.52 KB |
| StartAndFirstRequest | adapter-shim        | 4.521 ms | 0.1514 ms | 0.1001 ms | 4.486 ms | 221.2 | 31.2500 |       - |  481.6 KB |
| StartAndFirstRequest | adapter-specialized | 4.280 ms | 0.1067 ms | 0.0772 ms | 4.261 ms | 233.7 | 20.8333 |       - | 511.77 KB |
| StartAndFirstRequest | native              | 4.852 ms | 0.0664 ms | 0.0518 ms | 4.839 ms | 206.1 | 31.2500 |       - |  517.9 KB |
| StartAndFirstRequest | string              | 2.410 ms | 0.0493 ms | 0.0356 ms | 2.415 ms | 415.0 | 31.2500 | 15.6250 | 437.01 KB |
