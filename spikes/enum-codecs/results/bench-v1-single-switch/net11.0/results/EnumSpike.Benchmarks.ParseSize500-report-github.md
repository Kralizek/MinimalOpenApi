```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=net11.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                                           | Category   | Mean         | Error      | StdDev     | Median       | Op/s          | Ratio  | RatioSD | Allocated | Alloc Ratio |
|------------------------------------------------- |----------- |-------------:|-----------:|-----------:|-------------:|--------------:|-------:|--------:|----------:|------------:|
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Authored   |   293.718 ns |  7.9827 ns |  5.7720 ns |   293.160 ns |   3,404,624.0 |   1.00 |    0.03 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Authored   |   409.162 ns | 10.8356 ns |  7.8348 ns |   407.460 ns |   2,444,018.0 |   1.39 |    0.04 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Authored   |   581.656 ns |  9.8345 ns |  6.5049 ns |   581.151 ns |   1,719,228.4 |   1.98 |    0.04 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Authored   |   587.621 ns |  4.3550 ns |  3.4001 ns |   587.631 ns |   1,701,778.0 |   2.00 |    0.04 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Authored   |   589.902 ns |  4.1340 ns |  3.2275 ns |   589.427 ns |   1,695,196.9 |   2.01 |    0.04 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Authored   |   576.919 ns |  7.3426 ns |  5.3092 ns |   577.149 ns |   1,733,344.2 |   1.96 |    0.04 |         - |          NA |
|                                                  |            |              |            |            |              |               |        |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | ClrName    |   139.817 ns |  1.4818 ns |  1.0714 ns |   139.864 ns |   7,152,186.6 |   1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | ClrName    |   169.464 ns |  3.5049 ns |  2.7364 ns |   170.123 ns |   5,900,956.7 |   1.21 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | ClrName    |   596.332 ns | 10.3259 ns |  8.0618 ns |   596.549 ns |   1,676,919.2 |   4.27 |    0.06 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | ClrName    |   584.690 ns |  7.0127 ns |  5.4751 ns |   585.856 ns |   1,710,307.1 |   4.18 |    0.05 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | ClrName    |   598.831 ns | 16.6771 ns | 11.0309 ns |   596.209 ns |   1,669,920.8 |   4.28 |    0.08 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | ClrName    |   585.778 ns |  4.7611 ns |  3.4426 ns |   585.265 ns |   1,707,132.7 |   4.19 |    0.04 |         - |          NA |
|                                                  |            |              |            |            |              |               |        |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | IgnoreCase |   290.865 ns |  4.6196 ns |  3.6067 ns |   290.408 ns |   3,438,024.4 |   1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | IgnoreCase |   400.325 ns |  5.5256 ns |  4.3140 ns |   401.343 ns |   2,497,968.8 |   1.38 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | IgnoreCase | 1,150.500 ns | 17.1756 ns | 13.4096 ns | 1,154.960 ns |     869,187.0 |   3.96 |    0.06 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | IgnoreCase | 1,135.019 ns | 12.2839 ns |  8.8821 ns | 1,134.984 ns |     881,042.7 |   3.90 |    0.06 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | IgnoreCase | 1,138.144 ns | 10.3166 ns |  7.4596 ns | 1,140.348 ns |     878,623.3 |   3.91 |    0.05 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | IgnoreCase | 1,155.965 ns | 11.3900 ns |  8.2357 ns | 1,160.766 ns |     865,078.3 |   3.97 |    0.05 |         - |          NA |
|                                                  |            |              |            |            |              |               |        |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Invalid    |   280.026 ns |  4.6453 ns |  3.3589 ns |   280.572 ns |   3,571,094.9 |   1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Invalid    |   369.924 ns |  6.3128 ns |  4.9286 ns |   369.721 ns |   2,703,258.8 |   1.32 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Invalid    | 1,329.426 ns | 42.9403 ns | 33.5249 ns | 1,339.448 ns |     752,204.1 |   4.75 |    0.13 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Invalid    | 1,340.901 ns | 28.9946 ns | 20.9650 ns | 1,342.900 ns |     745,767.0 |   4.79 |    0.09 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Invalid    | 1,290.716 ns | 11.1993 ns |  8.0978 ns | 1,288.499 ns |     774,763.7 |   4.61 |    0.06 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Invalid    | 1,335.880 ns | 19.6928 ns | 14.2392 ns | 1,326.528 ns |     748,570.4 |   4.77 |    0.07 |         - |          NA |
|                                                  |            |              |            |            |              |               |        |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Mixed      |   265.465 ns |  5.4741 ns |  4.2738 ns |   265.461 ns |   3,766,967.9 |   1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Mixed      |   330.225 ns |  5.3526 ns |  3.5404 ns |   329.935 ns |   3,028,234.3 |   1.24 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Mixed      |   859.008 ns | 16.9454 ns | 13.2299 ns |   858.323 ns |   1,164,133.8 |   3.24 |    0.07 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Mixed      |   890.302 ns | 10.5915 ns |  7.6583 ns |   890.791 ns |   1,123,214.3 |   3.35 |    0.06 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Mixed      |   864.828 ns | 11.4908 ns |  8.9712 ns |   868.970 ns |   1,156,299.0 |   3.26 |    0.06 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Mixed      |   882.571 ns |  9.0745 ns |  7.0847 ns |   885.970 ns |   1,133,053.6 |   3.33 |    0.06 |         - |          NA |
|                                                  |            |              |            |            |              |               |        |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Ordinal    |     4.888 ns |  0.0356 ns |  0.0278 ns |     4.884 ns | 204,597,549.8 |   1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Ordinal    |     4.852 ns |  0.0395 ns |  0.0308 ns |     4.862 ns | 206,102,395.8 |   0.99 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Ordinal    | 1,101.686 ns | 12.1214 ns |  8.7646 ns | 1,103.914 ns |     907,699.4 | 225.41 |    2.11 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Ordinal    | 1,116.714 ns | 17.8511 ns | 13.9369 ns | 1,117.107 ns |     895,484.4 | 228.48 |    3.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Ordinal    | 1,098.461 ns |  9.8088 ns |  7.6581 ns | 1,100.139 ns |     910,364.5 | 224.75 |    1.94 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Ordinal    | 1,112.112 ns | 11.4824 ns |  8.3025 ns | 1,115.143 ns |     899,189.9 | 227.54 |    2.05 |         - |          NA |
