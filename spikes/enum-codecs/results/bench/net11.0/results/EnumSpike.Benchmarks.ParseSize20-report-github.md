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
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Authored   | 23.072 ns | 0.5544 ns | 0.4328 ns | 22.913 ns |  43,341,893.8 |  1.00 |    0.03 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Authored   | 16.423 ns | 0.4876 ns | 0.3807 ns | 16.357 ns |  60,890,896.4 |  0.71 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Authored   |  2.651 ns | 0.0837 ns | 0.0654 ns |  2.642 ns | 377,281,686.1 |  0.11 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Authored   |  2.351 ns | 0.0572 ns | 0.0447 ns |  2.361 ns | 425,324,482.7 |  0.10 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Authored   |  2.647 ns | 0.0651 ns | 0.0509 ns |  2.654 ns | 377,789,444.2 |  0.11 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Authored   |  2.312 ns | 0.0399 ns | 0.0311 ns |  2.311 ns | 432,573,487.3 |  0.10 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | ClrName    | 11.820 ns | 0.2065 ns | 0.1613 ns | 11.844 ns |  84,602,832.8 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | ClrName    | 10.924 ns | 0.1528 ns | 0.1011 ns | 10.909 ns |  91,539,377.6 |  0.92 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | ClrName    |  2.916 ns | 0.0663 ns | 0.0517 ns |  2.895 ns | 342,882,307.5 |  0.25 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | ClrName    |  2.481 ns | 0.0587 ns | 0.0458 ns |  2.458 ns | 403,106,599.0 |  0.21 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | ClrName    |  2.896 ns | 0.0435 ns | 0.0340 ns |  2.895 ns | 345,326,281.7 |  0.25 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | ClrName    |  2.475 ns | 0.0617 ns | 0.0482 ns |  2.460 ns | 403,978,744.1 |  0.21 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | IgnoreCase | 22.718 ns | 0.4522 ns | 0.3530 ns | 22.558 ns |  44,018,575.2 |  1.00 |    0.02 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | IgnoreCase | 15.989 ns | 0.3636 ns | 0.2629 ns | 16.027 ns |  62,541,685.9 |  0.70 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | IgnoreCase |  6.347 ns | 0.1542 ns | 0.1204 ns |  6.312 ns | 157,547,197.8 |  0.28 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | IgnoreCase |  3.945 ns | 0.0561 ns | 0.0438 ns |  3.935 ns | 253,495,407.2 |  0.17 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | IgnoreCase |  6.295 ns | 0.0804 ns | 0.0628 ns |  6.312 ns | 158,850,238.8 |  0.28 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | IgnoreCase |  3.950 ns | 0.0799 ns | 0.0624 ns |  3.936 ns | 253,191,975.8 |  0.17 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Invalid    | 23.012 ns | 0.1032 ns | 0.0747 ns | 23.026 ns |  43,456,213.1 |  1.00 |    0.00 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Invalid    | 15.313 ns | 0.2031 ns | 0.1586 ns | 15.320 ns |  65,303,328.9 |  0.67 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Invalid    |  5.234 ns | 0.0308 ns | 0.0223 ns |  5.229 ns | 191,068,064.8 |  0.23 |    0.00 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Invalid    |  5.866 ns | 0.0363 ns | 0.0283 ns |  5.859 ns | 170,473,691.7 |  0.25 |    0.00 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Invalid    |  5.028 ns | 0.0263 ns | 0.0190 ns |  5.030 ns | 198,903,772.7 |  0.22 |    0.00 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Invalid    |  5.893 ns | 0.0556 ns | 0.0434 ns |  5.891 ns | 169,681,771.2 |  0.26 |    0.00 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Mixed      | 16.169 ns | 0.4393 ns | 0.3430 ns | 16.235 ns |  61,847,318.7 |  1.00 |    0.03 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Mixed      | 13.665 ns | 0.1304 ns | 0.0943 ns | 13.663 ns |  73,180,066.6 |  0.85 |    0.02 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Mixed      |  4.218 ns | 0.0341 ns | 0.0247 ns |  4.210 ns | 237,064,885.5 |  0.26 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Mixed      |  3.954 ns | 0.0951 ns | 0.0743 ns |  3.957 ns | 252,906,596.4 |  0.24 |    0.01 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Mixed      |  4.225 ns | 0.0717 ns | 0.0560 ns |  4.241 ns | 236,712,809.1 |  0.26 |    0.01 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Mixed      |  3.995 ns | 0.0750 ns | 0.0586 ns |  4.019 ns | 250,283,403.3 |  0.25 |    0.01 |         - |          NA |
|                                                  |            |           |           |           |           |               |       |         |           |             |
| &#39;Enum.TryParse (exact; path/query/header today)&#39; | Ordinal    |  4.265 ns | 0.0411 ns | 0.0297 ns |  4.258 ns | 234,478,240.5 |  1.00 |    0.01 |         - |          NA |
| &#39;Enum.TryParse ignoreCase (JSON/form today)&#39;     | Ordinal    |  4.332 ns | 0.0605 ns | 0.0472 ns |  4.331 ns | 230,853,764.5 |  1.02 |    0.01 |         - |          NA |
| &#39;Specialized codec (span)&#39;                       | Ordinal    |  4.564 ns | 0.0327 ns | 0.0216 ns |  4.557 ns | 219,129,056.2 |  1.07 |    0.01 |         - |          NA |
| &#39;Generic codec (static abstract)&#39;                | Ordinal    |  4.698 ns | 0.0753 ns | 0.0588 ns |  4.681 ns | 212,875,422.4 |  1.10 |    0.02 |         - |          NA |
| &#39;Specialized adapter TryParse&#39;                   | Ordinal    |  4.418 ns | 0.0761 ns | 0.0594 ns |  4.398 ns | 226,337,985.1 |  1.04 |    0.02 |         - |          NA |
| &#39;Generic adapter EnumParameter&lt;T,TCodec&gt;&#39;        | Ordinal    |  4.642 ns | 0.0302 ns | 0.0218 ns |  4.640 ns | 215,410,992.7 |  1.09 |    0.01 |         - |          NA |
