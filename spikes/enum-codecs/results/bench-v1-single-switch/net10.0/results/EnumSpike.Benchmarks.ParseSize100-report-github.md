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
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Authored   | 235.984 ns | 4.5004 ns | 3.5136 ns | 237.573 ns |   4,237,573.7 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Authored   | 246.108 ns | 3.7929 ns | 2.9613 ns | 246.599 ns |   4,063,261.9 |  1.04 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Authored   |  50.442 ns | 1.7787 ns | 1.3887 ns |  50.948 ns |  19,824,868.5 |  0.21 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Authored   |  51.298 ns | 1.3272 ns | 1.0362 ns |  51.423 ns |  19,494,020.1 |  0.22 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Authored   |  21.639 ns | 0.1588 ns | 0.1148 ns |  21.580 ns |  46,213,208.7 |  0.09 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Authored   |  30.297 ns | 1.0392 ns | 0.7514 ns |  29.961 ns |  33,006,508.5 |  0.13 |    0.00 |         - |          NA |
|                                                  |            |            |           |           |            |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | ClrName    |  32.577 ns | 1.8031 ns | 1.1926 ns |  32.537 ns |  30,696,527.5 |  1.00 |    0.05 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | ClrName    |  67.932 ns | 1.4775 ns | 1.1535 ns |  67.824 ns |  14,720,704.3 |  2.09 |    0.08 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | ClrName    |  21.425 ns | 0.4179 ns | 0.3263 ns |  21.394 ns |  46,675,193.8 |  0.66 |    0.03 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | ClrName    |  29.090 ns | 0.3270 ns | 0.2365 ns |  29.071 ns |  34,375,781.6 |  0.89 |    0.03 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | ClrName    |  21.168 ns | 0.1440 ns | 0.0953 ns |  21.201 ns |  47,240,634.1 |  0.65 |    0.02 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | ClrName    |  29.603 ns | 0.7659 ns | 0.5980 ns |  29.608 ns |  33,780,669.9 |  0.91 |    0.04 |         - |          NA |
|                                                  |            |            |           |           |            |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | IgnoreCase |  67.146 ns | 0.7291 ns | 0.5692 ns |  67.141 ns |  14,892,878.3 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | IgnoreCase | 117.235 ns | 1.8030 ns | 1.4076 ns | 116.769 ns |   8,529,891.2 |  1.75 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | IgnoreCase |  36.692 ns | 0.4573 ns | 0.3307 ns |  36.545 ns |  27,254,162.6 |  0.55 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | IgnoreCase |  38.997 ns | 0.5889 ns | 0.4258 ns |  38.898 ns |  25,642,796.0 |  0.58 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | IgnoreCase |  37.002 ns | 1.0012 ns | 0.7816 ns |  36.983 ns |  27,025,535.7 |  0.55 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | IgnoreCase |  38.008 ns | 0.5156 ns | 0.3728 ns |  37.915 ns |  26,310,023.5 |  0.57 |    0.01 |         - |          NA |
|                                                  |            |            |           |           |            |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Invalid    |  65.223 ns | 0.9621 ns | 0.7511 ns |  65.298 ns |  15,331,979.0 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Invalid    | 117.980 ns | 1.3987 ns | 1.0920 ns | 117.973 ns |   8,476,047.0 |  1.81 |    0.03 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Invalid    |  55.767 ns | 0.7800 ns | 0.6089 ns |  55.616 ns |  17,931,846.7 |  0.86 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Invalid    |  64.785 ns | 0.8269 ns | 0.5470 ns |  64.916 ns |  15,435,568.7 |  0.99 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Invalid    |  55.951 ns | 1.0721 ns | 0.8370 ns |  55.870 ns |  17,872,803.9 |  0.86 |    0.02 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Invalid    |  64.859 ns | 1.0753 ns | 0.7775 ns |  64.830 ns |  15,417,964.6 |  0.99 |    0.02 |         - |          NA |
|                                                  |            |            |           |           |            |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Mixed      |  50.998 ns | 0.6343 ns | 0.4587 ns |  51.171 ns |  19,608,771.3 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Mixed      |  86.262 ns | 1.0913 ns | 0.8521 ns |  86.278 ns |  11,592,536.7 |  1.69 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Mixed      |  31.876 ns | 0.3557 ns | 0.2777 ns |  31.897 ns |  31,371,872.7 |  0.63 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Mixed      |  38.130 ns | 0.4081 ns | 0.2951 ns |  38.134 ns |  26,225,833.0 |  0.75 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Mixed      |  31.895 ns | 0.1846 ns | 0.1441 ns |  31.925 ns |  31,352,649.5 |  0.63 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Mixed      |  38.055 ns | 0.3166 ns | 0.2472 ns |  38.001 ns |  26,277,733.3 |  0.75 |    0.01 |         - |          NA |
|                                                  |            |            |           |           |            |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Ordinal    |   4.354 ns | 0.0582 ns | 0.0454 ns |   4.364 ns | 229,696,235.1 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Ordinal    |   4.300 ns | 0.0411 ns | 0.0272 ns |   4.301 ns | 232,577,683.6 |  0.99 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Ordinal    |  30.775 ns | 0.3165 ns | 0.2288 ns |  30.810 ns |  32,493,584.5 |  7.07 |    0.09 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Ordinal    |  34.420 ns | 0.2195 ns | 0.1452 ns |  34.485 ns |  29,052,754.6 |  7.91 |    0.09 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Ordinal    |  30.992 ns | 0.1299 ns | 0.0939 ns |  31.028 ns |  32,266,629.1 |  7.12 |    0.07 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Ordinal    |  34.623 ns | 0.3586 ns | 0.2800 ns |  34.683 ns |  28,882,904.5 |  7.95 |    0.10 |         - |          NA |
