```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=net11.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method               | Strategy            | Mean     | Error     | StdDev    | Median   | Op/s  | Gen0    | Allocated |
|--------------------- |-------------------- |---------:|----------:|----------:|---------:|------:|--------:|----------:|
| StartAndFirstRequest | adapter-generic     | 5.573 ms | 0.8386 ms | 0.6547 ms | 5.308 ms | 179.4 | 31.2500 | 524.85 KB |
| StartAndFirstRequest | adapter-shim        | 6.321 ms | 0.7309 ms | 0.5706 ms | 6.428 ms | 158.2 | 31.2500 | 520.38 KB |
| StartAndFirstRequest | adapter-specialized | 5.691 ms | 0.4283 ms | 0.3097 ms | 5.544 ms | 175.7 | 31.2500 | 554.36 KB |
| StartAndFirstRequest | native              | 6.168 ms | 0.2584 ms | 0.1709 ms | 6.148 ms | 162.1 | 31.2500 | 558.13 KB |
| StartAndFirstRequest | string              | 3.001 ms | 0.1076 ms | 0.0778 ms | 2.995 ms | 333.3 | 20.8333 | 477.62 KB |
