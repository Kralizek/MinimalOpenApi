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
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Authored   | 62.187 ns | 0.3406 ns | 0.2253 ns | 62.122 ns |  16,080,471.5 |  1.00 |    0.00 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Authored   | 86.126 ns | 0.9625 ns | 0.7514 ns | 86.225 ns |  11,610,920.8 |  1.38 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Authored   | 20.315 ns | 0.2357 ns | 0.1840 ns | 20.297 ns |  49,225,905.6 |  0.33 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Authored   | 20.700 ns | 0.1849 ns | 0.1443 ns | 20.779 ns |  48,308,271.6 |  0.33 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Authored   | 20.185 ns | 0.2483 ns | 0.1795 ns | 20.277 ns |  49,542,100.9 |  0.32 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Authored   | 20.015 ns | 0.4784 ns | 0.3735 ns | 19.918 ns |  49,962,814.4 |  0.32 |    0.01 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | ClrName    | 25.743 ns | 0.3645 ns | 0.2636 ns | 25.806 ns |  38,844,983.4 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | ClrName    | 39.093 ns | 0.4514 ns | 0.3524 ns | 39.016 ns |  25,580,248.5 |  1.52 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | ClrName    | 21.401 ns | 0.2155 ns | 0.1426 ns | 21.462 ns |  46,726,791.4 |  0.83 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | ClrName    | 21.487 ns | 0.2104 ns | 0.1521 ns | 21.468 ns |  46,540,773.9 |  0.83 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | ClrName    | 21.330 ns | 0.3685 ns | 0.2877 ns | 21.240 ns |  46,882,265.3 |  0.83 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | ClrName    | 21.276 ns | 0.4214 ns | 0.3290 ns | 21.379 ns |  47,001,140.1 |  0.83 |    0.01 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | IgnoreCase | 62.330 ns | 1.7689 ns | 1.3810 ns | 62.472 ns |  16,043,714.8 |  1.00 |    0.03 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | IgnoreCase | 85.669 ns | 1.1768 ns | 0.9188 ns | 85.910 ns |  11,672,863.7 |  1.38 |    0.03 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | IgnoreCase | 35.941 ns | 0.3995 ns | 0.3119 ns | 35.876 ns |  27,823,465.7 |  0.58 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | IgnoreCase | 33.688 ns | 0.5081 ns | 0.3967 ns | 33.698 ns |  29,683,941.2 |  0.54 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | IgnoreCase | 36.304 ns | 0.2603 ns | 0.1882 ns | 36.276 ns |  27,544,854.8 |  0.58 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | IgnoreCase | 33.507 ns | 0.4240 ns | 0.3310 ns | 33.507 ns |  29,844,536.5 |  0.54 |    0.01 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Invalid    | 62.020 ns | 1.0020 ns | 0.7823 ns | 62.064 ns |  16,123,848.2 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Invalid    | 91.545 ns | 1.8603 ns | 1.4524 ns | 91.571 ns |  10,923,611.5 |  1.48 |    0.03 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Invalid    | 52.913 ns | 0.5980 ns | 0.4669 ns | 52.944 ns |  18,898,892.6 |  0.85 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Invalid    | 58.129 ns | 1.4849 ns | 1.0737 ns | 58.441 ns |  17,203,226.1 |  0.94 |    0.02 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Invalid    | 52.552 ns | 1.0550 ns | 0.8237 ns | 52.789 ns |  19,028,609.9 |  0.85 |    0.02 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Invalid    | 55.963 ns | 0.9513 ns | 0.6879 ns | 55.792 ns |  17,869,074.3 |  0.90 |    0.02 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Mixed      | 48.551 ns | 0.5238 ns | 0.4090 ns | 48.556 ns |  20,596,710.2 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Mixed      | 67.777 ns | 1.3377 ns | 1.0444 ns | 67.440 ns |  14,754,341.2 |  1.40 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Mixed      | 30.309 ns | 0.4341 ns | 0.3139 ns | 30.399 ns |  32,993,426.4 |  0.62 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Mixed      | 30.725 ns | 0.3321 ns | 0.2593 ns | 30.588 ns |  32,546,544.9 |  0.63 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Mixed      | 31.088 ns | 0.9479 ns | 0.6854 ns | 30.967 ns |  32,166,642.6 |  0.64 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Mixed      | 31.321 ns | 0.3696 ns | 0.2885 ns | 31.309 ns |  31,927,615.7 |  0.65 |    0.01 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Ordinal    |  4.852 ns | 0.0584 ns | 0.0456 ns |  4.857 ns | 206,116,684.7 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Ordinal    |  4.795 ns | 0.0299 ns | 0.0216 ns |  4.789 ns | 208,563,772.0 |  0.99 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Ordinal    | 31.418 ns | 0.3243 ns | 0.2345 ns | 31.436 ns |  31,828,674.3 |  6.48 |    0.07 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Ordinal    | 32.716 ns | 0.4907 ns | 0.3831 ns | 32.621 ns |  30,565,654.1 |  6.74 |    0.10 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Ordinal    | 32.228 ns | 0.2902 ns | 0.1920 ns | 32.277 ns |  31,029,194.9 |  6.64 |    0.07 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Ordinal    | 33.762 ns | 0.2208 ns | 0.1597 ns | 33.756 ns |  29,619,517.5 |  6.96 |    0.07 |         - |          NA |
