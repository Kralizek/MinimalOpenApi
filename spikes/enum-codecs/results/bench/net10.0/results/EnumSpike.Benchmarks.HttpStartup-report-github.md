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
| StartAndFirstRequest | adapter-generic     | 4.252 ms | 0.3305 ms | 0.2390 ms | 4.219 ms | 235.2 | 31.2500 |       - | 472.15 KB |
| StartAndFirstRequest | adapter-shim        | 4.683 ms | 0.1155 ms | 0.0835 ms | 4.708 ms | 213.5 | 31.2500 |       - | 468.13 KB |
| StartAndFirstRequest | adapter-specialized | 4.958 ms | 0.3697 ms | 0.2886 ms | 4.865 ms | 201.7 | 31.2500 |       - | 501.99 KB |
| StartAndFirstRequest | native              | 5.382 ms | 0.2671 ms | 0.1931 ms | 5.362 ms | 185.8 | 31.2500 |       - | 505.97 KB |
| StartAndFirstRequest | string              | 2.662 ms | 0.1656 ms | 0.1293 ms | 2.669 ms | 375.7 | 31.2500 | 15.6250 | 425.26 KB |
