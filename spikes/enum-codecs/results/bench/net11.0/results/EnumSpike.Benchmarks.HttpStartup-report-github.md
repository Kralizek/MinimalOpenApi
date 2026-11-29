```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=net11.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method               | Strategy            | Mean     | Error     | StdDev    | Median   | Op/s  | Gen0    | Gen1    | Allocated |
|--------------------- |-------------------- |---------:|----------:|----------:|---------:|------:|--------:|--------:|----------:|
| StartAndFirstRequest | adapter-generic     | 4.937 ms | 0.1822 ms | 0.1205 ms | 4.962 ms | 202.5 | 31.2500 |       - | 495.74 KB |
| StartAndFirstRequest | adapter-shim        | 5.583 ms | 0.2248 ms | 0.1487 ms | 5.538 ms | 179.1 | 31.2500 |       - | 492.77 KB |
| StartAndFirstRequest | adapter-specialized | 5.920 ms | 0.8217 ms | 0.6415 ms | 5.698 ms | 168.9 | 31.2500 |       - | 526.61 KB |
| StartAndFirstRequest | native              | 6.274 ms | 0.3202 ms | 0.2315 ms | 6.193 ms | 159.4 | 31.2500 |       - | 529.86 KB |
| StartAndFirstRequest | string              | 2.937 ms | 0.1025 ms | 0.0741 ms | 2.918 ms | 340.5 | 31.2500 | 15.6250 | 449.01 KB |
