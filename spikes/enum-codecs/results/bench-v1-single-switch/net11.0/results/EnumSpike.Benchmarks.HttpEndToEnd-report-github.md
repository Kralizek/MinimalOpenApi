```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=net11.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                | Strategy            | Mean      | Error      | StdDev     | Median    | Op/s      | Gen0   | Allocated |
|---------------------- |-------------------- |----------:|-----------:|-----------:|----------:|----------:|-------:|----------:|
| GetWithEnumParameters | adapter-generic     | 30.634 μs | 18.2081 μs | 14.2157 μs | 31.087 μs |  32,643.6 | 1.0081 |  13.22 KB |
| GetWithEnumParameters | adapter-shim        |  9.115 μs |  0.8206 μs |  0.5427 μs |  8.964 μs | 109,713.0 | 1.0187 |   13.3 KB |
| GetWithEnumParameters | adapter-specialized | 25.416 μs |  2.8069 μs |  2.1914 μs | 25.798 μs |  39,345.1 | 0.9812 |  13.47 KB |
| GetWithEnumParameters | native              | 23.658 μs |  3.0439 μs |  2.3765 μs | 23.939 μs |  42,268.6 | 1.0324 |  13.21 KB |
| GetWithEnumParameters | string              | 25.575 μs |  3.7063 μs |  2.8936 μs | 26.389 μs |  39,101.2 | 0.9273 |  13.34 KB |
