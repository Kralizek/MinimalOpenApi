# Benchmark summary (#141 spike)

Mean ± error (99.9% CI half-width), allocated bytes per operation. Ratio is against the class baseline
row *within the same parameter group*. In-process toolchain, 4 warmup + 12 x 150 ms iterations.

## FormatSize100

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Enum.ToString |  | 4.763 ns ± 0.2239 ns | 1.00 | 24 B | 5.722 ns ± 0.0706 ns | 1.00 | 24 B |
| Specialized codec Format |  | 1.876 ns ± 0.0086 ns | 0.39 | 0 B | 2.007 ns ± 0.0397 ns | 0.35 | 0 B |
| Generic codec Format (static abstract) |  | 2.186 ns ± 0.0250 ns | 0.46 | 0 B | 2.404 ns ± 0.0343 ns | 0.42 | 0 B |

## FormatSize20

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Enum.ToString |  | 4.753 ns ± 0.2008 ns | 1.00 | 24 B | 5.838 ns ± 0.1104 ns | 1.00 | 24 B |
| Specialized codec Format |  | 2.064 ns ± 0.0247 ns | 0.43 | 0 B | 2.126 ns ± 0.0382 ns | 0.36 | 0 B |
| Generic codec Format (static abstract) |  | 1.826 ns ± 0.0166 ns | 0.38 | 0 B | 2.104 ns ± 0.0263 ns | 0.36 | 0 B |

## FormatSize3

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Enum.ToString |  | 4.909 ns ± 0.2067 ns | 1.00 | 24 B | 5.620 ns ± 0.1023 ns | 1.00 | 24 B |
| Specialized codec Format |  | 1.457 ns ± 0.0273 ns | 0.30 | 0 B | 1.470 ns ± 0.0173 ns | 0.26 | 0 B |
| Generic codec Format (static abstract) |  | 1.618 ns ± 0.0248 ns | 0.33 | 0 B | 1.917 ns ± 0.0585 ns | 0.34 | 0 B |

## FormatSize500

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Enum.ToString |  | 4.765 ns ± 0.1888 ns | 1.00 | 24 B | 5.662 ns ± 0.3421 ns | 1.00 | 24 B |
| Specialized codec Format |  | 1.974 ns ± 0.0424 ns | 0.41 | 0 B | 2.485 ns ± 0.0577 ns | 0.44 | 0 B |
| Generic codec Format (static abstract) |  | 1.962 ns ± 0.0378 ns | 0.41 | 0 B | 2.278 ns ± 0.0531 ns | 0.40 | 0 B |

## HttpBindingOnly

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| InvokeEndpoint | adapter-generic | 2.252 μs ± 0.0398 μs |  | 3.63 KB | 2.314 μs ± 0.0202 μs |  | 3.66 KB |
| InvokeEndpoint | adapter-shim | 2.423 μs ± 0.0730 μs |  | 3.71 KB | 2.369 μs ± 0.0449 μs |  | 3.74 KB |
| InvokeEndpoint | adapter-specialized | 2.280 μs ± 0.0529 μs |  | 3.63 KB | 2.311 μs ± 0.0547 μs |  | 3.66 KB |
| InvokeEndpoint | native | 1.921 μs ± 0.0493 μs |  | 3.51 KB | 1.858 μs ± 0.0463 μs |  | 3.54 KB |
| InvokeEndpoint | string | 2.273 μs ± 0.0762 μs |  | 3.59 KB | 2.366 μs ± 0.0164 μs |  | 3.63 KB |

## HttpEndToEnd

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| GetWithEnumParameters | adapter-generic | 35.06 μs ± 11.489 μs |  | 13.18 KB | 30.634 μs ± 18.2081 μs |  | 13.22 KB |
| GetWithEnumParameters | adapter-shim | 20.43 μs ± 0.680 μs |  | 13.24 KB | 9.115 μs ± 0.8206 μs |  | 13.3 KB |
| GetWithEnumParameters | adapter-specialized | 20.92 μs ± 1.285 μs |  | 13.21 KB | 25.416 μs ± 2.8069 μs |  | 13.47 KB |
| GetWithEnumParameters | native | 20.75 μs ± 2.846 μs |  | 12.97 KB | 23.658 μs ± 3.0439 μs |  | 13.21 KB |
| GetWithEnumParameters | string | 20.82 μs ± 1.231 μs |  | 13.09 KB | 25.575 μs ± 3.7063 μs |  | 13.34 KB |

## HttpForm

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| PostMultipart | adapter-specialized | 32.77 μs ± 0.740 μs |  | 51.28 KB | 46.74 μs ± 3.932 μs |  | 51.73 KB |
| PostMultipart | native | 33.76 μs ± 0.990 μs |  | 51 KB | 46.08 μs ± 5.438 μs |  | 51.41 KB |

## HttpStartup

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| StartAndFirstRequest | adapter-generic | 3.851 ms ± 0.0891 ms |  | 481.52 KB | 5.573 ms ± 0.8386 ms |  | 524.85 KB |
| StartAndFirstRequest | adapter-shim | 4.521 ms ± 0.1514 ms |  | 481.6 KB | 6.321 ms ± 0.7309 ms |  | 520.38 KB |
| StartAndFirstRequest | adapter-specialized | 4.280 ms ± 0.1067 ms |  | 511.77 KB | 5.691 ms ± 0.4283 ms |  | 554.36 KB |
| StartAndFirstRequest | native | 4.852 ms ± 0.0664 ms |  | 517.9 KB | 6.168 ms ± 0.2584 ms |  | 558.13 KB |
| StartAndFirstRequest | string | 2.410 ms ± 0.0493 ms |  | 437.01 KB | 3.001 ms ± 0.1076 ms |  | 477.62 KB |

## JsonCold

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| FirstRoundTrip_Baseline |  | 1.138 μs ± 0.0171 μs | 1.00 | 1.36 KB | 1.284 μs ± 0.0844 μs | 1.00 | 1.37 KB |
| FirstRoundTrip_Generic |  | 1.910 μs ± 0.0268 μs | 1.68 | 1.36 KB | 1.997 μs ± 0.0194 μs | 1.56 | 1.36 KB |
| FirstRoundTrip_Specialized |  | 1.884 μs ± 0.0409 μs | 1.65 | 1.35 KB | 1.991 μs ± 0.0246 μs | 1.55 | 1.36 KB |

## JsonEnum_Size100, Size100, Size100_

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Read_Baseline |  | 56.78 ns ± 0.547 ns | 1.00 | 48 B | 57.80 ns ± 0.272 ns | 1.00 | 48 B |
| Read_Generic |  | 75.80 ns ± 0.785 ns | 1.34 | 48 B | 69.01 ns ± 1.162 ns | 1.19 | 48 B |
| Read_Specialized |  | 66.79 ns ± 0.568 ns | 1.18 | 48 B | 69.97 ns ± 1.067 ns | 1.21 | 48 B |
| Read_Specialized_ClrAlias |  | 68.05 ns ± 0.632 ns | 1.20 | 48 B | 70.82 ns ± 0.522 ns | 1.23 | 48 B |
| Read_Baseline_MixedWithFailures |  | 1,747.40 ns ± 33.206 ns | 30.78 | 633 B | 1,787.88 ns ± 22.447 ns | 30.93 | 633 B |
| Read_Specialized_MixedWithFailures |  | 1,390.89 ns ± 36.393 ns | 24.50 | 288 B | 1,409.18 ns ± 19.626 ns | 24.38 | 288 B |
| Write_Baseline |  | 20.41 ns ± 0.263 ns | 0.36 | 0 B | 21.26 ns ± 0.407 ns | 0.37 | 0 B |
| Write_Generic |  | 22.20 ns ± 0.143 ns | 0.39 | 0 B | 22.09 ns ± 0.182 ns | 0.38 | 0 B |
| Write_Specialized |  | 22.68 ns ± 0.577 ns | 0.40 | 0 B | 22.77 ns ± 0.283 ns | 0.39 | 0 B |

## JsonEnum_Size20, Size20, Size20_

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Read_Baseline |  | 57.78 ns ± 0.814 ns | 1.00 | 48 B | 60.16 ns ± 0.556 ns | 1.00 | 48 B |
| Read_Generic |  | 47.82 ns ± 0.801 ns | 0.83 | 48 B | 53.65 ns ± 2.149 ns | 0.89 | 48 B |
| Read_Specialized |  | 49.00 ns ± 0.802 ns | 0.85 | 48 B | 51.36 ns ± 2.147 ns | 0.85 | 48 B |
| Read_Specialized_ClrAlias |  | 46.57 ns ± 1.008 ns | 0.81 | 48 B | 50.86 ns ± 1.226 ns | 0.85 | 48 B |
| Read_Baseline_MixedWithFailures |  | 1,745.20 ns ± 22.892 ns | 30.21 | 649 B | 1,826.58 ns ± 29.698 ns | 30.36 | 649 B |
| Read_Specialized_MixedWithFailures |  | 1,365.47 ns ± 24.791 ns | 23.64 | 288 B | 1,360.79 ns ± 16.476 ns | 22.62 | 288 B |
| Write_Baseline |  | 19.50 ns ± 0.103 ns | 0.34 | 0 B | 20.32 ns ± 0.205 ns | 0.34 | 0 B |
| Write_Generic |  | 22.16 ns ± 0.150 ns | 0.38 | 0 B | 22.10 ns ± 0.325 ns | 0.37 | 0 B |
| Write_Specialized |  | 22.29 ns ± 0.383 ns | 0.39 | 0 B | 22.95 ns ± 0.190 ns | 0.38 | 0 B |

## JsonEnum_Size3, Size3, Size3_

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Read_Baseline |  | 56.98 ns ± 0.808 ns | 1.00 | 48 B | 60.90 ns ± 0.448 ns | 1.00 | 48 B |
| Read_Generic |  | 49.80 ns ± 0.817 ns | 0.87 | 48 B | 51.64 ns ± 0.594 ns | 0.85 | 48 B |
| Read_Specialized |  | 48.62 ns ± 0.845 ns | 0.85 | 48 B | 50.01 ns ± 0.637 ns | 0.82 | 48 B |
| Read_Specialized_ClrAlias |  | 52.09 ns ± 0.461 ns | 0.91 | 48 B | 52.86 ns ± 0.822 ns | 0.87 | 48 B |
| Read_Baseline_MixedWithFailures |  | 1,829.08 ns ± 19.698 ns | 32.11 | 668 B | 1,884.03 ns ± 29.120 ns | 30.94 | 668 B |
| Read_Specialized_MixedWithFailures |  | 1,370.70 ns ± 33.360 ns | 24.06 | 288 B | 1,352.49 ns ± 24.990 ns | 22.21 | 288 B |
| Write_Baseline |  | 20.65 ns ± 0.185 ns | 0.36 | 0 B | 21.49 ns ± 0.276 ns | 0.35 | 0 B |
| Write_Generic |  | 21.88 ns ± 0.170 ns | 0.38 | 0 B | 22.18 ns ± 0.154 ns | 0.36 | 0 B |
| Write_Specialized |  | 22.18 ns ± 0.195 ns | 0.39 | 0 B | 22.42 ns ± 0.173 ns | 0.37 | 0 B |

## JsonEnum_Size500, Size500, Size500_

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Read_Baseline |  | 60.66 ns ± 1.628 ns | 1.00 | 48 B | 61.95 ns ± 0.419 ns | 1.00 | 48 B |
| Read_Generic |  | 771.72 ns ± 8.929 ns | 12.73 | 48 B | 817.40 ns ± 8.274 ns | 13.19 | 48 B |
| Read_Specialized |  | 795.88 ns ± 5.880 ns | 13.12 | 48 B | 819.81 ns ± 19.439 ns | 13.23 | 48 B |
| Read_Specialized_ClrAlias |  | 798.54 ns ± 12.173 ns | 13.17 | 48 B | 804.79 ns ± 12.111 ns | 12.99 | 48 B |
| Read_Baseline_MixedWithFailures |  | 1,891.67 ns ± 28.190 ns | 31.19 | 652 B | 1,974.48 ns ± 45.116 ns | 31.87 | 652 B |
| Read_Specialized_MixedWithFailures |  | 2,112.75 ns ± 29.164 ns | 34.84 | 288 B | 2,085.92 ns ± 24.074 ns | 33.67 | 288 B |
| Write_Baseline |  | 20.67 ns ± 0.304 ns | 0.34 | 0 B | 21.10 ns ± 0.148 ns | 0.34 | 0 B |
| Write_Generic |  | 21.90 ns ± 0.245 ns | 0.36 | 0 B | 22.08 ns ± 0.436 ns | 0.36 | 0 B |
| Write_Specialized |  | 22.02 ns ± 0.282 ns | 0.36 | 0 B | 21.90 ns ± 0.319 ns | 0.35 | 0 B |

## JsonShapes

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Order_Read_Baseline |  | 1,780.49 ns ± 30.159 ns | 1.00 | 2208 B | 1,845.19 ns ± 35.950 ns | 1.00 | 2208 B |
| Order_Read_Generic |  | 2,754.99 ns ± 26.820 ns | 1.55 | 2208 B | 2,734.07 ns ± 52.505 ns | 1.48 | 2208 B |
| Order_Read_Specialized |  | 2,541.76 ns ± 18.594 ns | 1.43 | 2208 B | 2,710.62 ns ± 46.520 ns | 1.47 | 2208 B |
| Order_Write_Baseline |  | 558.15 ns ± 4.773 ns | 0.31 | 312 B | 573.10 ns ± 8.076 ns | 0.31 | 312 B |
| Order_Write_Generic |  | 712.36 ns ± 6.103 ns | 0.40 | 312 B | 776.65 ns ± 11.652 ns | 0.42 | 312 B |
| Order_Write_Specialized |  | 740.06 ns ± 17.806 ns | 0.42 | 312 B | 776.86 ns ± 15.911 ns | 0.42 | 312 B |
| Array16_Read_Baseline |  | 568.44 ns ± 10.621 ns | 0.32 | 304 B | 565.60 ns ± 10.646 ns | 0.31 | 304 B |
| Array16_Read_Specialized |  | 752.23 ns ± 18.816 ns | 0.42 | 304 B | 778.63 ns ± 10.504 ns | 0.42 | 304 B |
| DictionaryKeys20_Write_Baseline |  | 238.53 ns ± 3.420 ns | 0.13 | 0 B | 247.90 ns ± 2.551 ns | 0.13 | 0 B |
| DictionaryKeys20_Write_Specialized |  | 334.52 ns ± 29.182 ns | 0.19 | 0 B | 324.77 ns ± 3.694 ns | 0.18 | 0 B |
| Union_ReadEnumCase_Baseline |  | 91.90 ns ± 1.053 ns | 0.05 | 72 B | 86.89 ns ± 4.530 ns | 0.05 | 72 B |
| Union_ReadEnumCase_Specialized |  | 139.34 ns ± 3.011 ns | 0.08 | 72 B | 82.96 ns ± 0.844 ns | 0.04 | 72 B |
| Union_ReadObjectCase_Baseline |  | 591.75 ns ± 164.932 ns | 0.33 | 656 B | 433.10 ns ± 3.515 ns | 0.23 | 656 B |
| Union_ReadObjectCase_Specialized |  | 448.88 ns ± 6.326 ns | 0.25 | 656 B | 438.20 ns ± 4.519 ns | 0.24 | 656 B |
| TokenUnion_ReadEnumCase_Baseline |  | 154.25 ns ± 4.611 ns | 0.09 | 72 B | 76.02 ns ± 1.700 ns | 0.04 | 72 B |
| TokenUnion_ReadEnumCase_Specialized |  | 156.41 ns ± 3.037 ns | 0.09 | 72 B | 73.00 ns ± 0.570 ns | 0.04 | 72 B |

## ParseSize100

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Enum.TryParse (exact; path/query/header today) | Authored | 235.984 ns ± 4.5004 ns | 1.00 | 0 B | 62.187 ns ± 0.3406 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Authored | 246.108 ns ± 3.7929 ns | 1.04 | 0 B | 86.126 ns ± 0.9625 ns | 1.38 | 0 B |
| Specialized codec (span) | Authored | 50.442 ns ± 1.7787 ns | 0.21 | 0 B | 20.315 ns ± 0.2357 ns | 0.33 | 0 B |
| Generic codec (static abstract) | Authored | 51.298 ns ± 1.3272 ns | 0.22 | 0 B | 20.700 ns ± 0.1849 ns | 0.33 | 0 B |
| Specialized adapter TryParse | Authored | 21.639 ns ± 0.1588 ns | 0.09 | 0 B | 20.185 ns ± 0.2483 ns | 0.32 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Authored | 30.297 ns ± 1.0392 ns | 0.13 | 0 B | 20.015 ns ± 0.4784 ns | 0.32 | 0 B |
| Enum.TryParse (exact; path/query/header today) | ClrName | 32.577 ns ± 1.8031 ns | 1.00 | 0 B | 25.743 ns ± 0.3645 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | ClrName | 67.932 ns ± 1.4775 ns | 2.09 | 0 B | 39.093 ns ± 0.4514 ns | 1.52 | 0 B |
| Specialized codec (span) | ClrName | 21.425 ns ± 0.4179 ns | 0.66 | 0 B | 21.401 ns ± 0.2155 ns | 0.83 | 0 B |
| Generic codec (static abstract) | ClrName | 29.090 ns ± 0.3270 ns | 0.89 | 0 B | 21.487 ns ± 0.2104 ns | 0.83 | 0 B |
| Specialized adapter TryParse | ClrName | 21.168 ns ± 0.1440 ns | 0.65 | 0 B | 21.330 ns ± 0.3685 ns | 0.83 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | ClrName | 29.603 ns ± 0.7659 ns | 0.91 | 0 B | 21.276 ns ± 0.4214 ns | 0.83 | 0 B |
| Enum.TryParse (exact; path/query/header today) | IgnoreCase | 67.146 ns ± 0.7291 ns | 1.00 | 0 B | 62.330 ns ± 1.7689 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | IgnoreCase | 117.235 ns ± 1.8030 ns | 1.75 | 0 B | 85.669 ns ± 1.1768 ns | 1.38 | 0 B |
| Specialized codec (span) | IgnoreCase | 36.692 ns ± 0.4573 ns | 0.55 | 0 B | 35.941 ns ± 0.3995 ns | 0.58 | 0 B |
| Generic codec (static abstract) | IgnoreCase | 38.997 ns ± 0.5889 ns | 0.58 | 0 B | 33.688 ns ± 0.5081 ns | 0.54 | 0 B |
| Specialized adapter TryParse | IgnoreCase | 37.002 ns ± 1.0012 ns | 0.55 | 0 B | 36.304 ns ± 0.2603 ns | 0.58 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | IgnoreCase | 38.008 ns ± 0.5156 ns | 0.57 | 0 B | 33.507 ns ± 0.4240 ns | 0.54 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Invalid | 65.223 ns ± 0.9621 ns | 1.00 | 0 B | 62.020 ns ± 1.0020 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Invalid | 117.980 ns ± 1.3987 ns | 1.81 | 0 B | 91.545 ns ± 1.8603 ns | 1.48 | 0 B |
| Specialized codec (span) | Invalid | 55.767 ns ± 0.7800 ns | 0.86 | 0 B | 52.913 ns ± 0.5980 ns | 0.85 | 0 B |
| Generic codec (static abstract) | Invalid | 64.785 ns ± 0.8269 ns | 0.99 | 0 B | 58.129 ns ± 1.4849 ns | 0.94 | 0 B |
| Specialized adapter TryParse | Invalid | 55.951 ns ± 1.0721 ns | 0.86 | 0 B | 52.552 ns ± 1.0550 ns | 0.85 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Invalid | 64.859 ns ± 1.0753 ns | 0.99 | 0 B | 55.963 ns ± 0.9513 ns | 0.90 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Mixed | 50.998 ns ± 0.6343 ns | 1.00 | 0 B | 48.551 ns ± 0.5238 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Mixed | 86.262 ns ± 1.0913 ns | 1.69 | 0 B | 67.777 ns ± 1.3377 ns | 1.40 | 0 B |
| Specialized codec (span) | Mixed | 31.876 ns ± 0.3557 ns | 0.63 | 0 B | 30.309 ns ± 0.4341 ns | 0.62 | 0 B |
| Generic codec (static abstract) | Mixed | 38.130 ns ± 0.4081 ns | 0.75 | 0 B | 30.725 ns ± 0.3321 ns | 0.63 | 0 B |
| Specialized adapter TryParse | Mixed | 31.895 ns ± 0.1846 ns | 0.63 | 0 B | 31.088 ns ± 0.9479 ns | 0.64 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Mixed | 38.055 ns ± 0.3166 ns | 0.75 | 0 B | 31.321 ns ± 0.3696 ns | 0.65 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Ordinal | 4.354 ns ± 0.0582 ns | 1.00 | 0 B | 4.852 ns ± 0.0584 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Ordinal | 4.300 ns ± 0.0411 ns | 0.99 | 0 B | 4.795 ns ± 0.0299 ns | 0.99 | 0 B |
| Specialized codec (span) | Ordinal | 30.775 ns ± 0.3165 ns | 7.07 | 0 B | 31.418 ns ± 0.3243 ns | 6.48 | 0 B |
| Generic codec (static abstract) | Ordinal | 34.420 ns ± 0.2195 ns | 7.91 | 0 B | 32.716 ns ± 0.4907 ns | 6.74 | 0 B |
| Specialized adapter TryParse | Ordinal | 30.992 ns ± 0.1299 ns | 7.12 | 0 B | 32.228 ns ± 0.2902 ns | 6.64 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Ordinal | 34.623 ns ± 0.3586 ns | 7.95 | 0 B | 33.762 ns ± 0.2208 ns | 6.96 | 0 B |

## ParseSize20

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Enum.TryParse (exact; path/query/header today) | Authored | 18.788 ns ± 0.3838 ns | 1.00 | 0 B | 14.940 ns ± 0.2422 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Authored | 20.596 ns ± 0.2299 ns | 1.10 | 0 B | 18.438 ns ± 0.4138 ns | 1.23 | 0 B |
| Specialized codec (span) | Authored | 2.647 ns ± 0.0384 ns | 0.14 | 0 B | 2.394 ns ± 0.0257 ns | 0.16 | 0 B |
| Generic codec (static abstract) | Authored | 2.286 ns ± 0.0237 ns | 0.12 | 0 B | 2.586 ns ± 0.0264 ns | 0.17 | 0 B |
| Specialized adapter TryParse | Authored | 2.624 ns ± 0.0281 ns | 0.14 | 0 B | 2.370 ns ± 0.0256 ns | 0.16 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Authored | 2.282 ns ± 0.0232 ns | 0.12 | 0 B | 2.573 ns ± 0.0343 ns | 0.17 | 0 B |
| Enum.TryParse (exact; path/query/header today) | ClrName | 12.291 ns ± 0.1845 ns | 1.00 | 0 B | 9.972 ns ± 0.2132 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | ClrName | 16.488 ns ± 0.5634 ns | 1.34 | 0 B | 13.026 ns ± 0.4979 ns | 1.31 | 0 B |
| Specialized codec (span) | ClrName | 2.975 ns ± 0.0410 ns | 0.24 | 0 B | 2.554 ns ± 0.0303 ns | 0.26 | 0 B |
| Generic codec (static abstract) | ClrName | 2.676 ns ± 0.1232 ns | 0.22 | 0 B | 2.783 ns ± 0.0400 ns | 0.28 | 0 B |
| Specialized adapter TryParse | ClrName | 4.046 ns ± 1.2741 ns | 0.33 | 0 B | 2.547 ns ± 0.0396 ns | 0.26 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | ClrName | 2.642 ns ± 0.1459 ns | 0.22 | 0 B | 2.759 ns ± 0.0161 ns | 0.28 | 0 B |
| Enum.TryParse (exact; path/query/header today) | IgnoreCase | 19.177 ns ± 0.4028 ns | 1.00 | 0 B | 14.959 ns ± 0.1230 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | IgnoreCase | 21.165 ns ± 0.2488 ns | 1.10 | 0 B | 18.615 ns ± 0.3481 ns | 1.24 | 0 B |
| Specialized codec (span) | IgnoreCase | 8.350 ns ± 0.0959 ns | 0.44 | 0 B | 6.457 ns ± 0.0533 ns | 0.43 | 0 B |
| Generic codec (static abstract) | IgnoreCase | 3.880 ns ± 0.0520 ns | 0.20 | 0 B | 4.094 ns ± 0.0287 ns | 0.27 | 0 B |
| Specialized adapter TryParse | IgnoreCase | 8.305 ns ± 0.0827 ns | 0.43 | 0 B | 6.436 ns ± 0.0373 ns | 0.43 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | IgnoreCase | 3.835 ns ± 0.0323 ns | 0.20 | 0 B | 4.037 ns ± 0.0437 ns | 0.27 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Invalid | 18.642 ns ± 0.2517 ns | 1.00 | 0 B | 14.920 ns ± 0.1691 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Invalid | 19.658 ns ± 0.3412 ns | 1.05 | 0 B | 17.516 ns ± 0.5243 ns | 1.17 | 0 B |
| Specialized codec (span) | Invalid | 6.418 ns ± 0.0691 ns | 0.34 | 0 B | 5.295 ns ± 0.0541 ns | 0.35 | 0 B |
| Generic codec (static abstract) | Invalid | 6.816 ns ± 0.0917 ns | 0.37 | 0 B | 6.117 ns ± 0.0424 ns | 0.41 | 0 B |
| Specialized adapter TryParse | Invalid | 6.312 ns ± 0.0954 ns | 0.34 | 0 B | 5.437 ns ± 0.0482 ns | 0.36 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Invalid | 7.182 ns ± 0.0725 ns | 0.39 | 0 B | 6.152 ns ± 0.0926 ns | 0.41 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Mixed | 16.585 ns ± 0.1989 ns | 1.00 | 0 B | 13.320 ns ± 0.1879 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Mixed | 18.179 ns ± 0.2012 ns | 1.10 | 0 B | 16.340 ns ± 0.8156 ns | 1.23 | 0 B |
| Specialized codec (span) | Mixed | 4.807 ns ± 0.0644 ns | 0.29 | 0 B | 4.067 ns ± 0.0606 ns | 0.31 | 0 B |
| Generic codec (static abstract) | Mixed | 4.220 ns ± 0.0690 ns | 0.25 | 0 B | 4.215 ns ± 0.0660 ns | 0.32 | 0 B |
| Specialized adapter TryParse | Mixed | 4.734 ns ± 0.0539 ns | 0.29 | 0 B | 4.138 ns ± 0.0770 ns | 0.31 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Mixed | 4.377 ns ± 0.0444 ns | 0.26 | 0 B | 4.215 ns ± 0.0416 ns | 0.32 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Ordinal | 4.542 ns ± 0.0904 ns | 1.00 | 0 B | 4.443 ns ± 0.1146 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Ordinal | 4.453 ns ± 0.1044 ns | 0.98 | 0 B | 4.410 ns ± 0.0761 ns | 0.99 | 0 B |
| Specialized codec (span) | Ordinal | 4.919 ns ± 0.0473 ns | 1.08 | 0 B | 4.436 ns ± 0.0919 ns | 1.00 | 0 B |
| Generic codec (static abstract) | Ordinal | 4.372 ns ± 0.0516 ns | 0.96 | 0 B | 4.683 ns ± 0.0741 ns | 1.05 | 0 B |
| Specialized adapter TryParse | Ordinal | 4.798 ns ± 0.0446 ns | 1.06 | 0 B | 4.581 ns ± 0.0732 ns | 1.03 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Ordinal | 4.909 ns ± 0.0523 ns | 1.08 | 0 B | 4.679 ns ± 0.0860 ns | 1.05 | 0 B |

## ParseSize3

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Enum.TryParse (exact; path/query/header today) | Authored | 5.820 ns ± 0.0641 ns | 1.00 | 0 B | 7.277 ns ± 0.1341 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Authored | 6.420 ns ± 0.0533 ns | 1.10 | 0 B | 6.613 ns ± 0.0677 ns | 0.91 | 0 B |
| Specialized codec (span) | Authored | 1.604 ns ± 0.0364 ns | 0.28 | 0 B | 1.567 ns ± 0.0237 ns | 0.22 | 0 B |
| Generic codec (static abstract) | Authored | 1.422 ns ± 0.0122 ns | 0.24 | 0 B | 1.824 ns ± 0.0285 ns | 0.25 | 0 B |
| Specialized adapter TryParse | Authored | 1.133 ns ± 0.0401 ns | 0.19 | 0 B | 1.074 ns ± 0.0123 ns | 0.15 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Authored | 1.107 ns ± 0.0110 ns | 0.19 | 0 B | 1.174 ns ± 0.0127 ns | 0.16 | 0 B |
| Enum.TryParse (exact; path/query/header today) | ClrName | 7.239 ns ± 0.1637 ns | 1.00 | 0 B | 6.781 ns ± 0.1791 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | ClrName | 13.734 ns ± 0.1627 ns | 1.90 | 0 B | 8.018 ns ± 0.1435 ns | 1.18 | 0 B |
| Specialized codec (span) | ClrName | 2.345 ns ± 0.0229 ns | 0.32 | 0 B | 2.912 ns ± 0.0511 ns | 0.43 | 0 B |
| Generic codec (static abstract) | ClrName | 2.632 ns ± 0.0107 ns | 0.36 | 0 B | 2.419 ns ± 0.0510 ns | 0.36 | 0 B |
| Specialized adapter TryParse | ClrName | 1.941 ns ± 0.0646 ns | 0.27 | 0 B | 2.015 ns ± 0.0623 ns | 0.30 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | ClrName | 1.903 ns ± 0.0148 ns | 0.26 | 0 B | 2.300 ns ± 0.0288 ns | 0.34 | 0 B |
| Enum.TryParse (exact; path/query/header today) | IgnoreCase | 5.905 ns ± 0.0733 ns | 1.00 | 0 B | 6.977 ns ± 0.0636 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | IgnoreCase | 6.409 ns ± 0.0803 ns | 1.09 | 0 B | 6.715 ns ± 0.1293 ns | 0.96 | 0 B |
| Specialized codec (span) | IgnoreCase | 11.740 ns ± 0.0983 ns | 1.99 | 0 B | 9.597 ns ± 0.1440 ns | 1.38 | 0 B |
| Generic codec (static abstract) | IgnoreCase | 4.725 ns ± 0.0574 ns | 0.80 | 0 B | 4.558 ns ± 0.0690 ns | 0.65 | 0 B |
| Specialized adapter TryParse | IgnoreCase | 11.069 ns ± 0.1530 ns | 1.87 | 0 B | 8.270 ns ± 0.2246 ns | 1.19 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | IgnoreCase | 3.916 ns ± 0.1036 ns | 0.66 | 0 B | 3.744 ns ± 0.0469 ns | 0.54 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Invalid | 6.090 ns ± 0.2529 ns | 1.00 | 0 B | 7.276 ns ± 0.4057 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Invalid | 6.570 ns ± 0.2416 ns | 1.08 | 0 B | 6.865 ns ± 0.1486 ns | 0.95 | 0 B |
| Specialized codec (span) | Invalid | 4.656 ns ± 0.0586 ns | 0.77 | 0 B | 5.278 ns ± 0.0523 ns | 0.73 | 0 B |
| Generic codec (static abstract) | Invalid | 4.451 ns ± 0.0449 ns | 0.73 | 0 B | 4.022 ns ± 0.1218 ns | 0.55 | 0 B |
| Specialized adapter TryParse | Invalid | 4.255 ns ± 0.0724 ns | 0.70 | 0 B | 4.217 ns ± 0.1336 ns | 0.58 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Invalid | 3.634 ns ± 0.0327 ns | 0.60 | 0 B | 3.382 ns ± 0.0632 ns | 0.47 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Mixed | 6.118 ns ± 0.1039 ns | 1.00 | 0 B | 7.040 ns ± 0.0591 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Mixed | 8.176 ns ± 0.1203 ns | 1.34 | 0 B | 7.170 ns ± 0.2018 ns | 1.02 | 0 B |
| Specialized codec (span) | Mixed | 4.961 ns ± 0.0478 ns | 0.81 | 0 B | 4.698 ns ± 0.0283 ns | 0.67 | 0 B |
| Generic codec (static abstract) | Mixed | 3.420 ns ± 0.0324 ns | 0.56 | 0 B | 3.350 ns ± 0.0434 ns | 0.48 | 0 B |
| Specialized adapter TryParse | Mixed | 4.383 ns ± 0.0429 ns | 0.72 | 0 B | 3.803 ns ± 0.0466 ns | 0.54 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Mixed | 2.740 ns ± 0.0435 ns | 0.45 | 0 B | 2.642 ns ± 0.0181 ns | 0.38 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Ordinal | 4.315 ns ± 0.0357 ns | 1.00 | 0 B | 4.212 ns ± 0.0399 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Ordinal | 4.558 ns ± 0.1343 ns | 1.06 | 0 B | 4.223 ns ± 0.0395 ns | 1.00 | 0 B |
| Specialized codec (span) | Ordinal | 3.218 ns ± 0.0378 ns | 0.75 | 0 B | 3.960 ns ± 0.0677 ns | 0.94 | 0 B |
| Generic codec (static abstract) | Ordinal | 4.355 ns ± 0.0376 ns | 1.01 | 0 B | 3.796 ns ± 0.0683 ns | 0.90 | 0 B |
| Specialized adapter TryParse | Ordinal | 2.895 ns ± 0.0242 ns | 0.67 | 0 B | 2.795 ns ± 0.0309 ns | 0.66 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Ordinal | 3.268 ns ± 0.0250 ns | 0.76 | 0 B | 3.072 ns ± 0.0386 ns | 0.73 | 0 B |

## ParseSize500

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Enum.TryParse (exact; path/query/header today) | Authored | 321.828 ns ± 5.8560 ns | 1.00 | 0 B | 293.718 ns ± 7.9827 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Authored | 412.264 ns ± 4.7047 ns | 1.28 | 0 B | 409.162 ns ± 10.8356 ns | 1.39 | 0 B |
| Specialized codec (span) | Authored | 602.818 ns ± 6.9213 ns | 1.87 | 0 B | 581.656 ns ± 9.8345 ns | 1.98 | 0 B |
| Generic codec (static abstract) | Authored | 595.547 ns ± 2.5484 ns | 1.85 | 0 B | 587.621 ns ± 4.3550 ns | 2.00 | 0 B |
| Specialized adapter TryParse | Authored | 595.638 ns ± 3.0750 ns | 1.85 | 0 B | 589.902 ns ± 4.1340 ns | 2.01 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Authored | 600.491 ns ± 6.5204 ns | 1.87 | 0 B | 576.919 ns ± 7.3426 ns | 1.96 | 0 B |
| Enum.TryParse (exact; path/query/header today) | ClrName | 136.081 ns ± 3.0543 ns | 1.00 | 0 B | 139.817 ns ± 1.4818 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | ClrName | 186.370 ns ± 1.8463 ns | 1.37 | 0 B | 169.464 ns ± 3.5049 ns | 1.21 | 0 B |
| Specialized codec (span) | ClrName | 588.030 ns ± 3.5699 ns | 4.32 | 0 B | 596.332 ns ± 10.3259 ns | 4.27 | 0 B |
| Generic codec (static abstract) | ClrName | 607.121 ns ± 4.9646 ns | 4.46 | 0 B | 584.690 ns ± 7.0127 ns | 4.18 | 0 B |
| Specialized adapter TryParse | ClrName | 603.603 ns ± 7.8545 ns | 4.44 | 0 B | 598.831 ns ± 16.6771 ns | 4.28 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | ClrName | 590.797 ns ± 6.1481 ns | 4.34 | 0 B | 585.778 ns ± 4.7611 ns | 4.19 | 0 B |
| Enum.TryParse (exact; path/query/header today) | IgnoreCase | 321.316 ns ± 2.2442 ns | 1.00 | 0 B | 290.865 ns ± 4.6196 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | IgnoreCase | 414.950 ns ± 3.8030 ns | 1.29 | 0 B | 400.325 ns ± 5.5256 ns | 1.38 | 0 B |
| Specialized codec (span) | IgnoreCase | 1,165.303 ns ± 7.4060 ns | 3.63 | 0 B | 1,150.500 ns ± 17.1756 ns | 3.96 | 0 B |
| Generic codec (static abstract) | IgnoreCase | 1,169.218 ns ± 12.0332 ns | 3.64 | 0 B | 1,135.019 ns ± 12.2839 ns | 3.90 | 0 B |
| Specialized adapter TryParse | IgnoreCase | 1,164.440 ns ± 26.2268 ns | 3.62 | 0 B | 1,138.144 ns ± 10.3166 ns | 3.91 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | IgnoreCase | 1,159.784 ns ± 5.6536 ns | 3.61 | 0 B | 1,155.965 ns ± 11.3900 ns | 3.97 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Invalid | 317.970 ns ± 4.2177 ns | 1.00 | 0 B | 280.026 ns ± 4.6453 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Invalid | 415.142 ns ± 13.8344 ns | 1.31 | 0 B | 369.924 ns ± 6.3128 ns | 1.32 | 0 B |
| Specialized codec (span) | Invalid | 1,315.354 ns ± 13.6821 ns | 4.14 | 0 B | 1,329.426 ns ± 42.9403 ns | 4.75 | 0 B |
| Generic codec (static abstract) | Invalid | 1,349.555 ns ± 18.8219 ns | 4.24 | 0 B | 1,340.901 ns ± 28.9946 ns | 4.79 | 0 B |
| Specialized adapter TryParse | Invalid | 1,317.066 ns ± 16.9234 ns | 4.14 | 0 B | 1,290.716 ns ± 11.1993 ns | 4.61 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Invalid | 1,334.543 ns ± 4.8108 ns | 4.20 | 0 B | 1,335.880 ns ± 19.6928 ns | 4.77 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Mixed | 258.436 ns ± 5.4775 ns | 1.00 | 0 B | 265.465 ns ± 5.4741 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Mixed | 348.429 ns ± 8.6238 ns | 1.35 | 0 B | 330.225 ns ± 5.3526 ns | 1.24 | 0 B |
| Specialized codec (span) | Mixed | 877.358 ns ± 11.5640 ns | 3.40 | 0 B | 859.008 ns ± 16.9454 ns | 3.24 | 0 B |
| Generic codec (static abstract) | Mixed | 891.467 ns ± 8.4997 ns | 3.45 | 0 B | 890.302 ns ± 10.5915 ns | 3.35 | 0 B |
| Specialized adapter TryParse | Mixed | 888.955 ns ± 4.7926 ns | 3.44 | 0 B | 864.828 ns ± 11.4908 ns | 3.26 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Mixed | 892.847 ns ± 10.7581 ns | 3.46 | 0 B | 882.571 ns ± 9.0745 ns | 3.33 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Ordinal | 4.764 ns ± 0.0368 ns | 1.00 | 0 B | 4.888 ns ± 0.0356 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Ordinal | 4.809 ns ± 0.0593 ns | 1.01 | 0 B | 4.852 ns ± 0.0395 ns | 0.99 | 0 B |
| Specialized codec (span) | Ordinal | 1,095.209 ns ± 3.6288 ns | 229.89 | 0 B | 1,101.686 ns ± 12.1214 ns | 225.41 | 0 B |
| Generic codec (static abstract) | Ordinal | 1,114.382 ns ± 7.6090 ns | 233.92 | 0 B | 1,116.714 ns ± 17.8511 ns | 228.48 | 0 B |
| Specialized adapter TryParse | Ordinal | 1,099.517 ns ± 3.5598 ns | 230.80 | 0 B | 1,098.461 ns ± 9.8088 ns | 224.75 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Ordinal | 1,113.670 ns ± 7.7861 ns | 233.77 | 0 B | 1,112.112 ns ± 11.4824 ns | 227.54 | 0 B |
