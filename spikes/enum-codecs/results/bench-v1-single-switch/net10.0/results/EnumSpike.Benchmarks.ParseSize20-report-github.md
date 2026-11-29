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
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Authored   | 18.788 ns | 0.3838 ns | 0.2997 ns | 18.735 ns |  53,224,640.8 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Authored   | 20.596 ns | 0.2299 ns | 0.1795 ns | 20.583 ns |  48,553,079.9 |  1.10 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Authored   |  2.647 ns | 0.0384 ns | 0.0300 ns |  2.642 ns | 377,843,219.3 |  0.14 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Authored   |  2.286 ns | 0.0237 ns | 0.0185 ns |  2.283 ns | 437,384,353.5 |  0.12 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Authored   |  2.624 ns | 0.0281 ns | 0.0219 ns |  2.624 ns | 381,102,224.2 |  0.14 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Authored   |  2.282 ns | 0.0232 ns | 0.0181 ns |  2.283 ns | 438,161,254.7 |  0.12 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | ClrName    | 12.291 ns | 0.1845 ns | 0.1440 ns | 12.295 ns |  81,357,912.1 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | ClrName    | 16.488 ns | 0.5634 ns | 0.4074 ns | 16.330 ns |  60,649,986.2 |  1.34 |    0.04 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | ClrName    |  2.975 ns | 0.0410 ns | 0.0320 ns |  2.967 ns | 336,091,659.7 |  0.24 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | ClrName    |  2.676 ns | 0.1232 ns | 0.0962 ns |  2.664 ns | 373,754,227.0 |  0.22 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | ClrName    |  4.046 ns | 1.2741 ns | 0.9947 ns |  3.639 ns | 247,128,253.8 |  0.33 |    0.08 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | ClrName    |  2.642 ns | 0.1459 ns | 0.1139 ns |  2.590 ns | 378,442,346.4 |  0.22 |    0.01 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | IgnoreCase | 19.177 ns | 0.4028 ns | 0.2913 ns | 19.131 ns |  52,147,029.0 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | IgnoreCase | 21.165 ns | 0.2488 ns | 0.1646 ns | 21.210 ns |  47,247,164.6 |  1.10 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | IgnoreCase |  8.350 ns | 0.0959 ns | 0.0748 ns |  8.365 ns | 119,765,683.4 |  0.44 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | IgnoreCase |  3.880 ns | 0.0520 ns | 0.0406 ns |  3.888 ns | 257,731,474.7 |  0.20 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | IgnoreCase |  8.305 ns | 0.0827 ns | 0.0598 ns |  8.316 ns | 120,411,125.0 |  0.43 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | IgnoreCase |  3.835 ns | 0.0323 ns | 0.0252 ns |  3.840 ns | 260,738,564.4 |  0.20 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Invalid    | 18.642 ns | 0.2517 ns | 0.1965 ns | 18.624 ns |  53,642,821.6 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Invalid    | 19.658 ns | 0.3412 ns | 0.2664 ns | 19.600 ns |  50,869,971.2 |  1.05 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Invalid    |  6.418 ns | 0.0691 ns | 0.0540 ns |  6.398 ns | 155,815,160.1 |  0.34 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Invalid    |  6.816 ns | 0.0917 ns | 0.0716 ns |  6.835 ns | 146,717,906.9 |  0.37 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Invalid    |  6.312 ns | 0.0954 ns | 0.0745 ns |  6.319 ns | 158,416,205.9 |  0.34 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Invalid    |  7.182 ns | 0.0725 ns | 0.0479 ns |  7.196 ns | 139,246,206.7 |  0.39 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Mixed      | 16.585 ns | 0.1989 ns | 0.1553 ns | 16.566 ns |  60,294,271.3 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Mixed      | 18.179 ns | 0.2012 ns | 0.1455 ns | 18.164 ns |  55,010,036.4 |  1.10 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Mixed      |  4.807 ns | 0.0644 ns | 0.0466 ns |  4.830 ns | 208,029,734.9 |  0.29 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Mixed      |  4.220 ns | 0.0690 ns | 0.0539 ns |  4.229 ns | 236,991,327.5 |  0.25 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Mixed      |  4.734 ns | 0.0539 ns | 0.0421 ns |  4.726 ns | 211,259,009.9 |  0.29 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Mixed      |  4.377 ns | 0.0444 ns | 0.0346 ns |  4.382 ns | 228,487,201.7 |  0.26 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Ordinal    |  4.542 ns | 0.0904 ns | 0.0706 ns |  4.542 ns | 220,151,835.7 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Ordinal    |  4.453 ns | 0.1044 ns | 0.0815 ns |  4.428 ns | 224,567,749.6 |  0.98 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Ordinal    |  4.919 ns | 0.0473 ns | 0.0342 ns |  4.922 ns | 203,290,973.6 |  1.08 |    0.02 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Ordinal    |  4.372 ns | 0.0516 ns | 0.0373 ns |  4.350 ns | 228,738,318.2 |  0.96 |    0.02 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Ordinal    |  4.798 ns | 0.0446 ns | 0.0323 ns |  4.797 ns | 208,410,180.8 |  1.06 |    0.02 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Ordinal    |  4.909 ns | 0.0523 ns | 0.0408 ns |  4.909 ns | 203,715,513.3 |  1.08 |    0.02 |         - |          NA |
