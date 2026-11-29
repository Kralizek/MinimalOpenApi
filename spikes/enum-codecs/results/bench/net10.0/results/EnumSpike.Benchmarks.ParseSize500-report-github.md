```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=net10.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                                           | Category   | Mean       | Error     | StdDev    | Median     | Op/s          | Ratio | RatioSD | Allocated | Alloc Ratio |
|------------------------------------------------- |----------- |-----------:|----------:|----------:|-----------:|--------------:|------:|--------:|----------:|------------:|
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Authored   | 345.935 ns | 5.1135 ns | 3.6974 ns | 345.406 ns |   2,890,718.4 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Authored   | 415.456 ns | 5.1967 ns | 4.0572 ns | 416.332 ns |   2,406,995.2 |  1.20 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Authored   |  11.088 ns | 0.0882 ns | 0.0638 ns |  11.108 ns |  90,186,339.7 |  0.03 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Authored   |  11.111 ns | 0.0695 ns | 0.0503 ns |  11.126 ns |  90,001,884.2 |  0.03 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Authored   |  11.134 ns | 0.0654 ns | 0.0432 ns |  11.155 ns |  89,817,743.9 |  0.03 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Authored   |  11.130 ns | 0.1598 ns | 0.1155 ns |  11.169 ns |  89,845,829.2 |  0.03 |    0.00 |         - |          NA |
|                                                  |            |            |           |           |            |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | ClrName    | 140.970 ns | 2.6026 ns | 1.8818 ns | 141.058 ns |   7,093,683.2 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | ClrName    | 194.010 ns | 1.9514 ns | 1.5235 ns | 194.169 ns |   5,154,383.9 |  1.38 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | ClrName    |  11.807 ns | 0.0843 ns | 0.0658 ns |  11.778 ns |  84,697,695.1 |  0.08 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | ClrName    |  11.717 ns | 0.0796 ns | 0.0622 ns |  11.695 ns |  85,342,594.3 |  0.08 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | ClrName    |  11.622 ns | 0.0943 ns | 0.0682 ns |  11.635 ns |  86,041,416.8 |  0.08 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | ClrName    |  11.717 ns | 0.1805 ns | 0.1409 ns |  11.670 ns |  85,348,008.8 |  0.08 |    0.00 |         - |          NA |
|                                                  |            |            |           |           |            |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | IgnoreCase | 338.651 ns | 8.7923 ns | 5.8156 ns | 338.201 ns |   2,952,895.2 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | IgnoreCase | 414.898 ns | 6.7081 ns | 5.2373 ns | 412.692 ns |   2,410,233.1 |  1.23 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | IgnoreCase |  16.018 ns | 0.2302 ns | 0.1523 ns |  16.027 ns |  62,429,748.9 |  0.05 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | IgnoreCase |  16.276 ns | 0.1619 ns | 0.1071 ns |  16.281 ns |  61,441,997.9 |  0.05 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | IgnoreCase |  16.019 ns | 0.2340 ns | 0.1827 ns |  15.967 ns |  62,425,334.9 |  0.05 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | IgnoreCase |  16.642 ns | 0.3059 ns | 0.2388 ns |  16.655 ns |  60,090,222.8 |  0.05 |    0.00 |         - |          NA |
|                                                  |            |            |           |           |            |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Invalid    | 328.551 ns | 4.5906 ns | 3.3193 ns | 328.773 ns |   3,043,671.0 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Invalid    | 419.145 ns | 6.5653 ns | 4.3425 ns | 418.424 ns |   2,385,807.3 |  1.28 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Invalid    |  99.704 ns | 2.4138 ns | 1.7453 ns |  98.998 ns |  10,029,707.3 |  0.30 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Invalid    | 138.622 ns | 2.0506 ns | 1.4827 ns | 138.074 ns |   7,213,836.4 |  0.42 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Invalid    | 102.876 ns | 1.8053 ns | 1.3053 ns | 103.255 ns |   9,720,439.7 |  0.31 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Invalid    | 136.823 ns | 1.1593 ns | 0.7668 ns | 136.603 ns |   7,308,687.3 |  0.42 |    0.00 |         - |          NA |
|                                                  |            |            |           |           |            |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Mixed      | 277.598 ns | 3.8912 ns | 3.0380 ns | 277.935 ns |   3,602,325.5 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Mixed      | 347.569 ns | 7.5990 ns | 5.9328 ns | 347.179 ns |   2,877,129.5 |  1.25 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Mixed      |  31.031 ns | 1.1987 ns | 0.9359 ns |  31.240 ns |  32,226,040.4 |  0.11 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Mixed      |  43.484 ns | 1.3359 ns | 1.0430 ns |  43.418 ns |  22,996,919.2 |  0.16 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Mixed      |  30.195 ns | 1.4939 ns | 1.1663 ns |  30.297 ns |  33,117,745.5 |  0.11 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Mixed      |  43.980 ns | 2.0041 ns | 1.5647 ns |  43.586 ns |  22,737,705.1 |  0.16 |    0.01 |         - |          NA |
|                                                  |            |            |           |           |            |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Ordinal    |   4.894 ns | 0.1285 ns | 0.1003 ns |   4.883 ns | 204,352,260.8 |  1.00 |    0.03 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Ordinal    |   4.792 ns | 0.0747 ns | 0.0540 ns |   4.806 ns | 208,702,692.9 |  0.98 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Ordinal    |   4.527 ns | 0.0339 ns | 0.0265 ns |   4.520 ns | 220,919,024.9 |  0.93 |    0.02 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Ordinal    |   4.268 ns | 0.0416 ns | 0.0275 ns |   4.279 ns | 234,311,738.9 |  0.87 |    0.02 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Ordinal    |   4.407 ns | 0.0531 ns | 0.0414 ns |   4.410 ns | 226,932,827.3 |  0.90 |    0.02 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Ordinal    |   4.168 ns | 0.0311 ns | 0.0243 ns |   4.169 ns | 239,925,055.7 |  0.85 |    0.02 |         - |          NA |
