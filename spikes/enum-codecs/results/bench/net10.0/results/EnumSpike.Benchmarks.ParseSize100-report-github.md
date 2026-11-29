```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=net10.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                                           | Category   | Mean      | Error     | StdDev    | Median    | Op/s          | Ratio | RatioSD | Allocated | Alloc Ratio |
|------------------------------------------------- |----------- |----------:|----------:|----------:|----------:|--------------:|------:|--------:|----------:|------------:|
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Authored   | 83.422 ns | 0.3934 ns | 0.3071 ns | 83.507 ns |  11,987,187.9 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Authored   | 88.642 ns | 0.9215 ns | 0.7194 ns | 88.696 ns |  11,281,368.5 |  1.06 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Authored   |  9.406 ns | 0.0706 ns | 0.0551 ns |  9.427 ns | 106,317,772.3 |  0.11 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Authored   |  9.612 ns | 0.0798 ns | 0.0623 ns |  9.602 ns | 104,034,858.6 |  0.12 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Authored   |  9.488 ns | 0.0708 ns | 0.0553 ns |  9.506 ns | 105,392,266.8 |  0.11 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Authored   |  9.479 ns | 0.0568 ns | 0.0443 ns |  9.496 ns | 105,492,703.0 |  0.11 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | ClrName    | 37.973 ns | 0.6792 ns | 0.5303 ns | 37.812 ns |  26,334,391.6 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | ClrName    | 44.360 ns | 0.3697 ns | 0.2200 ns | 44.451 ns |  22,542,931.5 |  1.17 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | ClrName    |  9.794 ns | 0.1121 ns | 0.0875 ns |  9.796 ns | 102,101,092.3 |  0.26 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | ClrName    |  9.455 ns | 0.0870 ns | 0.0576 ns |  9.456 ns | 105,764,268.5 |  0.25 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | ClrName    |  9.994 ns | 0.1304 ns | 0.1018 ns |  9.988 ns | 100,061,971.2 |  0.26 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | ClrName    |  9.578 ns | 0.1452 ns | 0.1133 ns |  9.592 ns | 104,405,619.7 |  0.25 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | IgnoreCase | 83.042 ns | 1.1346 ns | 0.8204 ns | 82.942 ns |  12,042,068.5 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | IgnoreCase | 87.200 ns | 1.9536 ns | 1.5252 ns | 86.627 ns |  11,467,932.2 |  1.05 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | IgnoreCase | 10.749 ns | 0.1333 ns | 0.1041 ns | 10.761 ns |  93,030,299.2 |  0.13 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | IgnoreCase | 10.600 ns | 0.0846 ns | 0.0661 ns | 10.607 ns |  94,336,584.6 |  0.13 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | IgnoreCase | 10.255 ns | 0.1311 ns | 0.0948 ns | 10.242 ns |  97,515,442.6 |  0.12 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | IgnoreCase | 10.716 ns | 0.1283 ns | 0.0849 ns | 10.735 ns |  93,321,619.9 |  0.13 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Invalid    | 80.357 ns | 2.7804 ns | 2.1707 ns | 80.155 ns |  12,444,392.6 |  1.00 |    0.04 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Invalid    | 94.923 ns | 4.0254 ns | 2.9107 ns | 94.075 ns |  10,534,872.8 |  1.18 |    0.05 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Invalid    | 21.941 ns | 0.5489 ns | 0.3969 ns | 21.877 ns |  45,577,156.7 |  0.27 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Invalid    | 29.455 ns | 0.2841 ns | 0.2054 ns | 29.422 ns |  33,950,396.6 |  0.37 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Invalid    | 21.956 ns | 0.7904 ns | 0.6171 ns | 21.632 ns |  45,545,030.5 |  0.27 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Invalid    | 29.631 ns | 0.9273 ns | 0.6705 ns | 29.425 ns |  33,748,878.3 |  0.37 |    0.01 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Mixed      | 62.930 ns | 0.4539 ns | 0.3282 ns | 62.948 ns |  15,890,729.0 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Mixed      | 67.548 ns | 1.0078 ns | 0.6666 ns | 67.666 ns |  14,804,280.9 |  1.07 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Mixed      | 11.254 ns | 0.1280 ns | 0.0999 ns | 11.232 ns |  88,854,857.7 |  0.18 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Mixed      | 12.021 ns | 0.1236 ns | 0.0894 ns | 12.012 ns |  83,190,156.5 |  0.19 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Mixed      | 11.172 ns | 0.1337 ns | 0.0967 ns | 11.150 ns |  89,512,385.7 |  0.18 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Mixed      | 11.836 ns | 0.1264 ns | 0.0914 ns | 11.837 ns |  84,490,674.9 |  0.19 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Ordinal    |  4.403 ns | 0.0615 ns | 0.0445 ns |  4.409 ns | 227,107,595.1 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Ordinal    |  4.406 ns | 0.0260 ns | 0.0188 ns |  4.406 ns | 226,984,237.8 |  1.00 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Ordinal    |  2.694 ns | 0.0202 ns | 0.0158 ns |  2.698 ns | 371,162,474.5 |  0.61 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Ordinal    |  2.887 ns | 0.0163 ns | 0.0118 ns |  2.889 ns | 346,434,777.0 |  0.66 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Ordinal    |  2.679 ns | 0.0222 ns | 0.0174 ns |  2.682 ns | 373,315,190.4 |  0.61 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Ordinal    |  2.901 ns | 0.0293 ns | 0.0212 ns |  2.902 ns | 344,765,485.2 |  0.66 |    0.01 |         - |          NA |
