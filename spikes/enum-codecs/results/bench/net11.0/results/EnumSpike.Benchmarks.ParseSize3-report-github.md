```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=net11.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                                           | Category   | Mean      | Error     | StdDev    | Median    | Op/s            | Ratio | RatioSD | Allocated | Alloc Ratio |
|------------------------------------------------- |----------- |----------:|----------:|----------:|----------:|----------------:|------:|--------:|----------:|------------:|
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Authored   | 7.1205 ns | 0.0966 ns | 0.0754 ns | 7.1060 ns |   140,439,497.3 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Authored   | 7.1728 ns | 0.0468 ns | 0.0365 ns | 7.1587 ns |   139,415,443.0 |  1.01 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Authored   | 1.7531 ns | 0.0231 ns | 0.0153 ns | 1.7529 ns |   570,411,991.7 |  0.25 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Authored   | 1.5006 ns | 0.0091 ns | 0.0066 ns | 1.5000 ns |   666,395,239.0 |  0.21 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Authored   | 1.1520 ns | 0.0162 ns | 0.0107 ns | 1.1523 ns |   868,070,856.8 |  0.16 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Authored   | 0.9072 ns | 0.0161 ns | 0.0126 ns | 0.9063 ns | 1,102,328,655.7 |  0.13 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |                 |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | ClrName    | 6.1883 ns | 0.1347 ns | 0.0974 ns | 6.1960 ns |   161,593,969.8 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | ClrName    | 7.7009 ns | 0.1092 ns | 0.0853 ns | 7.6841 ns |   129,854,589.0 |  1.24 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | ClrName    | 2.3687 ns | 0.0431 ns | 0.0337 ns | 2.3611 ns |   422,172,232.9 |  0.38 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | ClrName    | 2.8687 ns | 0.0342 ns | 0.0267 ns | 2.8541 ns |   348,588,268.7 |  0.46 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | ClrName    | 2.1543 ns | 0.0108 ns | 0.0078 ns | 2.1500 ns |   464,181,502.6 |  0.35 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | ClrName    | 1.6966 ns | 0.0205 ns | 0.0136 ns | 1.6972 ns |   589,417,226.6 |  0.27 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |                 |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | IgnoreCase | 7.1620 ns | 0.0827 ns | 0.0646 ns | 7.1583 ns |   139,625,791.1 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | IgnoreCase | 7.2585 ns | 0.0857 ns | 0.0669 ns | 7.2518 ns |   137,770,317.7 |  1.01 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | IgnoreCase | 8.7950 ns | 0.2447 ns | 0.1911 ns | 8.8357 ns |   113,701,045.6 |  1.23 |    0.03 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | IgnoreCase | 4.9898 ns | 0.0879 ns | 0.0686 ns | 4.9919 ns |   200,410,132.6 |  0.70 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | IgnoreCase | 7.9312 ns | 0.0922 ns | 0.0720 ns | 7.9275 ns |   126,084,606.3 |  1.11 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | IgnoreCase | 3.5421 ns | 0.0224 ns | 0.0148 ns | 3.5457 ns |   282,319,156.2 |  0.49 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |                 |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Invalid    | 6.8473 ns | 0.1863 ns | 0.1454 ns | 6.8468 ns |   146,042,967.2 |  1.00 |    0.03 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Invalid    | 7.2641 ns | 0.1070 ns | 0.0774 ns | 7.2631 ns |   137,662,559.3 |  1.06 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Invalid    | 4.8544 ns | 0.0435 ns | 0.0315 ns | 4.8463 ns |   205,998,994.6 |  0.71 |    0.02 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Invalid    | 4.5910 ns | 0.0753 ns | 0.0588 ns | 4.6018 ns |   217,817,601.0 |  0.67 |    0.02 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Invalid    | 4.2676 ns | 0.0265 ns | 0.0192 ns | 4.2596 ns |   234,323,485.7 |  0.62 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Invalid    | 3.0400 ns | 0.0812 ns | 0.0634 ns | 3.0426 ns |   328,951,934.7 |  0.44 |    0.01 |         - |          NA |
|                                                  |            |           |           |           |           |                 |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Mixed      | 6.2919 ns | 0.0709 ns | 0.0554 ns | 6.2813 ns |   158,934,860.4 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Mixed      | 7.2591 ns | 0.0685 ns | 0.0453 ns | 7.2604 ns |   137,757,962.5 |  1.15 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Mixed      | 4.3955 ns | 0.0399 ns | 0.0312 ns | 4.3995 ns |   227,504,719.8 |  0.70 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Mixed      | 3.5603 ns | 0.0814 ns | 0.0635 ns | 3.5609 ns |   280,872,854.7 |  0.57 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Mixed      | 3.7954 ns | 0.0588 ns | 0.0425 ns | 3.7812 ns |   263,476,380.7 |  0.60 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Mixed      | 2.3378 ns | 0.0545 ns | 0.0426 ns | 2.3234 ns |   427,756,017.4 |  0.37 |    0.01 |         - |          NA |
|                                                  |            |           |           |           |           |                 |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Ordinal    | 4.3490 ns | 0.0348 ns | 0.0252 ns | 4.3591 ns |   229,939,536.0 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Ordinal    | 3.9959 ns | 0.0573 ns | 0.0414 ns | 3.9898 ns |   250,258,831.5 |  0.92 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Ordinal    | 3.4929 ns | 0.0499 ns | 0.0389 ns | 3.4879 ns |   286,293,834.4 |  0.80 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Ordinal    | 4.2321 ns | 0.0555 ns | 0.0433 ns | 4.2337 ns |   236,291,523.8 |  0.97 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Ordinal    | 2.7843 ns | 0.0404 ns | 0.0315 ns | 2.7718 ns |   359,153,769.4 |  0.64 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Ordinal    | 2.5878 ns | 0.0659 ns | 0.0515 ns | 2.5969 ns |   386,431,763.6 |  0.60 |    0.01 |         - |          NA |
