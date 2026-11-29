```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=net11.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                                           | Category   | Mean      | Error     | StdDev    | Median    | Op/s          | Ratio | RatioSD | Allocated | Alloc Ratio |
|------------------------------------------------- |----------- |----------:|----------:|----------:|----------:|--------------:|------:|--------:|----------:|------------:|
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Authored   | 86.844 ns | 0.6153 ns | 0.4449 ns | 86.998 ns |  11,514,871.7 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Authored   | 89.041 ns | 2.5346 ns | 1.9788 ns | 89.040 ns |  11,230,783.5 |  1.03 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Authored   |  9.051 ns | 0.0576 ns | 0.0416 ns |  9.044 ns | 110,485,478.0 |  0.10 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Authored   |  9.239 ns | 0.1086 ns | 0.0848 ns |  9.260 ns | 108,231,662.9 |  0.11 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Authored   |  9.367 ns | 0.0978 ns | 0.0707 ns |  9.375 ns | 106,762,807.9 |  0.11 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Authored   |  9.238 ns | 0.1310 ns | 0.1023 ns |  9.228 ns | 108,246,287.7 |  0.11 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | ClrName    | 42.387 ns | 0.6562 ns | 0.5123 ns | 42.538 ns |  23,591,924.9 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | ClrName    | 30.526 ns | 0.7374 ns | 0.5758 ns | 30.625 ns |  32,759,112.7 |  0.72 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | ClrName    |  9.528 ns | 0.1036 ns | 0.0809 ns |  9.552 ns | 104,954,179.1 |  0.22 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | ClrName    |  9.557 ns | 0.1061 ns | 0.0828 ns |  9.589 ns | 104,633,992.7 |  0.23 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | ClrName    |  9.378 ns | 0.0836 ns | 0.0605 ns |  9.381 ns | 106,627,842.8 |  0.22 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | ClrName    |  9.688 ns | 0.0792 ns | 0.0618 ns |  9.677 ns | 103,217,461.2 |  0.23 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | IgnoreCase | 87.001 ns | 0.6940 ns | 0.5018 ns | 87.005 ns |  11,494,142.5 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | IgnoreCase | 91.283 ns | 3.4102 ns | 2.6625 ns | 90.531 ns |  10,954,999.4 |  1.05 |    0.03 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | IgnoreCase |  9.803 ns | 0.2025 ns | 0.1581 ns |  9.781 ns | 102,014,046.4 |  0.11 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | IgnoreCase |  9.948 ns | 0.1311 ns | 0.1023 ns |  9.931 ns | 100,517,817.2 |  0.11 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | IgnoreCase | 10.013 ns | 0.1625 ns | 0.1175 ns | 10.003 ns |  99,866,896.9 |  0.12 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | IgnoreCase | 10.369 ns | 0.1743 ns | 0.1361 ns | 10.329 ns |  96,439,887.9 |  0.12 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Invalid    | 87.907 ns | 0.8296 ns | 0.5999 ns | 87.857 ns |  11,375,708.4 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Invalid    | 89.116 ns | 1.4861 ns | 1.1603 ns | 89.324 ns |  11,221,366.2 |  1.01 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Invalid    | 17.053 ns | 0.0794 ns | 0.0525 ns | 17.057 ns |  58,639,439.3 |  0.19 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Invalid    | 23.960 ns | 0.2218 ns | 0.1732 ns | 23.860 ns |  41,735,540.9 |  0.27 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Invalid    | 17.418 ns | 0.2569 ns | 0.1858 ns | 17.400 ns |  57,411,975.9 |  0.20 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Invalid    | 24.542 ns | 0.2819 ns | 0.2201 ns | 24.476 ns |  40,746,405.3 |  0.28 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Mixed      | 66.282 ns | 0.3102 ns | 0.2422 ns | 66.275 ns |  15,087,109.0 |  1.00 |    0.00 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Mixed      | 62.978 ns | 1.4976 ns | 1.1692 ns | 62.730 ns |  15,878,518.0 |  0.95 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Mixed      | 10.325 ns | 0.1160 ns | 0.0906 ns | 10.311 ns |  96,854,769.9 |  0.16 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Mixed      | 10.871 ns | 0.1465 ns | 0.1144 ns | 10.856 ns |  91,989,340.8 |  0.16 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Mixed      | 10.322 ns | 0.0563 ns | 0.0335 ns | 10.336 ns |  96,878,293.8 |  0.16 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Mixed      | 11.212 ns | 0.0496 ns | 0.0359 ns | 11.199 ns |  89,191,998.2 |  0.17 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Ordinal    |  4.595 ns | 0.0374 ns | 0.0271 ns |  4.601 ns | 217,641,745.9 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Ordinal    |  4.498 ns | 0.0463 ns | 0.0362 ns |  4.492 ns | 222,296,814.5 |  0.98 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Ordinal    |  2.515 ns | 0.0295 ns | 0.0230 ns |  2.510 ns | 397,611,288.8 |  0.55 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Ordinal    |  2.825 ns | 0.0669 ns | 0.0522 ns |  2.827 ns | 353,966,912.9 |  0.61 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Ordinal    |  2.875 ns | 0.0529 ns | 0.0413 ns |  2.883 ns | 347,832,471.1 |  0.63 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Ordinal    |  2.832 ns | 0.0741 ns | 0.0578 ns |  2.830 ns | 353,114,561.2 |  0.62 |    0.01 |         - |          NA |
