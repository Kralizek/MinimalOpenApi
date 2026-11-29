```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=net11.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                                           | Category   | Mean       | Error      | StdDev    | Median     | Op/s          | Ratio | RatioSD | Allocated | Alloc Ratio |
|------------------------------------------------- |----------- |-----------:|-----------:|----------:|-----------:|--------------:|------:|--------:|----------:|------------:|
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Authored   | 304.755 ns |  3.3889 ns | 2.6459 ns | 304.629 ns |   3,281,324.9 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Authored   | 416.065 ns |  4.1734 ns | 3.0176 ns | 415.657 ns |   2,403,469.1 |  1.37 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Authored   |  10.540 ns |  0.0894 ns | 0.0698 ns |  10.551 ns |  94,877,009.6 |  0.03 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Authored   |  10.437 ns |  0.0357 ns | 0.0258 ns |  10.435 ns |  95,813,695.2 |  0.03 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Authored   |  10.473 ns |  0.0395 ns | 0.0285 ns |  10.475 ns |  95,480,316.7 |  0.03 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Authored   |  10.659 ns |  0.2747 ns | 0.2145 ns |  10.619 ns |  93,817,190.5 |  0.03 |    0.00 |         - |          NA |
|                                                  |            |            |            |           |            |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | ClrName    | 147.080 ns |  1.2033 ns | 0.9395 ns | 146.889 ns |   6,799,027.9 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | ClrName    | 172.678 ns |  2.6633 ns | 1.9257 ns | 173.462 ns |   5,791,128.3 |  1.17 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | ClrName    |  11.276 ns |  0.0394 ns | 0.0285 ns |  11.274 ns |  88,685,525.4 |  0.08 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | ClrName    |  11.556 ns |  0.1132 ns | 0.0819 ns |  11.568 ns |  86,534,621.0 |  0.08 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | ClrName    |  11.357 ns |  0.1528 ns | 0.1193 ns |  11.362 ns |  88,052,866.1 |  0.08 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | ClrName    |  11.759 ns |  0.1096 ns | 0.0792 ns |  11.751 ns |  85,039,352.6 |  0.08 |    0.00 |         - |          NA |
|                                                  |            |            |            |           |            |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | IgnoreCase | 304.079 ns |  5.7524 ns | 4.4911 ns | 304.441 ns |   3,288,618.7 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | IgnoreCase | 417.870 ns |  7.1149 ns | 5.5549 ns | 417.518 ns |   2,393,086.6 |  1.37 |    0.03 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | IgnoreCase |  13.681 ns |  0.1501 ns | 0.1086 ns |  13.668 ns |  73,094,010.8 |  0.05 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | IgnoreCase |  14.490 ns |  0.2693 ns | 0.1947 ns |  14.485 ns |  69,012,022.0 |  0.05 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | IgnoreCase |  14.441 ns |  0.2408 ns | 0.1880 ns |  14.491 ns |  69,245,829.9 |  0.05 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | IgnoreCase |  14.457 ns |  0.3050 ns | 0.2381 ns |  14.485 ns |  69,168,453.3 |  0.05 |    0.00 |         - |          NA |
|                                                  |            |            |            |           |            |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Invalid    | 280.694 ns |  4.0017 ns | 3.1243 ns | 280.977 ns |   3,562,603.5 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Invalid    | 414.128 ns | 11.5209 ns | 8.9948 ns | 413.681 ns |   2,414,711.7 |  1.48 |    0.03 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Invalid    |  71.499 ns |  1.2355 ns | 0.9646 ns |  71.789 ns |  13,986,200.6 |  0.25 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Invalid    | 113.516 ns |  3.1071 ns | 2.4258 ns | 113.895 ns |   8,809,333.7 |  0.40 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Invalid    |  70.610 ns |  1.1589 ns | 0.8380 ns |  70.432 ns |  14,162,246.8 |  0.25 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Invalid    | 113.061 ns |  1.7406 ns | 1.2585 ns | 113.658 ns |   8,844,807.2 |  0.40 |    0.01 |         - |          NA |
|                                                  |            |            |            |           |            |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Mixed      | 269.656 ns |  7.1625 ns | 5.5920 ns | 267.775 ns |   3,708,431.4 |  1.00 |    0.03 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Mixed      | 320.267 ns |  6.0170 ns | 4.6977 ns | 320.908 ns |   3,122,396.1 |  1.19 |    0.03 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Mixed      |  21.382 ns |  0.5925 ns | 0.4626 ns |  21.184 ns |  46,768,103.2 |  0.08 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Mixed      |  35.825 ns |  1.0782 ns | 0.8418 ns |  35.781 ns |  27,913,203.7 |  0.13 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Mixed      |  21.408 ns |  0.4334 ns | 0.3384 ns |  21.323 ns |  46,711,745.3 |  0.08 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Mixed      |  35.411 ns |  0.3032 ns | 0.2367 ns |  35.400 ns |  28,239,419.0 |  0.13 |    0.00 |         - |          NA |
|                                                  |            |            |            |           |            |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Ordinal    |   4.742 ns |  0.0499 ns | 0.0389 ns |   4.722 ns | 210,881,658.3 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Ordinal    |   4.734 ns |  0.0650 ns | 0.0508 ns |   4.719 ns | 211,222,408.4 |  1.00 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Ordinal    |   3.804 ns |  0.0601 ns | 0.0435 ns |   3.813 ns | 262,863,220.0 |  0.80 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Ordinal    |   4.033 ns |  0.0700 ns | 0.0546 ns |   4.023 ns | 247,979,940.6 |  0.85 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Ordinal    |   3.775 ns |  0.0291 ns | 0.0210 ns |   3.777 ns | 264,873,380.1 |  0.80 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Ordinal    |   3.857 ns |  0.0295 ns | 0.0230 ns |   3.852 ns | 259,282,445.6 |  0.81 |    0.01 |         - |          NA |
