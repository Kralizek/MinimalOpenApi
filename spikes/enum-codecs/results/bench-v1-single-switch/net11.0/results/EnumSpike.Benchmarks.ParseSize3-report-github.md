```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=net11.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                                           | Category   | Mean     | Error     | StdDev    | Median   | Op/s          | Ratio | RatioSD | Allocated | Alloc Ratio |
|------------------------------------------------- |----------- |---------:|----------:|----------:|---------:|--------------:|------:|--------:|----------:|------------:|
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Authored   | 7.277 ns | 0.1341 ns | 0.0969 ns | 7.248 ns | 137,424,135.6 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Authored   | 6.613 ns | 0.0677 ns | 0.0528 ns | 6.621 ns | 151,216,417.9 |  0.91 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Authored   | 1.567 ns | 0.0237 ns | 0.0185 ns | 1.568 ns | 638,171,025.1 |  0.22 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Authored   | 1.824 ns | 0.0285 ns | 0.0222 ns | 1.822 ns | 548,113,880.3 |  0.25 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Authored   | 1.074 ns | 0.0123 ns | 0.0089 ns | 1.073 ns | 930,916,834.9 |  0.15 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Authored   | 1.174 ns | 0.0127 ns | 0.0084 ns | 1.176 ns | 851,713,712.0 |  0.16 |    0.00 |         - |          NA |
|                                                  |            |          |           |           |          |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | ClrName    | 6.781 ns | 0.1791 ns | 0.1295 ns | 6.778 ns | 147,463,119.2 |  1.00 |    0.03 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | ClrName    | 8.018 ns | 0.1435 ns | 0.1121 ns | 8.024 ns | 124,711,923.9 |  1.18 |    0.03 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | ClrName    | 2.912 ns | 0.0511 ns | 0.0399 ns | 2.918 ns | 343,416,252.1 |  0.43 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | ClrName    | 2.419 ns | 0.0510 ns | 0.0398 ns | 2.414 ns | 413,335,225.4 |  0.36 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | ClrName    | 2.015 ns | 0.0623 ns | 0.0487 ns | 2.017 ns | 496,302,175.4 |  0.30 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | ClrName    | 2.300 ns | 0.0288 ns | 0.0225 ns | 2.314 ns | 434,698,512.9 |  0.34 |    0.01 |         - |          NA |
|                                                  |            |          |           |           |          |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | IgnoreCase | 6.977 ns | 0.0636 ns | 0.0497 ns | 6.972 ns | 143,335,341.9 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | IgnoreCase | 6.715 ns | 0.1293 ns | 0.1009 ns | 6.732 ns | 148,922,895.7 |  0.96 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | IgnoreCase | 9.597 ns | 0.1440 ns | 0.1125 ns | 9.633 ns | 104,202,388.5 |  1.38 |    0.02 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | IgnoreCase | 4.558 ns | 0.0690 ns | 0.0538 ns | 4.550 ns | 219,386,898.2 |  0.65 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | IgnoreCase | 8.270 ns | 0.2246 ns | 0.1624 ns | 8.336 ns | 120,914,334.0 |  1.19 |    0.02 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | IgnoreCase | 3.744 ns | 0.0469 ns | 0.0366 ns | 3.749 ns | 267,069,454.1 |  0.54 |    0.01 |         - |          NA |
|                                                  |            |          |           |           |          |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Invalid    | 7.276 ns | 0.4057 ns | 0.3167 ns | 7.226 ns | 137,437,289.7 |  1.00 |    0.06 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Invalid    | 6.865 ns | 0.1486 ns | 0.1160 ns | 6.892 ns | 145,676,244.6 |  0.95 |    0.04 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Invalid    | 5.278 ns | 0.0523 ns | 0.0408 ns | 5.289 ns | 189,451,428.7 |  0.73 |    0.03 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Invalid    | 4.022 ns | 0.1218 ns | 0.0881 ns | 4.053 ns | 248,647,748.9 |  0.55 |    0.03 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Invalid    | 4.217 ns | 0.1336 ns | 0.1043 ns | 4.175 ns | 237,122,776.3 |  0.58 |    0.03 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Invalid    | 3.382 ns | 0.0632 ns | 0.0493 ns | 3.395 ns | 295,642,653.0 |  0.47 |    0.02 |         - |          NA |
|                                                  |            |          |           |           |          |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Mixed      | 7.040 ns | 0.0591 ns | 0.0461 ns | 7.032 ns | 142,045,171.6 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Mixed      | 7.170 ns | 0.2018 ns | 0.1576 ns | 7.181 ns | 139,465,410.9 |  1.02 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Mixed      | 4.698 ns | 0.0283 ns | 0.0187 ns | 4.708 ns | 212,841,115.8 |  0.67 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Mixed      | 3.350 ns | 0.0434 ns | 0.0287 ns | 3.351 ns | 298,490,143.6 |  0.48 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Mixed      | 3.803 ns | 0.0466 ns | 0.0337 ns | 3.796 ns | 262,983,233.2 |  0.54 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Mixed      | 2.642 ns | 0.0181 ns | 0.0120 ns | 2.640 ns | 378,454,300.4 |  0.38 |    0.00 |         - |          NA |
|                                                  |            |          |           |           |          |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Ordinal    | 4.212 ns | 0.0399 ns | 0.0312 ns | 4.209 ns | 237,415,209.8 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Ordinal    | 4.223 ns | 0.0395 ns | 0.0261 ns | 4.220 ns | 236,792,242.6 |  1.00 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Ordinal    | 3.960 ns | 0.0677 ns | 0.0528 ns | 3.987 ns | 252,494,899.0 |  0.94 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Ordinal    | 3.796 ns | 0.0683 ns | 0.0533 ns | 3.800 ns | 263,460,391.4 |  0.90 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Ordinal    | 2.795 ns | 0.0309 ns | 0.0241 ns | 2.796 ns | 357,799,045.5 |  0.66 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Ordinal    | 3.072 ns | 0.0386 ns | 0.0301 ns | 3.079 ns | 325,549,147.8 |  0.73 |    0.01 |         - |          NA |
