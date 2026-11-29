```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10075)
12th Gen Intel Core i7-12700K 3.60GHz, 1 CPU, 20 logical and 12 physical cores
.NET SDK 11.0.100
  [Host] : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3

Job=net10.0  Toolchain=InProcessEmitToolchain  IterationCount=12  
IterationTime=150ms  WarmupCount=4  

```
| Method                                           | Category   | Mean         | Error      | StdDev     | Median       | Op/s          | Ratio  | RatioSD | Allocated | Alloc Ratio |
|------------------------------------------------- |----------- |-------------:|-----------:|-----------:|-------------:|--------------:|-------:|--------:|----------:|------------:|
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Authored   |   321.828 ns |  5.8560 ns |  4.5720 ns |   322.076 ns |   3,107,254.1 |   1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Authored   |   412.264 ns |  4.7047 ns |  3.4018 ns |   412.656 ns |   2,425,630.8 |   1.28 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Authored   |   602.818 ns |  6.9213 ns |  4.5780 ns |   603.902 ns |   1,658,875.1 |   1.87 |    0.03 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Authored   |   595.547 ns |  2.5484 ns |  1.8427 ns |   594.932 ns |   1,679,129.1 |   1.85 |    0.03 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Authored   |   595.638 ns |  3.0750 ns |  2.2234 ns |   596.012 ns |   1,678,871.4 |   1.85 |    0.03 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Authored   |   600.491 ns |  6.5204 ns |  5.0907 ns |   599.474 ns |   1,665,304.5 |   1.87 |    0.03 |         - |          NA |
|                                                  |            |              |            |            |              |               |        |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | ClrName    |   136.081 ns |  3.0543 ns |  2.2085 ns |   136.226 ns |   7,348,588.5 |   1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | ClrName    |   186.370 ns |  1.8463 ns |  1.4415 ns |   186.412 ns |   5,365,677.9 |   1.37 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | ClrName    |   588.030 ns |  3.5699 ns |  2.7872 ns |   587.142 ns |   1,700,592.7 |   4.32 |    0.07 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | ClrName    |   607.121 ns |  4.9646 ns |  3.5897 ns |   606.919 ns |   1,647,119.3 |   4.46 |    0.07 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | ClrName    |   603.603 ns |  7.8545 ns |  5.6793 ns |   603.478 ns |   1,656,719.2 |   4.44 |    0.08 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | ClrName    |   590.797 ns |  6.1481 ns |  4.0666 ns |   591.059 ns |   1,692,627.5 |   4.34 |    0.07 |         - |          NA |
|                                                  |            |              |            |            |              |               |        |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | IgnoreCase |   321.316 ns |  2.2442 ns |  1.7521 ns |   321.521 ns |   3,112,200.1 |   1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | IgnoreCase |   414.950 ns |  3.8030 ns |  2.9692 ns |   414.485 ns |   2,409,931.7 |   1.29 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | IgnoreCase | 1,165.303 ns |  7.4060 ns |  5.7821 ns | 1,167.137 ns |     858,146.0 |   3.63 |    0.03 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | IgnoreCase | 1,169.218 ns | 12.0332 ns |  9.3948 ns | 1,170.197 ns |     855,272.4 |   3.64 |    0.03 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | IgnoreCase | 1,164.440 ns | 26.2268 ns | 18.9637 ns | 1,159.437 ns |     858,782.0 |   3.62 |    0.06 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | IgnoreCase | 1,159.784 ns |  5.6536 ns |  3.7395 ns | 1,159.389 ns |     862,229.5 |   3.61 |    0.02 |         - |          NA |
|                                                  |            |              |            |            |              |               |        |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Invalid    |   317.970 ns |  4.2177 ns |  3.0497 ns |   318.153 ns |   3,144,949.8 |   1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Invalid    |   415.142 ns | 13.8344 ns | 10.0032 ns |   412.980 ns |   2,408,816.2 |   1.31 |    0.03 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Invalid    | 1,315.354 ns | 13.6821 ns | 10.6821 ns | 1,312.296 ns |     760,251.6 |   4.14 |    0.05 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Invalid    | 1,349.555 ns | 18.8219 ns | 14.6949 ns | 1,341.104 ns |     740,985.1 |   4.24 |    0.06 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Invalid    | 1,317.066 ns | 16.9234 ns | 13.2127 ns | 1,312.786 ns |     759,263.5 |   4.14 |    0.06 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Invalid    | 1,334.543 ns |  4.8108 ns |  3.1820 ns | 1,333.848 ns |     749,320.1 |   4.20 |    0.04 |         - |          NA |
|                                                  |            |              |            |            |              |               |        |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Mixed      |   258.436 ns |  5.4775 ns |  3.9606 ns |   259.650 ns |   3,869,435.3 |   1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Mixed      |   348.429 ns |  8.6238 ns |  6.7329 ns |   347.967 ns |   2,870,023.8 |   1.35 |    0.03 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Mixed      |   877.358 ns | 11.5640 ns |  9.0284 ns |   873.688 ns |   1,139,785.6 |   3.40 |    0.06 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Mixed      |   891.467 ns |  8.4997 ns |  6.6360 ns |   890.288 ns |   1,121,746.5 |   3.45 |    0.06 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Mixed      |   888.955 ns |  4.7926 ns |  3.7417 ns |   889.139 ns |   1,124,916.1 |   3.44 |    0.05 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Mixed      |   892.847 ns | 10.7581 ns |  7.1158 ns |   894.351 ns |   1,120,012.4 |   3.46 |    0.06 |         - |          NA |
|                                                  |            |              |            |            |              |               |        |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Ordinal    |     4.764 ns |  0.0368 ns |  0.0266 ns |     4.774 ns | 209,900,805.2 |   1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Ordinal    |     4.809 ns |  0.0593 ns |  0.0463 ns |     4.808 ns | 207,958,094.8 |   1.01 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Ordinal    | 1,095.209 ns |  3.6288 ns |  2.8331 ns | 1,095.555 ns |     913,067.7 | 229.89 |    1.37 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Ordinal    | 1,114.382 ns |  7.6090 ns |  5.5018 ns | 1,115.226 ns |     897,358.3 | 233.92 |    1.68 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Ordinal    | 1,099.517 ns |  3.5598 ns |  2.7793 ns | 1,100.341 ns |     909,489.9 | 230.80 |    1.37 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Ordinal    | 1,113.670 ns |  7.7861 ns |  5.1500 ns | 1,115.268 ns |     897,931.7 | 233.77 |    1.63 |         - |          NA |
