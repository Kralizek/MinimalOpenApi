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
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Authored   |  6.689 ns | 0.0689 ns | 0.0498 ns |  6.681 ns | 149,490,645.4 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Authored   |  8.049 ns | 0.1328 ns | 0.1037 ns |  8.073 ns | 124,241,573.9 |  1.20 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Authored   |  1.620 ns | 0.0203 ns | 0.0158 ns |  1.622 ns | 617,147,702.9 |  0.24 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Authored   |  1.397 ns | 0.0177 ns | 0.0138 ns |  1.402 ns | 715,932,746.1 |  0.21 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Authored   |  1.170 ns | 0.0094 ns | 0.0074 ns |  1.167 ns | 854,516,994.5 |  0.17 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Authored   |  1.103 ns | 0.0214 ns | 0.0155 ns |  1.103 ns | 906,857,948.6 |  0.16 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | ClrName    |  7.371 ns | 0.1224 ns | 0.0885 ns |  7.356 ns | 135,662,419.8 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | ClrName    | 14.779 ns | 0.1601 ns | 0.1157 ns | 14.797 ns |  67,663,622.2 |  2.01 |    0.03 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | ClrName    |  2.373 ns | 0.0311 ns | 0.0206 ns |  2.376 ns | 421,376,521.2 |  0.32 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | ClrName    |  2.096 ns | 0.0228 ns | 0.0151 ns |  2.095 ns | 477,119,823.5 |  0.28 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | ClrName    |  2.370 ns | 0.0225 ns | 0.0162 ns |  2.374 ns | 421,898,878.2 |  0.32 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | ClrName    |  2.334 ns | 0.0460 ns | 0.0304 ns |  2.350 ns | 428,506,966.3 |  0.32 |    0.01 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | IgnoreCase |  6.690 ns | 0.0703 ns | 0.0508 ns |  6.674 ns | 149,481,474.5 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | IgnoreCase |  8.135 ns | 0.1604 ns | 0.1253 ns |  8.118 ns | 122,920,960.1 |  1.22 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | IgnoreCase | 11.443 ns | 0.0415 ns | 0.0300 ns | 11.445 ns |  87,392,511.5 |  1.71 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | IgnoreCase |  4.111 ns | 0.0572 ns | 0.0446 ns |  4.112 ns | 243,225,881.8 |  0.61 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | IgnoreCase | 11.267 ns | 0.1219 ns | 0.0952 ns | 11.255 ns |  88,754,199.2 |  1.68 |    0.02 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | IgnoreCase |  4.840 ns | 0.0375 ns | 0.0271 ns |  4.839 ns | 206,593,034.1 |  0.72 |    0.01 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Invalid    |  6.447 ns | 0.0487 ns | 0.0352 ns |  6.454 ns | 155,099,036.1 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Invalid    |  7.586 ns | 0.2783 ns | 0.2172 ns |  7.535 ns | 131,824,177.5 |  1.18 |    0.03 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Invalid    |  4.209 ns | 0.0791 ns | 0.0572 ns |  4.206 ns | 237,569,404.4 |  0.65 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Invalid    |  3.431 ns | 0.0612 ns | 0.0478 ns |  3.424 ns | 291,435,631.7 |  0.53 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Invalid    |  4.463 ns | 0.0805 ns | 0.0582 ns |  4.471 ns | 224,071,147.4 |  0.69 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Invalid    |  4.354 ns | 0.0813 ns | 0.0635 ns |  4.367 ns | 229,697,213.9 |  0.68 |    0.01 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Mixed      |  6.304 ns | 0.1484 ns | 0.1073 ns |  6.318 ns | 158,636,997.1 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Mixed      |  9.225 ns | 0.2545 ns | 0.1987 ns |  9.271 ns | 108,396,102.0 |  1.46 |    0.04 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Mixed      |  4.566 ns | 0.0235 ns | 0.0183 ns |  4.566 ns | 218,990,377.1 |  0.72 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Mixed      |  2.887 ns | 0.0311 ns | 0.0206 ns |  2.890 ns | 346,408,424.9 |  0.46 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Mixed      |  4.536 ns | 0.0538 ns | 0.0356 ns |  4.547 ns | 220,450,102.3 |  0.72 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Mixed      |  3.182 ns | 0.0253 ns | 0.0198 ns |  3.184 ns | 314,247,591.7 |  0.50 |    0.01 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Ordinal    |  4.178 ns | 0.0122 ns | 0.0081 ns |  4.179 ns | 239,340,344.6 |  1.00 |    0.00 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Ordinal    |  4.183 ns | 0.0295 ns | 0.0213 ns |  4.180 ns | 239,059,419.2 |  1.00 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Ordinal    |  2.880 ns | 0.0129 ns | 0.0085 ns |  2.880 ns | 347,166,685.3 |  0.69 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Ordinal    |  3.220 ns | 0.0714 ns | 0.0517 ns |  3.208 ns | 310,601,632.9 |  0.77 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Ordinal    |  3.167 ns | 0.0594 ns | 0.0430 ns |  3.170 ns | 315,794,105.5 |  0.76 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Ordinal    |  4.137 ns | 0.0287 ns | 0.0224 ns |  4.138 ns | 241,716,057.2 |  0.99 |    0.01 |         - |          NA |
