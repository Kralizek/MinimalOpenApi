# Benchmark summary (#141 spike)

Mean ± error (99.9% CI half-width), allocated bytes per operation. Ratio is against the class baseline
row *within the same parameter group*. In-process toolchain, 4 warmup + 12 x 150 ms iterations.

## FormatSize100

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Enum.ToString |  | 5.699 ns ± 0.0716 ns | 1.00 | 24 B | 5.201 ns ± 0.1032 ns | 1.00 | 24 B |
| Specialized codec Format |  | 2.223 ns ± 0.0385 ns | 0.39 | 0 B | 1.997 ns ± 0.0450 ns | 0.38 | 0 B |
| Generic codec Format (static abstract) |  | 2.240 ns ± 0.0506 ns | 0.39 | 0 B | 2.239 ns ± 0.0162 ns | 0.43 | 0 B |

## FormatSize20

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Enum.ToString |  | 5.603 ns ± 0.0734 ns | 1.00 | 24 B | 4.975 ns ± 0.1236 ns | 1.00 | 24 B |
| Specialized codec Format |  | 1.911 ns ± 0.0285 ns | 0.34 | 0 B | 1.897 ns ± 0.0198 ns | 0.38 | 0 B |
| Generic codec Format (static abstract) |  | 2.154 ns ± 0.0264 ns | 0.38 | 0 B | 1.890 ns ± 0.0359 ns | 0.38 | 0 B |

## FormatSize3

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Enum.ToString |  | 5.511 ns ± 0.1536 ns | 1.00 | 24 B | 5.176 ns ± 0.1819 ns | 1.00 | 24 B |
| Specialized codec Format |  | 1.464 ns ± 0.0099 ns | 0.27 | 0 B | 1.654 ns ± 0.0209 ns | 0.32 | 0 B |
| Generic codec Format (static abstract) |  | 1.553 ns ± 0.0083 ns | 0.28 | 0 B | 1.450 ns ± 0.0253 ns | 0.28 | 0 B |

## FormatSize500

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Enum.ToString |  | 5.638 ns ± 0.0739 ns | 1.00 | 24 B | 5.882 ns ± 0.0653 ns | 1.00 | 24 B |
| Specialized codec Format |  | 2.234 ns ± 0.0196 ns | 0.40 | 0 B | 2.057 ns ± 0.0340 ns | 0.35 | 0 B |
| Generic codec Format (static abstract) |  | 2.254 ns ± 0.0352 ns | 0.40 | 0 B | 2.010 ns ± 0.0250 ns | 0.34 | 0 B |

## HttpBindingOnly

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| InvokeEndpoint | adapter-generic | 1.603 μs ± 0.0994 μs |  | 3.63 KB | 1.484 μs ± 0.0206 μs |  | 3.66 KB |
| InvokeEndpoint | adapter-shim | 1.595 μs ± 0.0197 μs |  | 3.71 KB | 1.552 μs ± 0.0149 μs |  | 3.74 KB |
| InvokeEndpoint | adapter-specialized | 1.579 μs ± 0.0513 μs |  | 3.63 KB | 1.496 μs ± 0.0251 μs |  | 3.66 KB |
| InvokeEndpoint | native | 2.011 μs ± 0.0778 μs |  | 3.51 KB | 2.014 μs ± 0.0259 μs |  | 3.54 KB |
| InvokeEndpoint | string | 1.542 μs ± 0.0572 μs |  | 3.59 KB | 1.450 μs ± 0.0174 μs |  | 3.63 KB |

## HttpEndToEnd

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| GetWithEnumParameters | adapter-generic | 66.62 μs ± 22.539 μs |  | 13.17 KB | 40.11 μs ± 17.834 μs |  | 13.32 KB |
| GetWithEnumParameters | adapter-shim | 24.81 μs ± 3.961 μs |  | 13.21 KB | 21.37 μs ± 3.403 μs |  | 13.47 KB |
| GetWithEnumParameters | adapter-specialized | 22.01 μs ± 4.343 μs |  | 13.16 KB | 25.09 μs ± 1.209 μs |  | 13.41 KB |
| GetWithEnumParameters | native | 15.56 μs ± 1.991 μs |  | 12.93 KB | 18.14 μs ± 5.475 μs |  | 13.12 KB |
| GetWithEnumParameters | string | 13.06 μs ± 2.329 μs |  | 13.04 KB | 16.67 μs ± 3.256 μs |  | 13.17 KB |

## HttpForm

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| PostMultipart | adapter-specialized | 44.68 μs ± 5.401 μs |  | 51.28 KB | 44.91 μs ± 1.052 μs |  | 51.66 KB |
| PostMultipart | native | 45.37 μs ± 6.303 μs |  | 51 KB | 44.34 μs ± 1.714 μs |  | 51.39 KB |

## HttpStartup

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| StartAndFirstRequest | adapter-generic | 4.252 ms ± 0.3305 ms |  | 472.15 KB | 4.937 ms ± 0.1822 ms |  | 495.74 KB |
| StartAndFirstRequest | adapter-shim | 4.683 ms ± 0.1155 ms |  | 468.13 KB | 5.583 ms ± 0.2248 ms |  | 492.77 KB |
| StartAndFirstRequest | adapter-specialized | 4.958 ms ± 0.3697 ms |  | 501.99 KB | 5.920 ms ± 0.8217 ms |  | 526.61 KB |
| StartAndFirstRequest | native | 5.382 ms ± 0.2671 ms |  | 505.97 KB | 6.274 ms ± 0.3202 ms |  | 529.86 KB |
| StartAndFirstRequest | string | 2.662 ms ± 0.1656 ms |  | 425.26 KB | 2.937 ms ± 0.1025 ms |  | 449.01 KB |

## JsonCold

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| FirstRoundTrip_Baseline |  | 1.230 μs ± 0.0141 μs | 1.00 | 1.35 KB | 1.251 μs ± 0.0188 μs | 1.00 | 1.35 KB |
| FirstRoundTrip_Generic |  | 1.372 μs ± 0.0895 μs | 1.11 | 1.35 KB | 1.219 μs ± 0.0236 μs | 0.98 | 1.36 KB |
| FirstRoundTrip_Specialized |  | 1.377 μs ± 0.0286 μs | 1.12 | 1.35 KB | 1.203 μs ± 0.0221 μs | 0.96 | 1.36 KB |

## JsonEnum_Size100, Size100, Size100_

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Read_Baseline |  | 58.26 ns ± 0.884 ns | 1.00 | 48 B | 55.01 ns ± 0.638 ns | 1.00 | 48 B |
| Read_Generic |  | 56.93 ns ± 0.444 ns | 0.98 | 48 B | 53.45 ns ± 0.954 ns | 0.97 | 48 B |
| Read_Specialized |  | 52.91 ns ± 0.797 ns | 0.91 | 48 B | 51.85 ns ± 0.642 ns | 0.94 | 48 B |
| Read_Specialized_ClrAlias |  | 53.24 ns ± 0.277 ns | 0.91 | 48 B | 51.15 ns ± 0.437 ns | 0.93 | 48 B |
| Read_Baseline_MixedWithFailures |  | 1,821.98 ns ± 59.163 ns | 31.27 | 633 B | 1,757.24 ns ± 26.400 ns | 31.95 | 633 B |
| Read_Specialized_MixedWithFailures |  | 1,453.92 ns ± 36.861 ns | 24.96 | 288 B | 1,308.11 ns ± 24.714 ns | 23.78 | 288 B |
| Write_Baseline |  | 21.34 ns ± 0.199 ns | 0.37 | 0 B | 23.94 ns ± 0.252 ns | 0.44 | 0 B |
| Write_Generic |  | 23.54 ns ± 0.139 ns | 0.40 | 0 B | 21.98 ns ± 0.512 ns | 0.40 | 0 B |
| Write_Specialized |  | 23.63 ns ± 0.277 ns | 0.41 | 0 B | 22.46 ns ± 0.239 ns | 0.41 | 0 B |

## JsonEnum_Size20, Size20, Size20_

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Read_Baseline |  | 59.04 ns ± 0.461 ns | 1.00 | 48 B | 56.21 ns ± 0.770 ns | 1.00 | 48 B |
| Read_Generic |  | 52.74 ns ± 0.349 ns | 0.89 | 48 B | 49.94 ns ± 1.818 ns | 0.89 | 48 B |
| Read_Specialized |  | 52.05 ns ± 0.759 ns | 0.88 | 48 B | 55.36 ns ± 0.623 ns | 0.98 | 48 B |
| Read_Specialized_ClrAlias |  | 51.20 ns ± 0.347 ns | 0.87 | 48 B | 48.19 ns ± 0.553 ns | 0.86 | 48 B |
| Read_Baseline_MixedWithFailures |  | 1,841.71 ns ± 42.516 ns | 31.19 | 649 B | 1,742.51 ns ± 24.581 ns | 31.00 | 649 B |
| Read_Specialized_MixedWithFailures |  | 1,414.06 ns ± 18.435 ns | 23.95 | 288 B | 1,307.90 ns ± 20.588 ns | 23.27 | 288 B |
| Write_Baseline |  | 20.67 ns ± 0.259 ns | 0.35 | 0 B | 19.71 ns ± 0.317 ns | 0.35 | 0 B |
| Write_Generic |  | 23.86 ns ± 0.333 ns | 0.40 | 0 B | 21.61 ns ± 0.355 ns | 0.38 | 0 B |
| Write_Specialized |  | 23.86 ns ± 0.563 ns | 0.40 | 0 B | 22.52 ns ± 0.276 ns | 0.40 | 0 B |

## JsonEnum_Size3, Size3, Size3_

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Read_Baseline |  | 57.99 ns ± 0.741 ns | 1.00 | 48 B | 57.15 ns ± 0.611 ns | 1.00 | 48 B |
| Read_Generic |  | 52.34 ns ± 0.533 ns | 0.90 | 48 B | 49.53 ns ± 0.592 ns | 0.87 | 48 B |
| Read_Specialized |  | 50.96 ns ± 0.379 ns | 0.88 | 48 B | 48.98 ns ± 1.829 ns | 0.86 | 48 B |
| Read_Specialized_ClrAlias |  | 54.31 ns ± 0.997 ns | 0.94 | 48 B | 51.93 ns ± 1.655 ns | 0.91 | 48 B |
| Read_Baseline_MixedWithFailures |  | 1,891.51 ns ± 70.555 ns | 32.62 | 668 B | 1,800.71 ns ± 56.030 ns | 31.51 | 668 B |
| Read_Specialized_MixedWithFailures |  | 1,427.33 ns ± 31.277 ns | 24.61 | 288 B | 1,316.88 ns ± 39.038 ns | 23.04 | 288 B |
| Write_Baseline |  | 21.84 ns ± 0.454 ns | 0.38 | 0 B | 21.01 ns ± 0.742 ns | 0.37 | 0 B |
| Write_Generic |  | 23.02 ns ± 0.115 ns | 0.40 | 0 B | 21.91 ns ± 0.756 ns | 0.38 | 0 B |
| Write_Specialized |  | 22.85 ns ± 0.155 ns | 0.39 | 0 B | 21.64 ns ± 0.602 ns | 0.38 | 0 B |

## JsonEnum_Size500, Size500, Size500_

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Read_Baseline |  | 59.55 ns ± 0.619 ns | 1.00 | 48 B | 58.16 ns ± 0.940 ns | 1.00 | 48 B |
| Read_Generic |  | 57.99 ns ± 0.985 ns | 0.97 | 48 B | 52.95 ns ± 0.359 ns | 0.91 | 48 B |
| Read_Specialized |  | 56.22 ns ± 0.577 ns | 0.94 | 48 B | 52.59 ns ± 0.342 ns | 0.90 | 48 B |
| Read_Specialized_ClrAlias |  | 57.05 ns ± 0.551 ns | 0.96 | 48 B | 55.36 ns ± 0.843 ns | 0.95 | 48 B |
| Read_Baseline_MixedWithFailures |  | 1,978.61 ns ± 28.680 ns | 33.23 | 652 B | 1,868.93 ns ± 29.392 ns | 32.14 | 652 B |
| Read_Specialized_MixedWithFailures |  | 1,479.40 ns ± 25.756 ns | 24.84 | 288 B | 1,310.72 ns ± 18.443 ns | 22.54 | 288 B |
| Write_Baseline |  | 20.97 ns ± 0.140 ns | 0.35 | 0 B | 20.41 ns ± 0.182 ns | 0.35 | 0 B |
| Write_Generic |  | 23.42 ns ± 0.327 ns | 0.39 | 0 B | 21.02 ns ± 0.329 ns | 0.36 | 0 B |
| Write_Specialized |  | 22.82 ns ± 0.367 ns | 0.38 | 0 B | 21.51 ns ± 0.289 ns | 0.37 | 0 B |

## JsonShapes

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Order_Read_Baseline |  | 1,761.31 ns ± 24.538 ns | 1.00 | 2208 B | 1,649.50 ns ± 20.692 ns | 1.00 | 2208 B |
| Order_Read_Generic |  | 1,694.87 ns ± 25.413 ns | 0.96 | 2208 B | 1,605.56 ns ± 21.904 ns | 0.97 | 2208 B |
| Order_Read_Specialized |  | 1,621.17 ns ± 30.778 ns | 0.92 | 2208 B | 1,587.70 ns ± 31.668 ns | 0.96 | 2208 B |
| Order_Write_Baseline |  | 562.48 ns ± 5.770 ns | 0.32 | 312 B | 561.47 ns ± 9.364 ns | 0.34 | 312 B |
| Order_Write_Generic |  | 776.52 ns ± 7.375 ns | 0.44 | 312 B | 764.28 ns ± 12.213 ns | 0.46 | 312 B |
| Order_Write_Specialized |  | 757.30 ns ± 19.309 ns | 0.43 | 312 B | 739.11 ns ± 8.355 ns | 0.45 | 312 B |
| Array16_Read_Baseline |  | 555.81 ns ± 4.377 ns | 0.32 | 304 B | 529.41 ns ± 7.970 ns | 0.32 | 304 B |
| Array16_Read_Specialized |  | 532.23 ns ± 5.100 ns | 0.30 | 304 B | 509.17 ns ± 12.272 ns | 0.31 | 304 B |
| DictionaryKeys20_Write_Baseline |  | 244.33 ns ± 6.300 ns | 0.14 | 0 B | 237.76 ns ± 2.795 ns | 0.14 | 0 B |
| DictionaryKeys20_Write_Specialized |  | 326.64 ns ± 5.716 ns | 0.19 | 0 B | 314.08 ns ± 4.744 ns | 0.19 | 0 B |
| Union_ReadEnumCase_Baseline |  | 82.65 ns ± 1.512 ns | 0.05 | 72 B | 79.16 ns ± 1.650 ns | 0.05 | 72 B |
| Union_ReadEnumCase_Specialized |  | 84.76 ns ± 0.510 ns | 0.05 | 72 B | 75.33 ns ± 1.145 ns | 0.05 | 72 B |
| Union_ReadObjectCase_Baseline |  | 428.23 ns ± 12.349 ns | 0.24 | 656 B | 401.47 ns ± 5.327 ns | 0.24 | 656 B |
| Union_ReadObjectCase_Specialized |  | 441.09 ns ± 14.192 ns | 0.25 | 656 B | 399.10 ns ± 6.788 ns | 0.24 | 656 B |
| TokenUnion_ReadEnumCase_Baseline |  | 76.12 ns ± 0.881 ns | 0.04 | 72 B | 67.31 ns ± 0.914 ns | 0.04 | 72 B |
| TokenUnion_ReadEnumCase_Specialized |  | 77.38 ns ± 1.453 ns | 0.04 | 72 B | 68.21 ns ± 0.774 ns | 0.04 | 72 B |

## ParseSize100

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Enum.TryParse (exact; path/query/header today) | Authored | 83.422 ns ± 0.3934 ns | 1.00 | 0 B | 86.844 ns ± 0.6153 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Authored | 88.642 ns ± 0.9215 ns | 1.06 | 0 B | 89.041 ns ± 2.5346 ns | 1.03 | 0 B |
| Specialized codec (span) | Authored | 9.406 ns ± 0.0706 ns | 0.11 | 0 B | 9.051 ns ± 0.0576 ns | 0.10 | 0 B |
| Generic codec (static abstract) | Authored | 9.612 ns ± 0.0798 ns | 0.12 | 0 B | 9.239 ns ± 0.1086 ns | 0.11 | 0 B |
| Specialized adapter TryParse | Authored | 9.488 ns ± 0.0708 ns | 0.11 | 0 B | 9.367 ns ± 0.0978 ns | 0.11 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Authored | 9.479 ns ± 0.0568 ns | 0.11 | 0 B | 9.238 ns ± 0.1310 ns | 0.11 | 0 B |
| Enum.TryParse (exact; path/query/header today) | ClrName | 37.973 ns ± 0.6792 ns | 1.00 | 0 B | 42.387 ns ± 0.6562 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | ClrName | 44.360 ns ± 0.3697 ns | 1.17 | 0 B | 30.526 ns ± 0.7374 ns | 0.72 | 0 B |
| Specialized codec (span) | ClrName | 9.794 ns ± 0.1121 ns | 0.26 | 0 B | 9.528 ns ± 0.1036 ns | 0.22 | 0 B |
| Generic codec (static abstract) | ClrName | 9.455 ns ± 0.0870 ns | 0.25 | 0 B | 9.557 ns ± 0.1061 ns | 0.23 | 0 B |
| Specialized adapter TryParse | ClrName | 9.994 ns ± 0.1304 ns | 0.26 | 0 B | 9.378 ns ± 0.0836 ns | 0.22 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | ClrName | 9.578 ns ± 0.1452 ns | 0.25 | 0 B | 9.688 ns ± 0.0792 ns | 0.23 | 0 B |
| Enum.TryParse (exact; path/query/header today) | IgnoreCase | 83.042 ns ± 1.1346 ns | 1.00 | 0 B | 87.001 ns ± 0.6940 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | IgnoreCase | 87.200 ns ± 1.9536 ns | 1.05 | 0 B | 91.283 ns ± 3.4102 ns | 1.05 | 0 B |
| Specialized codec (span) | IgnoreCase | 10.749 ns ± 0.1333 ns | 0.13 | 0 B | 9.803 ns ± 0.2025 ns | 0.11 | 0 B |
| Generic codec (static abstract) | IgnoreCase | 10.600 ns ± 0.0846 ns | 0.13 | 0 B | 9.948 ns ± 0.1311 ns | 0.11 | 0 B |
| Specialized adapter TryParse | IgnoreCase | 10.255 ns ± 0.1311 ns | 0.12 | 0 B | 10.013 ns ± 0.1625 ns | 0.12 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | IgnoreCase | 10.716 ns ± 0.1283 ns | 0.13 | 0 B | 10.369 ns ± 0.1743 ns | 0.12 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Invalid | 80.357 ns ± 2.7804 ns | 1.00 | 0 B | 87.907 ns ± 0.8296 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Invalid | 94.923 ns ± 4.0254 ns | 1.18 | 0 B | 89.116 ns ± 1.4861 ns | 1.01 | 0 B |
| Specialized codec (span) | Invalid | 21.941 ns ± 0.5489 ns | 0.27 | 0 B | 17.053 ns ± 0.0794 ns | 0.19 | 0 B |
| Generic codec (static abstract) | Invalid | 29.455 ns ± 0.2841 ns | 0.37 | 0 B | 23.960 ns ± 0.2218 ns | 0.27 | 0 B |
| Specialized adapter TryParse | Invalid | 21.956 ns ± 0.7904 ns | 0.27 | 0 B | 17.418 ns ± 0.2569 ns | 0.20 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Invalid | 29.631 ns ± 0.9273 ns | 0.37 | 0 B | 24.542 ns ± 0.2819 ns | 0.28 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Mixed | 62.930 ns ± 0.4539 ns | 1.00 | 0 B | 66.282 ns ± 0.3102 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Mixed | 67.548 ns ± 1.0078 ns | 1.07 | 0 B | 62.978 ns ± 1.4976 ns | 0.95 | 0 B |
| Specialized codec (span) | Mixed | 11.254 ns ± 0.1280 ns | 0.18 | 0 B | 10.325 ns ± 0.1160 ns | 0.16 | 0 B |
| Generic codec (static abstract) | Mixed | 12.021 ns ± 0.1236 ns | 0.19 | 0 B | 10.871 ns ± 0.1465 ns | 0.16 | 0 B |
| Specialized adapter TryParse | Mixed | 11.172 ns ± 0.1337 ns | 0.18 | 0 B | 10.322 ns ± 0.0563 ns | 0.16 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Mixed | 11.836 ns ± 0.1264 ns | 0.19 | 0 B | 11.212 ns ± 0.0496 ns | 0.17 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Ordinal | 4.403 ns ± 0.0615 ns | 1.00 | 0 B | 4.595 ns ± 0.0374 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Ordinal | 4.406 ns ± 0.0260 ns | 1.00 | 0 B | 4.498 ns ± 0.0463 ns | 0.98 | 0 B |
| Specialized codec (span) | Ordinal | 2.694 ns ± 0.0202 ns | 0.61 | 0 B | 2.515 ns ± 0.0295 ns | 0.55 | 0 B |
| Generic codec (static abstract) | Ordinal | 2.887 ns ± 0.0163 ns | 0.66 | 0 B | 2.825 ns ± 0.0669 ns | 0.61 | 0 B |
| Specialized adapter TryParse | Ordinal | 2.679 ns ± 0.0222 ns | 0.61 | 0 B | 2.875 ns ± 0.0529 ns | 0.63 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Ordinal | 2.901 ns ± 0.0293 ns | 0.66 | 0 B | 2.832 ns ± 0.0741 ns | 0.62 | 0 B |

## ParseSize20

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Enum.TryParse (exact; path/query/header today) | Authored | 15.001 ns ± 0.1735 ns | 1.00 | 0 B | 23.072 ns ± 0.5544 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Authored | 22.271 ns ± 0.4574 ns | 1.48 | 0 B | 16.423 ns ± 0.4876 ns | 0.71 | 0 B |
| Specialized codec (span) | Authored | 2.576 ns ± 0.0300 ns | 0.17 | 0 B | 2.651 ns ± 0.0837 ns | 0.11 | 0 B |
| Generic codec (static abstract) | Authored | 2.325 ns ± 0.0242 ns | 0.15 | 0 B | 2.351 ns ± 0.0572 ns | 0.10 | 0 B |
| Specialized adapter TryParse | Authored | 2.530 ns ± 0.0350 ns | 0.17 | 0 B | 2.647 ns ± 0.0651 ns | 0.11 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Authored | 2.354 ns ± 0.0172 ns | 0.16 | 0 B | 2.312 ns ± 0.0399 ns | 0.10 | 0 B |
| Enum.TryParse (exact; path/query/header today) | ClrName | 10.444 ns ± 0.1829 ns | 1.00 | 0 B | 11.820 ns ± 0.2065 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | ClrName | 15.746 ns ± 0.3296 ns | 1.51 | 0 B | 10.924 ns ± 0.1528 ns | 0.92 | 0 B |
| Specialized codec (span) | ClrName | 2.798 ns ± 0.0214 ns | 0.27 | 0 B | 2.916 ns ± 0.0663 ns | 0.25 | 0 B |
| Generic codec (static abstract) | ClrName | 2.609 ns ± 0.0229 ns | 0.25 | 0 B | 2.481 ns ± 0.0587 ns | 0.21 | 0 B |
| Specialized adapter TryParse | ClrName | 2.760 ns ± 0.0218 ns | 0.26 | 0 B | 2.896 ns ± 0.0435 ns | 0.25 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | ClrName | 2.586 ns ± 0.0220 ns | 0.25 | 0 B | 2.475 ns ± 0.0617 ns | 0.21 | 0 B |
| Enum.TryParse (exact; path/query/header today) | IgnoreCase | 14.882 ns ± 0.1984 ns | 1.00 | 0 B | 22.718 ns ± 0.4522 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | IgnoreCase | 22.061 ns ± 0.2741 ns | 1.48 | 0 B | 15.989 ns ± 0.3636 ns | 0.70 | 0 B |
| Specialized codec (span) | IgnoreCase | 8.157 ns ± 0.1178 ns | 0.55 | 0 B | 6.347 ns ± 0.1542 ns | 0.28 | 0 B |
| Generic codec (static abstract) | IgnoreCase | 4.042 ns ± 0.0418 ns | 0.27 | 0 B | 3.945 ns ± 0.0561 ns | 0.17 | 0 B |
| Specialized adapter TryParse | IgnoreCase | 8.039 ns ± 0.1106 ns | 0.54 | 0 B | 6.295 ns ± 0.0804 ns | 0.28 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | IgnoreCase | 3.989 ns ± 0.0507 ns | 0.27 | 0 B | 3.950 ns ± 0.0799 ns | 0.17 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Invalid | 15.202 ns ± 0.2427 ns | 1.00 | 0 B | 23.012 ns ± 0.1032 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Invalid | 22.956 ns ± 0.1728 ns | 1.51 | 0 B | 15.313 ns ± 0.2031 ns | 0.67 | 0 B |
| Specialized codec (span) | Invalid | 6.317 ns ± 0.0494 ns | 0.42 | 0 B | 5.234 ns ± 0.0308 ns | 0.23 | 0 B |
| Generic codec (static abstract) | Invalid | 6.809 ns ± 0.1111 ns | 0.45 | 0 B | 5.866 ns ± 0.0363 ns | 0.25 | 0 B |
| Specialized adapter TryParse | Invalid | 6.345 ns ± 0.1642 ns | 0.42 | 0 B | 5.028 ns ± 0.0263 ns | 0.22 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Invalid | 6.713 ns ± 0.0512 ns | 0.44 | 0 B | 5.893 ns ± 0.0556 ns | 0.26 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Mixed | 13.414 ns ± 0.2373 ns | 1.00 | 0 B | 16.169 ns ± 0.4393 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Mixed | 18.576 ns ± 0.1945 ns | 1.38 | 0 B | 13.665 ns ± 0.1304 ns | 0.85 | 0 B |
| Specialized codec (span) | Mixed | 4.685 ns ± 0.1118 ns | 0.35 | 0 B | 4.218 ns ± 0.0341 ns | 0.26 | 0 B |
| Generic codec (static abstract) | Mixed | 4.247 ns ± 0.0507 ns | 0.32 | 0 B | 3.954 ns ± 0.0951 ns | 0.24 | 0 B |
| Specialized adapter TryParse | Mixed | 4.656 ns ± 0.0797 ns | 0.35 | 0 B | 4.225 ns ± 0.0717 ns | 0.26 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Mixed | 4.178 ns ± 0.0524 ns | 0.31 | 0 B | 3.995 ns ± 0.0750 ns | 0.25 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Ordinal | 4.246 ns ± 0.0475 ns | 1.00 | 0 B | 4.265 ns ± 0.0411 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Ordinal | 4.484 ns ± 0.1271 ns | 1.06 | 0 B | 4.332 ns ± 0.0605 ns | 1.02 | 0 B |
| Specialized codec (span) | Ordinal | 4.725 ns ± 0.0488 ns | 1.11 | 0 B | 4.564 ns ± 0.0327 ns | 1.07 | 0 B |
| Generic codec (static abstract) | Ordinal | 4.534 ns ± 0.0422 ns | 1.07 | 0 B | 4.698 ns ± 0.0753 ns | 1.10 | 0 B |
| Specialized adapter TryParse | Ordinal | 4.725 ns ± 0.0639 ns | 1.11 | 0 B | 4.418 ns ± 0.0761 ns | 1.04 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Ordinal | 4.489 ns ± 0.0423 ns | 1.06 | 0 B | 4.642 ns ± 0.0302 ns | 1.09 | 0 B |

## ParseSize3

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Enum.TryParse (exact; path/query/header today) | Authored | 6.689 ns ± 0.0689 ns | 1.00 | 0 B | 7.1205 ns ± 0.0966 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Authored | 8.049 ns ± 0.1328 ns | 1.20 | 0 B | 7.1728 ns ± 0.0468 ns | 1.01 | 0 B |
| Specialized codec (span) | Authored | 1.620 ns ± 0.0203 ns | 0.24 | 0 B | 1.7531 ns ± 0.0231 ns | 0.25 | 0 B |
| Generic codec (static abstract) | Authored | 1.397 ns ± 0.0177 ns | 0.21 | 0 B | 1.5006 ns ± 0.0091 ns | 0.21 | 0 B |
| Specialized adapter TryParse | Authored | 1.170 ns ± 0.0094 ns | 0.17 | 0 B | 1.1520 ns ± 0.0162 ns | 0.16 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Authored | 1.103 ns ± 0.0214 ns | 0.16 | 0 B | 0.9072 ns ± 0.0161 ns | 0.13 | 0 B |
| Enum.TryParse (exact; path/query/header today) | ClrName | 7.371 ns ± 0.1224 ns | 1.00 | 0 B | 6.1883 ns ± 0.1347 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | ClrName | 14.779 ns ± 0.1601 ns | 2.01 | 0 B | 7.7009 ns ± 0.1092 ns | 1.24 | 0 B |
| Specialized codec (span) | ClrName | 2.373 ns ± 0.0311 ns | 0.32 | 0 B | 2.3687 ns ± 0.0431 ns | 0.38 | 0 B |
| Generic codec (static abstract) | ClrName | 2.096 ns ± 0.0228 ns | 0.28 | 0 B | 2.8687 ns ± 0.0342 ns | 0.46 | 0 B |
| Specialized adapter TryParse | ClrName | 2.370 ns ± 0.0225 ns | 0.32 | 0 B | 2.1543 ns ± 0.0108 ns | 0.35 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | ClrName | 2.334 ns ± 0.0460 ns | 0.32 | 0 B | 1.6966 ns ± 0.0205 ns | 0.27 | 0 B |
| Enum.TryParse (exact; path/query/header today) | IgnoreCase | 6.690 ns ± 0.0703 ns | 1.00 | 0 B | 7.1620 ns ± 0.0827 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | IgnoreCase | 8.135 ns ± 0.1604 ns | 1.22 | 0 B | 7.2585 ns ± 0.0857 ns | 1.01 | 0 B |
| Specialized codec (span) | IgnoreCase | 11.443 ns ± 0.0415 ns | 1.71 | 0 B | 8.7950 ns ± 0.2447 ns | 1.23 | 0 B |
| Generic codec (static abstract) | IgnoreCase | 4.111 ns ± 0.0572 ns | 0.61 | 0 B | 4.9898 ns ± 0.0879 ns | 0.70 | 0 B |
| Specialized adapter TryParse | IgnoreCase | 11.267 ns ± 0.1219 ns | 1.68 | 0 B | 7.9312 ns ± 0.0922 ns | 1.11 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | IgnoreCase | 4.840 ns ± 0.0375 ns | 0.72 | 0 B | 3.5421 ns ± 0.0224 ns | 0.49 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Invalid | 6.447 ns ± 0.0487 ns | 1.00 | 0 B | 6.8473 ns ± 0.1863 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Invalid | 7.586 ns ± 0.2783 ns | 1.18 | 0 B | 7.2641 ns ± 0.1070 ns | 1.06 | 0 B |
| Specialized codec (span) | Invalid | 4.209 ns ± 0.0791 ns | 0.65 | 0 B | 4.8544 ns ± 0.0435 ns | 0.71 | 0 B |
| Generic codec (static abstract) | Invalid | 3.431 ns ± 0.0612 ns | 0.53 | 0 B | 4.5910 ns ± 0.0753 ns | 0.67 | 0 B |
| Specialized adapter TryParse | Invalid | 4.463 ns ± 0.0805 ns | 0.69 | 0 B | 4.2676 ns ± 0.0265 ns | 0.62 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Invalid | 4.354 ns ± 0.0813 ns | 0.68 | 0 B | 3.0400 ns ± 0.0812 ns | 0.44 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Mixed | 6.304 ns ± 0.1484 ns | 1.00 | 0 B | 6.2919 ns ± 0.0709 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Mixed | 9.225 ns ± 0.2545 ns | 1.46 | 0 B | 7.2591 ns ± 0.0685 ns | 1.15 | 0 B |
| Specialized codec (span) | Mixed | 4.566 ns ± 0.0235 ns | 0.72 | 0 B | 4.3955 ns ± 0.0399 ns | 0.70 | 0 B |
| Generic codec (static abstract) | Mixed | 2.887 ns ± 0.0311 ns | 0.46 | 0 B | 3.5603 ns ± 0.0814 ns | 0.57 | 0 B |
| Specialized adapter TryParse | Mixed | 4.536 ns ± 0.0538 ns | 0.72 | 0 B | 3.7954 ns ± 0.0588 ns | 0.60 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Mixed | 3.182 ns ± 0.0253 ns | 0.50 | 0 B | 2.3378 ns ± 0.0545 ns | 0.37 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Ordinal | 4.178 ns ± 0.0122 ns | 1.00 | 0 B | 4.3490 ns ± 0.0348 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Ordinal | 4.183 ns ± 0.0295 ns | 1.00 | 0 B | 3.9959 ns ± 0.0573 ns | 0.92 | 0 B |
| Specialized codec (span) | Ordinal | 2.880 ns ± 0.0129 ns | 0.69 | 0 B | 3.4929 ns ± 0.0499 ns | 0.80 | 0 B |
| Generic codec (static abstract) | Ordinal | 3.220 ns ± 0.0714 ns | 0.77 | 0 B | 4.2321 ns ± 0.0555 ns | 0.97 | 0 B |
| Specialized adapter TryParse | Ordinal | 3.167 ns ± 0.0594 ns | 0.76 | 0 B | 2.7843 ns ± 0.0404 ns | 0.64 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Ordinal | 4.137 ns ± 0.0287 ns | 0.99 | 0 B | 2.5878 ns ± 0.0659 ns | 0.60 | 0 B |

## ParseSize500

| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |
|---|---|---:|---:|---:|---:|---:|---:|
| Enum.TryParse (exact; path/query/header today) | Authored | 345.935 ns ± 5.1135 ns | 1.00 | 0 B | 304.755 ns ± 3.3889 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Authored | 415.456 ns ± 5.1967 ns | 1.20 | 0 B | 416.065 ns ± 4.1734 ns | 1.37 | 0 B |
| Specialized codec (span) | Authored | 11.088 ns ± 0.0882 ns | 0.03 | 0 B | 10.540 ns ± 0.0894 ns | 0.03 | 0 B |
| Generic codec (static abstract) | Authored | 11.111 ns ± 0.0695 ns | 0.03 | 0 B | 10.437 ns ± 0.0357 ns | 0.03 | 0 B |
| Specialized adapter TryParse | Authored | 11.134 ns ± 0.0654 ns | 0.03 | 0 B | 10.473 ns ± 0.0395 ns | 0.03 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Authored | 11.130 ns ± 0.1598 ns | 0.03 | 0 B | 10.659 ns ± 0.2747 ns | 0.03 | 0 B |
| Enum.TryParse (exact; path/query/header today) | ClrName | 140.970 ns ± 2.6026 ns | 1.00 | 0 B | 147.080 ns ± 1.2033 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | ClrName | 194.010 ns ± 1.9514 ns | 1.38 | 0 B | 172.678 ns ± 2.6633 ns | 1.17 | 0 B |
| Specialized codec (span) | ClrName | 11.807 ns ± 0.0843 ns | 0.08 | 0 B | 11.276 ns ± 0.0394 ns | 0.08 | 0 B |
| Generic codec (static abstract) | ClrName | 11.717 ns ± 0.0796 ns | 0.08 | 0 B | 11.556 ns ± 0.1132 ns | 0.08 | 0 B |
| Specialized adapter TryParse | ClrName | 11.622 ns ± 0.0943 ns | 0.08 | 0 B | 11.357 ns ± 0.1528 ns | 0.08 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | ClrName | 11.717 ns ± 0.1805 ns | 0.08 | 0 B | 11.759 ns ± 0.1096 ns | 0.08 | 0 B |
| Enum.TryParse (exact; path/query/header today) | IgnoreCase | 338.651 ns ± 8.7923 ns | 1.00 | 0 B | 304.079 ns ± 5.7524 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | IgnoreCase | 414.898 ns ± 6.7081 ns | 1.23 | 0 B | 417.870 ns ± 7.1149 ns | 1.37 | 0 B |
| Specialized codec (span) | IgnoreCase | 16.018 ns ± 0.2302 ns | 0.05 | 0 B | 13.681 ns ± 0.1501 ns | 0.05 | 0 B |
| Generic codec (static abstract) | IgnoreCase | 16.276 ns ± 0.1619 ns | 0.05 | 0 B | 14.490 ns ± 0.2693 ns | 0.05 | 0 B |
| Specialized adapter TryParse | IgnoreCase | 16.019 ns ± 0.2340 ns | 0.05 | 0 B | 14.441 ns ± 0.2408 ns | 0.05 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | IgnoreCase | 16.642 ns ± 0.3059 ns | 0.05 | 0 B | 14.457 ns ± 0.3050 ns | 0.05 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Invalid | 328.551 ns ± 4.5906 ns | 1.00 | 0 B | 280.694 ns ± 4.0017 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Invalid | 419.145 ns ± 6.5653 ns | 1.28 | 0 B | 414.128 ns ± 11.5209 ns | 1.48 | 0 B |
| Specialized codec (span) | Invalid | 99.704 ns ± 2.4138 ns | 0.30 | 0 B | 71.499 ns ± 1.2355 ns | 0.25 | 0 B |
| Generic codec (static abstract) | Invalid | 138.622 ns ± 2.0506 ns | 0.42 | 0 B | 113.516 ns ± 3.1071 ns | 0.40 | 0 B |
| Specialized adapter TryParse | Invalid | 102.876 ns ± 1.8053 ns | 0.31 | 0 B | 70.610 ns ± 1.1589 ns | 0.25 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Invalid | 136.823 ns ± 1.1593 ns | 0.42 | 0 B | 113.061 ns ± 1.7406 ns | 0.40 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Mixed | 277.598 ns ± 3.8912 ns | 1.00 | 0 B | 269.656 ns ± 7.1625 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Mixed | 347.569 ns ± 7.5990 ns | 1.25 | 0 B | 320.267 ns ± 6.0170 ns | 1.19 | 0 B |
| Specialized codec (span) | Mixed | 31.031 ns ± 1.1987 ns | 0.11 | 0 B | 21.382 ns ± 0.5925 ns | 0.08 | 0 B |
| Generic codec (static abstract) | Mixed | 43.484 ns ± 1.3359 ns | 0.16 | 0 B | 35.825 ns ± 1.0782 ns | 0.13 | 0 B |
| Specialized adapter TryParse | Mixed | 30.195 ns ± 1.4939 ns | 0.11 | 0 B | 21.408 ns ± 0.4334 ns | 0.08 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Mixed | 43.980 ns ± 2.0041 ns | 0.16 | 0 B | 35.411 ns ± 0.3032 ns | 0.13 | 0 B |
| Enum.TryParse (exact; path/query/header today) | Ordinal | 4.894 ns ± 0.1285 ns | 1.00 | 0 B | 4.742 ns ± 0.0499 ns | 1.00 | 0 B |
| Enum.TryParse ignoreCase (JSON/form today) | Ordinal | 4.792 ns ± 0.0747 ns | 0.98 | 0 B | 4.734 ns ± 0.0650 ns | 1.00 | 0 B |
| Specialized codec (span) | Ordinal | 4.527 ns ± 0.0339 ns | 0.93 | 0 B | 3.804 ns ± 0.0601 ns | 0.80 | 0 B |
| Generic codec (static abstract) | Ordinal | 4.268 ns ± 0.0416 ns | 0.87 | 0 B | 4.033 ns ± 0.0700 ns | 0.85 | 0 B |
| Specialized adapter TryParse | Ordinal | 4.407 ns ± 0.0531 ns | 0.90 | 0 B | 3.775 ns ± 0.0291 ns | 0.80 | 0 B |
| Generic adapter EnumParameter<T,TCodec> | Ordinal | 4.168 ns ± 0.0311 ns | 0.85 | 0 B | 3.857 ns ± 0.0295 ns | 0.81 | 0 B |
