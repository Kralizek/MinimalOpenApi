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
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Authored   | 14.940 ns | 0.2422 ns | 0.1891 ns | 14.966 ns |  66,936,516.8 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Authored   | 18.438 ns | 0.4138 ns | 0.3231 ns | 18.542 ns |  54,236,755.0 |  1.23 |    0.03 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Authored   |  2.394 ns | 0.0257 ns | 0.0200 ns |  2.393 ns | 417,673,146.0 |  0.16 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Authored   |  2.586 ns | 0.0264 ns | 0.0191 ns |  2.586 ns | 386,636,330.3 |  0.17 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Authored   |  2.370 ns | 0.0256 ns | 0.0200 ns |  2.367 ns | 421,938,233.4 |  0.16 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Authored   |  2.573 ns | 0.0343 ns | 0.0268 ns |  2.564 ns | 388,717,623.3 |  0.17 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | ClrName    |  9.972 ns | 0.2132 ns | 0.1542 ns |  9.911 ns | 100,277,037.2 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | ClrName    | 13.026 ns | 0.4979 ns | 0.3887 ns | 13.060 ns |  76,770,020.1 |  1.31 |    0.04 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | ClrName    |  2.554 ns | 0.0303 ns | 0.0236 ns |  2.561 ns | 391,583,437.8 |  0.26 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | ClrName    |  2.783 ns | 0.0400 ns | 0.0312 ns |  2.787 ns | 359,278,712.1 |  0.28 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | ClrName    |  2.547 ns | 0.0396 ns | 0.0262 ns |  2.558 ns | 392,679,993.4 |  0.26 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | ClrName    |  2.759 ns | 0.0161 ns | 0.0107 ns |  2.757 ns | 362,450,231.4 |  0.28 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | IgnoreCase | 14.959 ns | 0.1230 ns | 0.0814 ns | 14.989 ns |  66,850,650.8 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | IgnoreCase | 18.615 ns | 0.3481 ns | 0.2717 ns | 18.679 ns |  53,720,676.1 |  1.24 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | IgnoreCase |  6.457 ns | 0.0533 ns | 0.0385 ns |  6.477 ns | 154,863,884.0 |  0.43 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | IgnoreCase |  4.094 ns | 0.0287 ns | 0.0207 ns |  4.087 ns | 244,245,184.9 |  0.27 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | IgnoreCase |  6.436 ns | 0.0373 ns | 0.0270 ns |  6.441 ns | 155,365,110.9 |  0.43 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | IgnoreCase |  4.037 ns | 0.0437 ns | 0.0341 ns |  4.046 ns | 247,680,899.9 |  0.27 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Invalid    | 14.920 ns | 0.1691 ns | 0.1320 ns | 14.926 ns |  67,023,683.6 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Invalid    | 17.516 ns | 0.5243 ns | 0.3791 ns | 17.537 ns |  57,090,731.7 |  1.17 |    0.03 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Invalid    |  5.295 ns | 0.0541 ns | 0.0391 ns |  5.297 ns | 188,854,783.1 |  0.35 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Invalid    |  6.117 ns | 0.0424 ns | 0.0306 ns |  6.119 ns | 163,468,987.0 |  0.41 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Invalid    |  5.437 ns | 0.0482 ns | 0.0348 ns |  5.427 ns | 183,912,790.1 |  0.36 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Invalid    |  6.152 ns | 0.0926 ns | 0.0723 ns |  6.174 ns | 162,561,668.5 |  0.41 |    0.01 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Mixed      | 13.320 ns | 0.1879 ns | 0.1358 ns | 13.316 ns |  75,077,497.2 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Mixed      | 16.340 ns | 0.8156 ns | 0.6367 ns | 16.532 ns |  61,199,951.1 |  1.23 |    0.05 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Mixed      |  4.067 ns | 0.0606 ns | 0.0473 ns |  4.083 ns | 245,861,917.9 |  0.31 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Mixed      |  4.215 ns | 0.0660 ns | 0.0515 ns |  4.226 ns | 237,259,892.1 |  0.32 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Mixed      |  4.138 ns | 0.0770 ns | 0.0601 ns |  4.142 ns | 241,654,312.3 |  0.31 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Mixed      |  4.215 ns | 0.0416 ns | 0.0325 ns |  4.216 ns | 237,241,895.3 |  0.32 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Ordinal    |  4.443 ns | 0.1146 ns | 0.0895 ns |  4.426 ns | 225,084,746.1 |  1.00 |    0.03 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Ordinal    |  4.410 ns | 0.0761 ns | 0.0594 ns |  4.416 ns | 226,758,048.5 |  0.99 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Ordinal    |  4.436 ns | 0.0919 ns | 0.0664 ns |  4.442 ns | 225,451,239.9 |  1.00 |    0.02 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Ordinal    |  4.683 ns | 0.0741 ns | 0.0579 ns |  4.682 ns | 213,560,170.5 |  1.05 |    0.02 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Ordinal    |  4.581 ns | 0.0732 ns | 0.0529 ns |  4.576 ns | 218,291,139.3 |  1.03 |    0.02 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Ordinal    |  4.679 ns | 0.0860 ns | 0.0672 ns |  4.687 ns | 213,733,867.0 |  1.05 |    0.02 |         - |          NA |
