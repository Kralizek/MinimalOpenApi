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
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Authored   |  5.820 ns | 0.0641 ns | 0.0464 ns |  5.815 ns | 171,823,638.9 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Authored   |  6.420 ns | 0.0533 ns | 0.0385 ns |  6.424 ns | 155,755,936.7 |  1.10 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Authored   |  1.604 ns | 0.0364 ns | 0.0263 ns |  1.594 ns | 623,483,785.0 |  0.28 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Authored   |  1.422 ns | 0.0122 ns | 0.0088 ns |  1.420 ns | 703,104,867.3 |  0.24 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Authored   |  1.133 ns | 0.0401 ns | 0.0313 ns |  1.127 ns | 882,308,488.9 |  0.19 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Authored   |  1.107 ns | 0.0110 ns | 0.0079 ns |  1.107 ns | 903,286,207.9 |  0.19 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | ClrName    |  7.239 ns | 0.1637 ns | 0.1184 ns |  7.198 ns | 138,138,483.0 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | ClrName    | 13.734 ns | 0.1627 ns | 0.1177 ns | 13.716 ns |  72,813,578.7 |  1.90 |    0.03 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | ClrName    |  2.345 ns | 0.0229 ns | 0.0151 ns |  2.343 ns | 426,425,254.6 |  0.32 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | ClrName    |  2.632 ns | 0.0107 ns | 0.0071 ns |  2.633 ns | 379,968,141.9 |  0.36 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | ClrName    |  1.941 ns | 0.0646 ns | 0.0504 ns |  1.910 ns | 515,134,048.7 |  0.27 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | ClrName    |  1.903 ns | 0.0148 ns | 0.0098 ns |  1.907 ns | 525,410,390.0 |  0.26 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | IgnoreCase |  5.905 ns | 0.0733 ns | 0.0572 ns |  5.934 ns | 169,341,082.5 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | IgnoreCase |  6.409 ns | 0.0803 ns | 0.0627 ns |  6.393 ns | 156,025,282.7 |  1.09 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | IgnoreCase | 11.740 ns | 0.0983 ns | 0.0711 ns | 11.753 ns |  85,179,012.0 |  1.99 |    0.02 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | IgnoreCase |  4.725 ns | 0.0574 ns | 0.0415 ns |  4.717 ns | 211,661,496.3 |  0.80 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | IgnoreCase | 11.069 ns | 0.1530 ns | 0.1195 ns | 11.035 ns |  90,343,456.5 |  1.87 |    0.03 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | IgnoreCase |  3.916 ns | 0.1036 ns | 0.0809 ns |  3.897 ns | 255,381,549.5 |  0.66 |    0.01 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Invalid    |  6.090 ns | 0.2529 ns | 0.1829 ns |  6.100 ns | 164,206,797.2 |  1.00 |    0.04 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Invalid    |  6.570 ns | 0.2416 ns | 0.1886 ns |  6.644 ns | 152,204,263.8 |  1.08 |    0.04 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Invalid    |  4.656 ns | 0.0586 ns | 0.0387 ns |  4.664 ns | 214,755,345.6 |  0.77 |    0.02 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Invalid    |  4.451 ns | 0.0449 ns | 0.0324 ns |  4.443 ns | 224,687,803.4 |  0.73 |    0.02 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Invalid    |  4.255 ns | 0.0724 ns | 0.0523 ns |  4.258 ns | 235,004,476.9 |  0.70 |    0.02 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Invalid    |  3.634 ns | 0.0327 ns | 0.0236 ns |  3.627 ns | 275,211,188.3 |  0.60 |    0.02 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Mixed      |  6.118 ns | 0.1039 ns | 0.0752 ns |  6.088 ns | 163,463,330.2 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Mixed      |  8.176 ns | 0.1203 ns | 0.0939 ns |  8.156 ns | 122,311,287.1 |  1.34 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Mixed      |  4.961 ns | 0.0478 ns | 0.0373 ns |  4.961 ns | 201,561,157.5 |  0.81 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Mixed      |  3.420 ns | 0.0324 ns | 0.0214 ns |  3.426 ns | 292,431,286.2 |  0.56 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Mixed      |  4.383 ns | 0.0429 ns | 0.0335 ns |  4.364 ns | 228,158,796.8 |  0.72 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Mixed      |  2.740 ns | 0.0435 ns | 0.0340 ns |  2.738 ns | 364,971,760.3 |  0.45 |    0.01 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Ordinal    |  4.315 ns | 0.0357 ns | 0.0279 ns |  4.327 ns | 231,748,035.7 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Ordinal    |  4.558 ns | 0.1343 ns | 0.0971 ns |  4.567 ns | 219,375,938.8 |  1.06 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Ordinal    |  3.218 ns | 0.0378 ns | 0.0295 ns |  3.220 ns | 310,749,255.8 |  0.75 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Ordinal    |  4.355 ns | 0.0376 ns | 0.0294 ns |  4.348 ns | 229,598,441.4 |  1.01 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Ordinal    |  2.895 ns | 0.0242 ns | 0.0189 ns |  2.899 ns | 345,473,677.5 |  0.67 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Ordinal    |  3.268 ns | 0.0250 ns | 0.0195 ns |  3.264 ns | 306,010,258.8 |  0.76 |    0.01 |         - |          NA |
