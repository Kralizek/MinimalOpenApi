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
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Authored   | 15.001 ns | 0.1735 ns | 0.1255 ns | 14.976 ns |  66,660,650.4 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Authored   | 22.271 ns | 0.4574 ns | 0.3307 ns | 22.185 ns |  44,900,636.2 |  1.48 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Authored   |  2.576 ns | 0.0300 ns | 0.0198 ns |  2.583 ns | 388,175,895.1 |  0.17 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Authored   |  2.325 ns | 0.0242 ns | 0.0175 ns |  2.323 ns | 430,173,690.7 |  0.15 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Authored   |  2.530 ns | 0.0350 ns | 0.0253 ns |  2.525 ns | 395,319,363.1 |  0.17 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Authored   |  2.354 ns | 0.0172 ns | 0.0125 ns |  2.357 ns | 424,834,095.9 |  0.16 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | ClrName    | 10.444 ns | 0.1829 ns | 0.1323 ns | 10.480 ns |  95,752,505.6 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | ClrName    | 15.746 ns | 0.3296 ns | 0.2573 ns | 15.782 ns |  63,510,167.1 |  1.51 |    0.03 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | ClrName    |  2.798 ns | 0.0214 ns | 0.0155 ns |  2.795 ns | 357,413,818.3 |  0.27 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | ClrName    |  2.609 ns | 0.0229 ns | 0.0179 ns |  2.608 ns | 383,234,661.4 |  0.25 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | ClrName    |  2.760 ns | 0.0218 ns | 0.0158 ns |  2.759 ns | 362,335,669.2 |  0.26 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | ClrName    |  2.586 ns | 0.0220 ns | 0.0159 ns |  2.581 ns | 386,770,252.3 |  0.25 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | IgnoreCase | 14.882 ns | 0.1984 ns | 0.1549 ns | 14.885 ns |  67,193,987.6 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | IgnoreCase | 22.061 ns | 0.2741 ns | 0.1982 ns | 22.090 ns |  45,328,304.7 |  1.48 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | IgnoreCase |  8.157 ns | 0.1178 ns | 0.0851 ns |  8.156 ns | 122,587,142.4 |  0.55 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | IgnoreCase |  4.042 ns | 0.0418 ns | 0.0276 ns |  4.043 ns | 247,431,727.8 |  0.27 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | IgnoreCase |  8.039 ns | 0.1106 ns | 0.0863 ns |  8.027 ns | 124,387,554.1 |  0.54 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | IgnoreCase |  3.989 ns | 0.0507 ns | 0.0396 ns |  3.976 ns | 250,678,736.2 |  0.27 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Invalid    | 15.202 ns | 0.2427 ns | 0.1895 ns | 15.137 ns |  65,780,598.3 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Invalid    | 22.956 ns | 0.1728 ns | 0.1249 ns | 22.955 ns |  43,561,808.2 |  1.51 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Invalid    |  6.317 ns | 0.0494 ns | 0.0386 ns |  6.316 ns | 158,315,157.8 |  0.42 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Invalid    |  6.809 ns | 0.1111 ns | 0.0735 ns |  6.832 ns | 146,871,420.7 |  0.45 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Invalid    |  6.345 ns | 0.1642 ns | 0.1282 ns |  6.301 ns | 157,603,159.8 |  0.42 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Invalid    |  6.713 ns | 0.0512 ns | 0.0399 ns |  6.702 ns | 148,964,226.9 |  0.44 |    0.01 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Mixed      | 13.414 ns | 0.2373 ns | 0.1716 ns | 13.432 ns |  74,547,982.0 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Mixed      | 18.576 ns | 0.1945 ns | 0.1287 ns | 18.540 ns |  53,833,558.9 |  1.38 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Mixed      |  4.685 ns | 0.1118 ns | 0.0808 ns |  4.689 ns | 213,462,668.5 |  0.35 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Mixed      |  4.247 ns | 0.0507 ns | 0.0366 ns |  4.258 ns | 235,457,199.5 |  0.32 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Mixed      |  4.656 ns | 0.0797 ns | 0.0622 ns |  4.665 ns | 214,765,561.6 |  0.35 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Mixed      |  4.178 ns | 0.0524 ns | 0.0379 ns |  4.167 ns | 239,338,201.9 |  0.31 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Ordinal    |  4.246 ns | 0.0475 ns | 0.0370 ns |  4.239 ns | 235,489,496.9 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Ordinal    |  4.484 ns | 0.1271 ns | 0.0993 ns |  4.471 ns | 223,033,933.8 |  1.06 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Ordinal    |  4.725 ns | 0.0488 ns | 0.0353 ns |  4.730 ns | 211,644,791.5 |  1.11 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Ordinal    |  4.534 ns | 0.0422 ns | 0.0305 ns |  4.519 ns | 220,556,766.6 |  1.07 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Ordinal    |  4.725 ns | 0.0639 ns | 0.0462 ns |  4.712 ns | 211,638,522.2 |  1.11 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Ordinal    |  4.489 ns | 0.0423 ns | 0.0306 ns |  4.496 ns | 222,761,166.1 |  1.06 |    0.01 |         - |          NA |
