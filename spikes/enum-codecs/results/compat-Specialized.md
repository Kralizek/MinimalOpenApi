# Compatibility: Specialized vs Baseline

## Summary

| kind | strategy | class | count |
|---|---|---|---|
| http | A | now accepted | 56 |
| http | A | now rejected | 51 |
| http | A | same | 78 |
| http | A | value/output changed | 3 |
| http | B | error changed | 40 |
| http | B | now accepted | 56 |
| http | B | now rejected | 51 |
| http | B | same | 38 |
| http | B | value/output changed | 3 |
| http | C | new location | 5 |
| http | moa | now accepted | 4 |
| http | moa | same | 190 |
| http | moa | value/output changed | 2 |
| json | consumer: Converters.Add(JsonStringEnumConverter()) | now rejected | 2 |
| json | consumer: Converters.Add(JsonStringEnumConverter()) | same | 14 |
| json | consumer: Converters.Add(JsonStringEnumConverter(KebabCaseLower)) | now rejected | 2 |
| json | consumer: Converters.Add(JsonStringEnumConverter(KebabCaseLower)) | same | 14 |
| json | consumer: Converters.Add(JsonStringEnumConverter(allowIntegerValues:false)) | same | 16 |
| json | consumer: PropertyNameCaseInsensitive=false, strict numbers | now accepted | 4 |
| json | consumer: PropertyNameCaseInsensitive=false, strict numbers | now rejected | 5 |
| json | consumer: PropertyNameCaseInsensitive=false, strict numbers | same | 6 |
| json | consumer: PropertyNameCaseInsensitive=false, strict numbers | value/output changed | 1 |
| json | host-options | now accepted | 63 |
| json | host-options | now rejected | 102 |
| json | host-options | same | 173 |
| json | host-options | value/output changed | 26 |
| json | moa | now accepted | 3 |
| json | moa | now rejected | 2 |
| json | moa | same | 2 |
| json | moa | value/output changed | 2 |

- `http` Baseline: 0 outcome(s) differ between net10.0 and net11.0
- `http` Specialized: 0 outcome(s) differ between net10.0 and net11.0

## http (net10.0)

`# mode=Baseline runtime=.NET 10.0.15 System.Text.Json=11.0.0.0`  
`# mode=Specialized runtime=.NET 10.0.15 System.Text.Json=11.0.0.0`

| class | area | location | strategy | input | baseline | experimental |
|---|---|---|---|---|---|---|
| now accepted | binding | path | A | `in-transit` | 400 | 200 InTransit |
| now accepted | binding | query | A | `in-transit` | 400 | 200 InTransit |
| now accepted | binding | header | A | `in-transit` | 400 | 200 InTransit |
| now accepted | binding | query-required | A | `in-transit` | 400 | 200 InTransit |
| now accepted | binding | form | A | `in-transit` | 400 | 200 InTransit |
| now accepted | binding | form-optional | A | `in-transit` | 400 | 200 InTransit |
| now accepted | binding | path | A | `In-Transit` | 400 | 200 InTransit |
| now accepted | binding | query | A | `In-Transit` | 400 | 200 InTransit |
| now accepted | binding | header | A | `In-Transit` | 400 | 200 InTransit |
| now accepted | binding | query-required | A | `In-Transit` | 400 | 200 InTransit |
| now accepted | binding | form | A | `In-Transit` | 400 | 200 InTransit |
| now accepted | binding | form-optional | A | `In-Transit` | 400 | 200 InTransit |
| now accepted | binding | path | A | `IN-TRANSIT` | 400 | 200 InTransit |
| now accepted | binding | query | A | `IN-TRANSIT` | 400 | 200 InTransit |
| now accepted | binding | header | A | `IN-TRANSIT` | 400 | 200 InTransit |
| now accepted | binding | query-required | A | `IN-TRANSIT` | 400 | 200 InTransit |
| now accepted | binding | form | A | `IN-TRANSIT` | 400 | 200 InTransit |
| now accepted | binding | form-optional | A | `IN-TRANSIT` | 400 | 200 InTransit |
| now accepted | binding | path | A | `intransit` | 400 | 200 InTransit |
| now accepted | binding | query | A | `intransit` | 400 | 200 InTransit |
| now accepted | binding | header | A | `intransit` | 400 | 200 InTransit |
| now accepted | binding | query-required | A | `intransit` | 400 | 200 InTransit |
| now accepted | binding | path | A | `INTRANSIT` | 400 | 200 InTransit |
| now accepted | binding | query | A | `INTRANSIT` | 400 | 200 InTransit |
| now accepted | binding | header | A | `INTRANSIT` | 400 | 200 InTransit |
| now accepted | binding | query-required | A | `INTRANSIT` | 400 | 200 InTransit |
| now accepted | binding | path | A | `delivered` | 400 | 200 Delivered |
| now accepted | binding | query | A | `delivered` | 400 | 200 Delivered |
| now accepted | binding | header | A | `delivered` | 400 | 200 Delivered |
| now accepted | binding | query-required | A | `delivered` | 400 | 200 Delivered |
| now accepted | binding | path | A | `DELIVERED` | 400 | 200 Delivered |
| now accepted | binding | query | A | `DELIVERED` | 400 | 200 Delivered |
| now accepted | binding | header | A | `DELIVERED` | 400 | 200 Delivered |
| now accepted | binding | query-required | A | `DELIVERED` | 400 | 200 Delivered |
| now rejected | binding | path | A | `0` | 200 InTransit | 400 |
| now rejected | binding | query | A | `0` | 200 InTransit | 400 |
| now rejected | binding | header | A | `0` | 200 InTransit | 400 |
| now rejected | binding | query-required | A | `0` | 200 InTransit | 400 |
| now rejected | binding | form | A | `0` | 200 InTransit | 400 |
| now rejected | binding | form-optional | A | `0` | 200 InTransit | 400 |
| now rejected | binding | path | A | `1` | 200 Delivered | 400 |
| now rejected | binding | query | A | `1` | 200 Delivered | 400 |
| now rejected | binding | header | A | `1` | 200 Delivered | 400 |
| now rejected | binding | query-required | A | `1` | 200 Delivered | 400 |
| now rejected | binding | form | A | `1` | 200 Delivered | 400 |
| now rejected | binding | form-optional | A | `1` | 200 Delivered | 400 |
| now rejected | binding | path | A | `42` | 200 42 | 400 |
| now rejected | binding | query | A | `42` | 200 42 | 400 |
| now rejected | binding | header | A | `42` | 200 42 | 400 |
| now rejected | binding | query-required | A | `42` | 200 42 | 400 |
| now rejected | binding | form | A | `42` | 200 42 | 400 |
| now rejected | binding | form-optional | A | `42` | 200 42 | 400 |
| now rejected | binding | path | A | `-1` | 200 -1 | 400 |
| now rejected | binding | query | A | `-1` | 200 -1 | 400 |
| now rejected | binding | header | A | `-1` | 200 -1 | 400 |
| now rejected | binding | query-required | A | `-1` | 200 -1 | 400 |
| now rejected | binding | form | A | `-1` | 200 -1 | 400 |
| now rejected | binding | form-optional | A | `-1` | 200 -1 | 400 |
| now rejected | binding | form | A | ` delivered` | 200 Delivered | 400 |
| now rejected | binding | form-optional | A | ` delivered` | 200 Delivered | 400 |
| now rejected | binding | form | A | `delivered ` | 200 Delivered | 400 |
| now rejected | binding | form-optional | A | `delivered ` | 200 Delivered | 400 |
| now rejected | binding | path | A | ` Delivered` | 200 Delivered | 400 |
| now rejected | binding | query | A | ` Delivered` | 200 Delivered | 400 |
| now rejected | binding | query-required | A | ` Delivered` | 200 Delivered | 400 |
| now rejected | binding | form | A | ` Delivered` | 200 Delivered | 400 |
| now rejected | binding | form-optional | A | ` Delivered` | 200 Delivered | 400 |
| now rejected | binding | path | A | `Delivered ` | 200 Delivered | 400 |
| now rejected | binding | query | A | `Delivered ` | 200 Delivered | 400 |
| now rejected | binding | query-required | A | `Delivered ` | 200 Delivered | 400 |
| now rejected | binding | form | A | `Delivered ` | 200 Delivered | 400 |
| now rejected | binding | form-optional | A | `Delivered ` | 200 Delivered | 400 |
| now rejected | binding | path | A | `InTransit,Delivered` | 200 Delivered | 400 |
| now rejected | binding | query | A | `InTransit,Delivered` | 200 Delivered | 400 |
| now rejected | binding | header | A | `InTransit,Delivered` | 200 Delivered | 400 |
| now rejected | binding | query-required | A | `InTransit,Delivered` | 200 Delivered | 400 |
| now rejected | binding | form | A | `InTransit,Delivered` | 200 Delivered | 400 |
| now rejected | binding | form-optional | A | `InTransit,Delivered` | 200 Delivered | 400 |
| now rejected | binding | form-optional | A | `` | 200 null | 400 |
| now accepted | binding | path-raw | A | `in%2Dtransit` | 400 | 200 InTransit |
| now accepted | binding | query-raw | A | `in%2Dtransit` | 400 | 200 InTransit |
| now accepted | binding | path-raw | A | `%69n-transit` | 400 | 200 InTransit |
| now accepted | binding | query-raw | A | `%69n-transit` | 400 | 200 InTransit |
| value/output changed | binding | query(NumericCode) | A | `1` | 200 Value2 | 200 Value1 |
| value/output changed | binding | query(NumericCode) | A | `2` | 200 Value10 | 200 Value2 |
| value/output changed | binding | query(NumericCode) | A | `10` | 200 10 | 200 Value10 |
| now rejected | binding | query(NumericCode) | A | `0` | 200 Value1 | 400 |
| now rejected | binding | query(NumericCode) | A | `3` | 200 3 | 400 |
| now accepted | binding | query(NumericCode) | A | `value10` | 400 | 200 Value10 |
| now rejected | binding | query(NumericCode) | A | `01` | 200 Value2 | 400 |
| now rejected | binding | query(CaseShadow) | A | `0` | 200 Active | 400 |
| now rejected | binding | query(CaseShadow) | A | `1` | 200 ACTIVE | 400 |
| now accepted | binding | query(EmptyValue) | A | `` | 400 | 200 Empty |
| now accepted | binding | query(EmptyValue) | A | `none` | 400 | 200 None |
| now accepted | binding | query(EmptyValue) | A | `NONE` | 400 | 200 None |
| now accepted | binding | query(EmptyValue) | A | `empty` | 400 | 200 Empty |
| now accepted | binding | query(Accented) | A | `café` | 400 | 200 Café |
| now accepted | binding | query(Accented) | A | `CAFÉ` | 400 | 200 Café |
| now accepted | binding | query(Accented) | A | `with space` | 400 | 200 WithSpace |
| now accepted | binding | query(Accented) | A | `quote"d` | 400 | 200 Quoted |
| now accepted | binding | query(Accented) | A | `back\slash` | 400 | 200 Backslash |
| now accepted | binding | query(Accented) | A | `emoji-😀` | 400 | 200 Emoji |
| now accepted | binding | query(Accented) | A | `EMOJI-😀` | 400 | 200 Emoji |
| now accepted | binding | query(Accented) | A | `σίσυφος` | 400 | 200 ΣΊΣΥΦΟΣ |
| now accepted | binding | query(Accented) | A | `Σίσυφος` | 400 | 200 ΣΊΣΥΦΟΣ |
| now accepted | binding | query-array | A | `qs=in-transit&qs=Delivered` | 400 | 200 [InTransit,Delivered] |
| now rejected | binding | query-array | A | `qs=1&qs=0` | 200 [Delivered,InTransit] | 400 |
| now accepted | binding | header-array | A | `in-transit \| Delivered` | 400 | 200 [InTransit,Delivered] |
| now accepted | binding | header-array | A | `in-transit,delivered` | 400 | 200 [InTransit,Delivered] |
| now accepted | binding | form-array | A | `in-transit \| Delivered` | 400 | 200 [InTransit,Delivered] |
| now accepted | binding | path | B | `in-transit` | 400 | 200 InTransit |
| now accepted | binding | query | B | `in-transit` | 400 | 200 InTransit |
| now accepted | binding | header | B | `in-transit` | 400 | 200 InTransit |
| now accepted | binding | query-required | B | `in-transit` | 400 | 200 InTransit |
| now accepted | binding | form | B | `in-transit` | 400 | 200 InTransit |
| now accepted | binding | form-optional | B | `in-transit` | 400 | 200 InTransit |
| now accepted | binding | path | B | `In-Transit` | 400 | 200 InTransit |
| now accepted | binding | query | B | `In-Transit` | 400 | 200 InTransit |
| now accepted | binding | header | B | `In-Transit` | 400 | 200 InTransit |
| now accepted | binding | query-required | B | `In-Transit` | 400 | 200 InTransit |
| now accepted | binding | form | B | `In-Transit` | 400 | 200 InTransit |
| now accepted | binding | form-optional | B | `In-Transit` | 400 | 200 InTransit |
| now accepted | binding | path | B | `IN-TRANSIT` | 400 | 200 InTransit |
| now accepted | binding | query | B | `IN-TRANSIT` | 400 | 200 InTransit |
| now accepted | binding | header | B | `IN-TRANSIT` | 400 | 200 InTransit |
| now accepted | binding | query-required | B | `IN-TRANSIT` | 400 | 200 InTransit |
| now accepted | binding | form | B | `IN-TRANSIT` | 400 | 200 InTransit |
| now accepted | binding | form-optional | B | `IN-TRANSIT` | 400 | 200 InTransit |
| now accepted | binding | path | B | `intransit` | 400 | 200 InTransit |
| now accepted | binding | query | B | `intransit` | 400 | 200 InTransit |
| now accepted | binding | header | B | `intransit` | 400 | 200 InTransit |
| now accepted | binding | query-required | B | `intransit` | 400 | 200 InTransit |
| now accepted | binding | path | B | `INTRANSIT` | 400 | 200 InTransit |
| now accepted | binding | query | B | `INTRANSIT` | 400 | 200 InTransit |
| now accepted | binding | header | B | `INTRANSIT` | 400 | 200 InTransit |
| now accepted | binding | query-required | B | `INTRANSIT` | 400 | 200 InTransit |
| now accepted | binding | path | B | `delivered` | 400 | 200 Delivered |
| now accepted | binding | query | B | `delivered` | 400 | 200 Delivered |
| now accepted | binding | header | B | `delivered` | 400 | 200 Delivered |
| now accepted | binding | query-required | B | `delivered` | 400 | 200 Delivered |
| now accepted | binding | path | B | `DELIVERED` | 400 | 200 Delivered |
| now accepted | binding | query | B | `DELIVERED` | 400 | 200 Delivered |
| now accepted | binding | header | B | `DELIVERED` | 400 | 200 Delivered |
| now accepted | binding | query-required | B | `DELIVERED` | 400 | 200 Delivered |
| now rejected | binding | path | B | `0` | 200 InTransit | EXC BadHttpRequestException(400) |
| now rejected | binding | query | B | `0` | 200 InTransit | EXC BadHttpRequestException(400) |
| now rejected | binding | header | B | `0` | 200 InTransit | EXC BadHttpRequestException(400) |
| now rejected | binding | query-required | B | `0` | 200 InTransit | EXC BadHttpRequestException(400) |
| now rejected | binding | form | B | `0` | 200 InTransit | EXC BadHttpRequestException(400) |
| now rejected | binding | form-optional | B | `0` | 200 InTransit | EXC BadHttpRequestException(400) |
| now rejected | binding | path | B | `1` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | query | B | `1` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | header | B | `1` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | query-required | B | `1` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | form | B | `1` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | form-optional | B | `1` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | path | B | `42` | 200 42 | EXC BadHttpRequestException(400) |
| now rejected | binding | query | B | `42` | 200 42 | EXC BadHttpRequestException(400) |
| now rejected | binding | header | B | `42` | 200 42 | EXC BadHttpRequestException(400) |
| now rejected | binding | query-required | B | `42` | 200 42 | EXC BadHttpRequestException(400) |
| now rejected | binding | form | B | `42` | 200 42 | EXC BadHttpRequestException(400) |
| now rejected | binding | form-optional | B | `42` | 200 42 | EXC BadHttpRequestException(400) |
| now rejected | binding | path | B | `-1` | 200 -1 | EXC BadHttpRequestException(400) |
| now rejected | binding | query | B | `-1` | 200 -1 | EXC BadHttpRequestException(400) |
| now rejected | binding | header | B | `-1` | 200 -1 | EXC BadHttpRequestException(400) |
| now rejected | binding | query-required | B | `-1` | 200 -1 | EXC BadHttpRequestException(400) |
| now rejected | binding | form | B | `-1` | 200 -1 | EXC BadHttpRequestException(400) |
| now rejected | binding | form-optional | B | `-1` | 200 -1 | EXC BadHttpRequestException(400) |
| error changed | binding | path | B | `1.0` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | query | B | `1.0` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | header | B | `1.0` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | query-required | B | `1.0` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | form | B | `1.0` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | form-optional | B | `1.0` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | path | B | ` delivered` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | query | B | ` delivered` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | query-required | B | ` delivered` | 400 | EXC BadHttpRequestException(400) |
| now rejected | binding | form | B | ` delivered` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | form-optional | B | ` delivered` | 200 Delivered | EXC BadHttpRequestException(400) |
| error changed | binding | path | B | `delivered ` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | query | B | `delivered ` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | query-required | B | `delivered ` | 400 | EXC BadHttpRequestException(400) |
| now rejected | binding | form | B | `delivered ` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | form-optional | B | `delivered ` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | path | B | ` Delivered` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | query | B | ` Delivered` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | query-required | B | ` Delivered` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | form | B | ` Delivered` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | form-optional | B | ` Delivered` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | path | B | `Delivered ` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | query | B | `Delivered ` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | query-required | B | `Delivered ` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | form | B | `Delivered ` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | form-optional | B | `Delivered ` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | path | B | `InTransit,Delivered` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | query | B | `InTransit,Delivered` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | header | B | `InTransit,Delivered` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | query-required | B | `InTransit,Delivered` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | form | B | `InTransit,Delivered` | 200 Delivered | EXC BadHttpRequestException(400) |
| now rejected | binding | form-optional | B | `InTransit,Delivered` | 200 Delivered | EXC BadHttpRequestException(400) |
| error changed | binding | path | B | `in transit` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | query | B | `in transit` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | header | B | `in transit` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | query-required | B | `in transit` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | form | B | `in transit` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | form-optional | B | `in transit` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | path | B | `délivered` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | query | B | `délivered` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | query-required | B | `délivered` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | form | B | `délivered` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | form-optional | B | `délivered` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | query | B | `` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | query-required | B | `` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | form | B | `` | 400 | EXC BadHttpRequestException(400) |
| now rejected | binding | form-optional | B | `` | 200 null | EXC BadHttpRequestException(400) |
| now accepted | binding | path-raw | B | `in%2Dtransit` | 400 | 200 InTransit |
| now accepted | binding | query-raw | B | `in%2Dtransit` | 400 | 200 InTransit |
| now accepted | binding | path-raw | B | `%69n-transit` | 400 | 200 InTransit |
| now accepted | binding | query-raw | B | `%69n-transit` | 400 | 200 InTransit |
| error changed | binding | path-raw | B | `in-transit%20` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | query-raw | B | `in-transit%20` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | path-raw | B | `in+transit` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | query-raw | B | `in+transit` | 400 | EXC BadHttpRequestException(400) |
| value/output changed | binding | query(NumericCode) | B | `1` | 200 Value2 | 200 Value1 |
| value/output changed | binding | query(NumericCode) | B | `2` | 200 Value10 | 200 Value2 |
| value/output changed | binding | query(NumericCode) | B | `10` | 200 10 | 200 Value10 |
| now rejected | binding | query(NumericCode) | B | `0` | 200 Value1 | EXC BadHttpRequestException(400) |
| now rejected | binding | query(NumericCode) | B | `3` | 200 3 | EXC BadHttpRequestException(400) |
| now accepted | binding | query(NumericCode) | B | `value10` | 400 | 200 Value10 |
| now rejected | binding | query(NumericCode) | B | `01` | 200 Value2 | EXC BadHttpRequestException(400) |
| error changed | binding | query(CaseShadow) | B | `active` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | query(CaseShadow) | B | `aCTIVE` | 400 | EXC BadHttpRequestException(400) |
| now rejected | binding | query(CaseShadow) | B | `0` | 200 Active | EXC BadHttpRequestException(400) |
| now rejected | binding | query(CaseShadow) | B | `1` | 200 ACTIVE | EXC BadHttpRequestException(400) |
| now accepted | binding | query(EmptyValue) | B | `` | 400 | 200 Empty |
| now accepted | binding | query(EmptyValue) | B | `none` | 400 | 200 None |
| now accepted | binding | query(EmptyValue) | B | `NONE` | 400 | 200 None |
| now accepted | binding | query(EmptyValue) | B | `empty` | 400 | 200 Empty |
| now accepted | binding | query(Accented) | B | `café` | 400 | 200 Café |
| now accepted | binding | query(Accented) | B | `CAFÉ` | 400 | 200 Café |
| error changed | binding | query(Accented) | B | `cafe` | 400 | EXC BadHttpRequestException(400) |
| now accepted | binding | query(Accented) | B | `with space` | 400 | 200 WithSpace |
| now accepted | binding | query(Accented) | B | `quote"d` | 400 | 200 Quoted |
| now accepted | binding | query(Accented) | B | `back\slash` | 400 | 200 Backslash |
| now accepted | binding | query(Accented) | B | `emoji-😀` | 400 | 200 Emoji |
| now accepted | binding | query(Accented) | B | `EMOJI-😀` | 400 | 200 Emoji |
| now accepted | binding | query(Accented) | B | `σίσυφος` | 400 | 200 ΣΊΣΥΦΟΣ |
| now accepted | binding | query(Accented) | B | `Σίσυφος` | 400 | 200 ΣΊΣΥΦΟΣ |
| error changed | binding | query | B | `<no '='>` | 400 | EXC BadHttpRequestException(400) |
| now accepted | binding | query-array | B | `qs=in-transit&qs=Delivered` | 400 | 200 [InTransit,Delivered] |
| error changed | binding | query-array | B | `qs=in-transit,delivered` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | query-array | B | `qs=bogus&qs=delivered` | 400 | EXC BadHttpRequestException(400) |
| now rejected | binding | query-array | B | `qs=1&qs=0` | 200 [Delivered,InTransit] | EXC BadHttpRequestException(400) |
| error changed | binding | query-array | B | `qs=` | 400 | EXC BadHttpRequestException(400) |
| now accepted | binding | header-array | B | `in-transit \| Delivered` | 400 | 200 [InTransit,Delivered] |
| now accepted | binding | header-array | B | `in-transit,delivered` | 400 | 200 [InTransit,Delivered] |
| error changed | binding | header-array | B | `bogus` | 400 | EXC BadHttpRequestException(400) |
| now accepted | binding | form-array | B | `in-transit \| Delivered` | 400 | 200 [InTransit,Delivered] |
| error changed | binding | form-array | B | `in-transit,delivered` | 400 | EXC BadHttpRequestException(400) |
| error changed | binding | form-array | B | `bogus` | 400 | EXC BadHttpRequestException(400) |
| new location | binding | path(C1 extension TryParse) | C | `in-transit` |  | 400 |
| new location | binding | query-required(C2 BindAsync) | C | `in-transit` |  | 200 InTransit |
| new location | binding | path(C1 extension TryParse) | C | `InTransit` |  | 200 InTransit |
| new location | binding | query-required(C2 BindAsync) | C | `InTransit` |  | 200 InTransit |
| new location | binding | query-required(C2 BindAsync) | C | `<missing>` |  | 400 |
| now accepted | binding | json-body(top-level enum) | moa | `"in-transit"` | 400 | 200 "in-transit" |
| now accepted | binding | json-body(top-level enum) | moa | `"InTransit"` | 400 | 200 "in-transit" |
| now accepted | binding | json-body(top-level enum) | moa | `"DELIVERED"` | 400 | 200 "delivered" |
| value/output changed | binding | json-body(top-level enum) | moa | `?request=Delivered (query)` | 200 "Delivered" | 200 "in-transit" |
| now accepted | binding | json-body(top-level string) | moa | `"hello"` | 400 | 200 hello |
| value/output changed | binding | json-body(top-level string) | moa | `?request=fromquery (query)` | 200 fromquery | 200 hello |

- `json` Baseline: 0 outcome(s) differ between net10.0 and net11.0
- `json` Specialized: 0 outcome(s) differ between net10.0 and net11.0

## json (net10.0)

`# mode=Baseline runtime=.NET 10.0.15 System.Text.Json=11.0.0.0`  
`# mode=Specialized runtime=.NET 10.0.15 System.Text.Json=11.0.0.0`

| class | area | location | strategy | input | baseline | experimental |
|---|---|---|---|---|---|---|
| now accepted | json-read | top-level | host-options | `"in-transit"` | ERR JsonException | OK InTransit |
| now accepted | json-read | top-level nullable | host-options | `"in-transit"` | ERR JsonException | OK InTransit |
| now accepted | json-read | property | host-options | `"in-transit"` | ERR JsonException | OK InTransit |
| now accepted | json-read | array item | host-options | `"in-transit"` | ERR JsonException | OK [InTransit] |
| now accepted | json-read | nested array item | host-options | `"in-transit"` | ERR JsonException | OK [[InTransit]] |
| now accepted | json-read | dictionary value | host-options | `"in-transit"` | ERR JsonException | OK {"k"=InTransit} |
| now accepted | json-read | dictionary key (consumer Dictionary<ShipmentState,int>) | host-options | `"in-transit"` | ERR JsonException | OK {InTransit=1} |
| now accepted | json-read | top-level | host-options | `"In-Transit"` | ERR JsonException | OK InTransit |
| now accepted | json-read | top-level nullable | host-options | `"In-Transit"` | ERR JsonException | OK InTransit |
| now accepted | json-read | property | host-options | `"In-Transit"` | ERR JsonException | OK InTransit |
| now accepted | json-read | array item | host-options | `"In-Transit"` | ERR JsonException | OK [InTransit] |
| now accepted | json-read | nested array item | host-options | `"In-Transit"` | ERR JsonException | OK [[InTransit]] |
| now accepted | json-read | dictionary value | host-options | `"In-Transit"` | ERR JsonException | OK {"k"=InTransit} |
| now accepted | json-read | dictionary key (consumer Dictionary<ShipmentState,int>) | host-options | `"In-Transit"` | ERR JsonException | OK {InTransit=1} |
| now accepted | json-read | top-level | host-options | `"IN-TRANSIT"` | ERR JsonException | OK InTransit |
| now accepted | json-read | top-level nullable | host-options | `"IN-TRANSIT"` | ERR JsonException | OK InTransit |
| now accepted | json-read | property | host-options | `"IN-TRANSIT"` | ERR JsonException | OK InTransit |
| now accepted | json-read | array item | host-options | `"IN-TRANSIT"` | ERR JsonException | OK [InTransit] |
| now accepted | json-read | nested array item | host-options | `"IN-TRANSIT"` | ERR JsonException | OK [[InTransit]] |
| now accepted | json-read | dictionary value | host-options | `"IN-TRANSIT"` | ERR JsonException | OK {"k"=InTransit} |
| now accepted | json-read | dictionary key (consumer Dictionary<ShipmentState,int>) | host-options | `"IN-TRANSIT"` | ERR JsonException | OK {InTransit=1} |
| now accepted | json-read | top-level | host-options | `"in\u002Dtransit"` | ERR JsonException | OK InTransit |
| now accepted | json-read | top-level nullable | host-options | `"in\u002Dtransit"` | ERR JsonException | OK InTransit |
| now accepted | json-read | property | host-options | `"in\u002Dtransit"` | ERR JsonException | OK InTransit |
| now accepted | json-read | array item | host-options | `"in\u002Dtransit"` | ERR JsonException | OK [InTransit] |
| now accepted | json-read | nested array item | host-options | `"in\u002Dtransit"` | ERR JsonException | OK [[InTransit]] |
| now accepted | json-read | dictionary value | host-options | `"in\u002Dtransit"` | ERR JsonException | OK {"k"=InTransit} |
| now accepted | json-read | dictionary key (consumer Dictionary<ShipmentState,int>) | host-options | `"in\u002Dtransit"` | ERR JsonException | OK {InTransit=1} |
| now rejected | json-read | top-level | host-options | `0` | OK InTransit | ERR JsonException |
| now rejected | json-read | top-level nullable | host-options | `0` | OK InTransit | ERR JsonException |
| now rejected | json-read | property | host-options | `0` | OK InTransit | ERR JsonException |
| now rejected | json-read | array item | host-options | `0` | OK [InTransit] | ERR JsonException |
| now rejected | json-read | nested array item | host-options | `0` | OK [[InTransit]] | ERR JsonException |
| now rejected | json-read | dictionary value | host-options | `0` | OK {"k"=InTransit} | ERR JsonException |
| now rejected | json-read | top-level | host-options | `1` | OK Delivered | ERR JsonException |
| now rejected | json-read | top-level nullable | host-options | `1` | OK Delivered | ERR JsonException |
| now rejected | json-read | property | host-options | `1` | OK Delivered | ERR JsonException |
| now rejected | json-read | array item | host-options | `1` | OK [Delivered] | ERR JsonException |
| now rejected | json-read | nested array item | host-options | `1` | OK [[Delivered]] | ERR JsonException |
| now rejected | json-read | dictionary value | host-options | `1` | OK {"k"=Delivered} | ERR JsonException |
| now rejected | json-read | top-level | host-options | `42` | OK 42 | ERR JsonException |
| now rejected | json-read | top-level nullable | host-options | `42` | OK 42 | ERR JsonException |
| now rejected | json-read | property | host-options | `42` | OK 42 | ERR JsonException |
| now rejected | json-read | array item | host-options | `42` | OK [42] | ERR JsonException |
| now rejected | json-read | nested array item | host-options | `42` | OK [[42]] | ERR JsonException |
| now rejected | json-read | dictionary value | host-options | `42` | OK {"k"=42} | ERR JsonException |
| now rejected | json-read | top-level | host-options | `-1` | OK -1 | ERR JsonException |
| now rejected | json-read | top-level nullable | host-options | `-1` | OK -1 | ERR JsonException |
| now rejected | json-read | property | host-options | `-1` | OK -1 | ERR JsonException |
| now rejected | json-read | array item | host-options | `-1` | OK [-1] | ERR JsonException |
| now rejected | json-read | nested array item | host-options | `-1` | OK [[-1]] | ERR JsonException |
| now rejected | json-read | dictionary value | host-options | `-1` | OK {"k"=-1} | ERR JsonException |
| now rejected | json-read | top-level | host-options | `"0"` | OK InTransit | ERR JsonException |
| now rejected | json-read | top-level nullable | host-options | `"0"` | OK InTransit | ERR JsonException |
| now rejected | json-read | property | host-options | `"0"` | OK InTransit | ERR JsonException |
| now rejected | json-read | array item | host-options | `"0"` | OK [InTransit] | ERR JsonException |
| now rejected | json-read | nested array item | host-options | `"0"` | OK [[InTransit]] | ERR JsonException |
| now rejected | json-read | dictionary value | host-options | `"0"` | OK {"k"=InTransit} | ERR JsonException |
| now rejected | json-read | dictionary key (consumer Dictionary<ShipmentState,int>) | host-options | `"0"` | OK {InTransit=1} | ERR JsonException |
| now rejected | json-read | top-level | host-options | `"1"` | OK Delivered | ERR JsonException |
| now rejected | json-read | top-level nullable | host-options | `"1"` | OK Delivered | ERR JsonException |
| now rejected | json-read | property | host-options | `"1"` | OK Delivered | ERR JsonException |
| now rejected | json-read | array item | host-options | `"1"` | OK [Delivered] | ERR JsonException |
| now rejected | json-read | nested array item | host-options | `"1"` | OK [[Delivered]] | ERR JsonException |
| now rejected | json-read | dictionary value | host-options | `"1"` | OK {"k"=Delivered} | ERR JsonException |
| now rejected | json-read | dictionary key (consumer Dictionary<ShipmentState,int>) | host-options | `"1"` | OK {Delivered=1} | ERR JsonException |
| now rejected | json-read | top-level | host-options | `"42"` | OK 42 | ERR JsonException |
| now rejected | json-read | top-level nullable | host-options | `"42"` | OK 42 | ERR JsonException |
| now rejected | json-read | property | host-options | `"42"` | OK 42 | ERR JsonException |
| now rejected | json-read | array item | host-options | `"42"` | OK [42] | ERR JsonException |
| now rejected | json-read | nested array item | host-options | `"42"` | OK [[42]] | ERR JsonException |
| now rejected | json-read | dictionary value | host-options | `"42"` | OK {"k"=42} | ERR JsonException |
| now rejected | json-read | dictionary key (consumer Dictionary<ShipmentState,int>) | host-options | `"42"` | OK {42=1} | ERR JsonException |
| now rejected | json-read | top-level | host-options | `" delivered"` | OK Delivered | ERR JsonException |
| now rejected | json-read | top-level nullable | host-options | `" delivered"` | OK Delivered | ERR JsonException |
| now rejected | json-read | property | host-options | `" delivered"` | OK Delivered | ERR JsonException |
| now rejected | json-read | array item | host-options | `" delivered"` | OK [Delivered] | ERR JsonException |
| now rejected | json-read | nested array item | host-options | `" delivered"` | OK [[Delivered]] | ERR JsonException |
| now rejected | json-read | dictionary value | host-options | `" delivered"` | OK {"k"=Delivered} | ERR JsonException |
| now rejected | json-read | dictionary key (consumer Dictionary<ShipmentState,int>) | host-options | `" delivered"` | OK {Delivered=1} | ERR JsonException |
| now rejected | json-read | top-level | host-options | `"delivered "` | OK Delivered | ERR JsonException |
| now rejected | json-read | top-level nullable | host-options | `"delivered "` | OK Delivered | ERR JsonException |
| now rejected | json-read | property | host-options | `"delivered "` | OK Delivered | ERR JsonException |
| now rejected | json-read | array item | host-options | `"delivered "` | OK [Delivered] | ERR JsonException |
| now rejected | json-read | nested array item | host-options | `"delivered "` | OK [[Delivered]] | ERR JsonException |
| now rejected | json-read | dictionary value | host-options | `"delivered "` | OK {"k"=Delivered} | ERR JsonException |
| now rejected | json-read | dictionary key (consumer Dictionary<ShipmentState,int>) | host-options | `"delivered "` | OK {Delivered=1} | ERR JsonException |
| now rejected | json-read | top-level | host-options | `"InTransit, Delivered"` | OK Delivered | ERR JsonException |
| now rejected | json-read | top-level nullable | host-options | `"InTransit, Delivered"` | OK Delivered | ERR JsonException |
| now rejected | json-read | property | host-options | `"InTransit, Delivered"` | OK Delivered | ERR JsonException |
| now rejected | json-read | array item | host-options | `"InTransit, Delivered"` | OK [Delivered] | ERR JsonException |
| now rejected | json-read | nested array item | host-options | `"InTransit, Delivered"` | OK [[Delivered]] | ERR JsonException |
| now rejected | json-read | dictionary value | host-options | `"InTransit, Delivered"` | OK {"k"=Delivered} | ERR JsonException |
| now rejected | json-read | dictionary key (consumer Dictionary<ShipmentState,int>) | host-options | `"InTransit, Delivered"` | OK {Delivered=1} | ERR JsonException |
| now accepted | json-read | inline property enum (HolderRegion) | host-options | `"us-east"` | ERR JsonException | OK UsEast |
| now accepted | json-read | inline property enum (HolderRegion) | host-options | `"US-EAST"` | ERR JsonException | OK UsEast |
| now rejected | json-read | inline property enum (HolderRegion) | host-options | `"1"` | OK UsEast | ERR JsonException |
| now accepted | json-read | inline array item enum | host-options | `"extra-large"` | ERR JsonException | OK [ExtraLarge] |
| now accepted | json-read | inline array item enum | host-options | `"EXTRA-LARGE"` | ERR JsonException | OK [ExtraLarge] |
| value/output changed | json-read | NumericCode | host-options | `"1"` | OK Value2 | OK Value1 |
| value/output changed | json-read | NumericCode | host-options | `"2"` | OK Value10 | OK Value2 |
| value/output changed | json-read | NumericCode | host-options | `"10"` | OK 10 | OK Value10 |
| now rejected | json-read | NumericCode | host-options | `"0"` | OK Value1 | ERR JsonException |
| now rejected | json-read | NumericCode | host-options | `"3"` | OK 3 | ERR JsonException |
| now rejected | json-read | NumericCode | host-options | `"01"` | OK Value2 | ERR JsonException |
| now rejected | json-read | NumericCode | host-options | `1` | OK Value2 | ERR JsonException |
| now rejected | json-read | NumericCode | host-options | `0` | OK Value1 | ERR JsonException |
| now rejected | json-read | CaseShadow | host-options | `"active"` | OK Active | ERR JsonException |
| now rejected | json-read | CaseShadow | host-options | `"aCTIVE"` | OK Active | ERR JsonException |
| now rejected | json-read | CaseShadow | host-options | `"0"` | OK Active | ERR JsonException |
| now rejected | json-read | CaseShadow | host-options | `"1"` | OK ACTIVE | ERR JsonException |
| now accepted | json-read | AliasOverlap | host-options | `"in-transit"` | ERR JsonException | OK InTransit |
| value/output changed | json-read | AliasOverlap | host-options | `"intransit"` | OK InTransit | OK Intransit |
| now rejected | json-read | AliasOverlap | host-options | `"INTRANSIT"` | OK InTransit | ERR JsonException |
| now accepted | json-read | AliasOverlap | host-options | `"IN-TRANSIT"` | ERR JsonException | OK InTransit |
| now rejected | json-read | AliasOverlap | host-options | `"inTransit"` | OK InTransit | ERR JsonException |
| now accepted | json-read | EmptyValue | host-options | `""` | ERR JsonException | OK Empty |
| now accepted | json-read | Accented | host-options | `"with space"` | ERR JsonException | OK WithSpace |
| now accepted | json-read | Accented | host-options | `"quote\u0022d"` | ERR JsonException | OK Quoted |
| now accepted | json-read | Accented | host-options | `"back\\slash"` | ERR JsonException | OK Backslash |
| now accepted | json-read | Accented | host-options | `"emoji-\uD83D\uDE00"` | ERR JsonException | OK Emoji |
| now accepted | json-read | Accented | host-options | `"EMOJI-\uD83D\uDE00"` | ERR JsonException | OK Emoji |
| now accepted | json-read | union-read enum as property (PetStatus) | host-options | `"Available"` | ERR JsonException | OK Available |
| now accepted | json-read | union-read enum as property (PetStatus) | host-options | `"AVAILABLE"` | ERR JsonException | OK Available |
| now accepted | json-read | union-read enum as property (PetStatus) | host-options | `"OnHold"` | ERR JsonException | OK OnHold |
| now accepted | json-read | union-read enum as property (PetStatus) | host-options | `"ON-HOLD"` | ERR JsonException | OK OnHold |
| now accepted | json-read | union-read enum as property (PetStatus) | host-options | `"onhold"` | ERR JsonException | OK OnHold |
| now rejected | json-read | union-read enum as property (PetStatus) | host-options | `1` | OK Adopted | ERR JsonException |
| now rejected | json-read | union-read enum as property (PetStatus) | host-options | `42` | OK 42 | ERR JsonException |
| now accepted | json-read | union oneOf(PetStatus, Dog, Cat) structural | host-options | `"Available"` | ERR JsonException | OK PetStatus:Available |
| now accepted | json-read | union oneOf(PetStatus, Dog) token | host-options | `"Available"` | ERR JsonException | OK PetStatus:Available |
| now accepted | json-read | union anyOf(PetStatus, bool) | host-options | `"Available"` | ERR JsonException | OK PetStatus:Available |
| now accepted | json-read | union oneOf(PetStatus, Dog, Cat) structural | host-options | `"AVAILABLE"` | ERR JsonException | OK PetStatus:Available |
| now accepted | json-read | union oneOf(PetStatus, Dog) token | host-options | `"AVAILABLE"` | ERR JsonException | OK PetStatus:Available |
| now accepted | json-read | union anyOf(PetStatus, bool) | host-options | `"AVAILABLE"` | ERR JsonException | OK PetStatus:Available |
| now accepted | json-read | union oneOf(PetStatus, Dog, Cat) structural | host-options | `"OnHold"` | ERR JsonException | OK PetStatus:OnHold |
| now accepted | json-read | union oneOf(PetStatus, Dog) token | host-options | `"OnHold"` | ERR JsonException | OK PetStatus:OnHold |
| now accepted | json-read | union anyOf(PetStatus, bool) | host-options | `"OnHold"` | ERR JsonException | OK PetStatus:OnHold |
| now accepted | json-read | union oneOf(PetStatus, Dog, Cat) structural | host-options | `"ON-HOLD"` | ERR JsonException | OK PetStatus:OnHold |
| now accepted | json-read | union oneOf(PetStatus, Dog) token | host-options | `"ON-HOLD"` | ERR JsonException | OK PetStatus:OnHold |
| now accepted | json-read | union anyOf(PetStatus, bool) | host-options | `"ON-HOLD"` | ERR JsonException | OK PetStatus:OnHold |
| now accepted | json-read | union oneOf(PetStatus, Dog, Cat) structural | host-options | `"onhold"` | ERR JsonException | OK PetStatus:OnHold |
| now accepted | json-read | union oneOf(PetStatus, Dog) token | host-options | `"onhold"` | ERR JsonException | OK PetStatus:OnHold |
| now accepted | json-read | union anyOf(PetStatus, bool) | host-options | `"onhold"` | ERR JsonException | OK PetStatus:OnHold |
| now rejected | json-read | union oneOf(PetStatus, Dog, Cat) structural | host-options | `1` | OK PetStatus:Adopted | ERR JsonException |
| now rejected | json-read | union oneOf(PetStatus, Dog) token | host-options | `1` | OK PetStatus:Adopted | ERR JsonException |
| now rejected | json-read | union anyOf(PetStatus, bool) | host-options | `1` | OK PetStatus:Adopted | ERR JsonException |
| now rejected | json-read | union oneOf(PetStatus, Dog, Cat) structural | host-options | `42` | OK PetStatus:42 | ERR JsonException |
| now rejected | json-read | union oneOf(PetStatus, Dog) token | host-options | `42` | OK PetStatus:42 | ERR JsonException |
| now rejected | json-read | union anyOf(PetStatus, bool) | host-options | `42` | OK PetStatus:42 | ERR JsonException |
| now accepted | json-read | discriminated union (kind) | host-options | `"Created"` | ERR JsonException | OK Created:Created { Kind = Created, Id = 1 } |
| now accepted | json-read | discriminated union (kind) | host-options | `"CREATED"` | ERR JsonException | OK Created:Created { Kind = Created, Id = 1 } |
| now accepted | json-read | discriminated union (kind) | host-options | `"Deleted"` | ERR JsonException | OK Deleted:Deleted { Kind = Deleted, Id = 1 } |
| value/output changed | json-write | top-level | host-options | `InTransit` | OK "\u0022InTransit\u0022" | OK "\u0022in-transit\u0022" |
| value/output changed | json-write | property | host-options | `InTransit` | OK "{\u0022state\u0022:\u0022InTransit\u0022,\u0022region\u0022:null,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" | OK "{\u0022state\u0022:\u0022in-transit\u0022,\u0022region\u0022:null,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" |
| value/output changed | json-write | array item | host-options | `InTransit` | OK "{\u0022state\u0022:null,\u0022region\u0022:null,\u0022list\u0022:[\u0022InTransit\u0022],\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" | OK "{\u0022state\u0022:null,\u0022region\u0022:null,\u0022list\u0022:[\u0022in-transit\u0022],\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" |
| value/output changed | json-write | dictionary value | host-options | `InTransit` | OK "{\u0022state\u0022:null,\u0022region\u0022:null,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:{\u0022k\u0022:\u0022InTransit\u0022},\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" | OK "{\u0022state\u0022:null,\u0022region\u0022:null,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:{\u0022k\u0022:\u0022in-transit\u0022},\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" |
| value/output changed | json-write | dictionary key (consumer Dictionary<ShipmentState,int>) | host-options | `InTransit` | OK "{\u0022InTransit\u0022:1}" | OK "{\u0022in-transit\u0022:1}" |
| value/output changed | json-write | top-level | host-options | `Delivered` | OK "\u0022Delivered\u0022" | OK "\u0022delivered\u0022" |
| value/output changed | json-write | property | host-options | `Delivered` | OK "{\u0022state\u0022:\u0022Delivered\u0022,\u0022region\u0022:null,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" | OK "{\u0022state\u0022:\u0022delivered\u0022,\u0022region\u0022:null,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" |
| value/output changed | json-write | array item | host-options | `Delivered` | OK "{\u0022state\u0022:null,\u0022region\u0022:null,\u0022list\u0022:[\u0022Delivered\u0022],\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" | OK "{\u0022state\u0022:null,\u0022region\u0022:null,\u0022list\u0022:[\u0022delivered\u0022],\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" |
| value/output changed | json-write | dictionary value | host-options | `Delivered` | OK "{\u0022state\u0022:null,\u0022region\u0022:null,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:{\u0022k\u0022:\u0022Delivered\u0022},\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" | OK "{\u0022state\u0022:null,\u0022region\u0022:null,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:{\u0022k\u0022:\u0022delivered\u0022},\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" |
| value/output changed | json-write | dictionary key (consumer Dictionary<ShipmentState,int>) | host-options | `Delivered` | OK "{\u0022Delivered\u0022:1}" | OK "{\u0022delivered\u0022:1}" |
| now rejected | json-write | top-level | host-options | `(ShipmentState)42` | OK "42" | ERR JsonException |
| now rejected | json-write | property | host-options | `(ShipmentState)42` | OK "{\u0022state\u0022:42,\u0022region\u0022:null,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" | ERR JsonException |
| now rejected | json-write | array item | host-options | `(ShipmentState)42` | OK "{\u0022state\u0022:null,\u0022region\u0022:null,\u0022list\u0022:[42],\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" | ERR JsonException |
| now rejected | json-write | dictionary value | host-options | `(ShipmentState)42` | OK "{\u0022state\u0022:null,\u0022region\u0022:null,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:{\u0022k\u0022:42},\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" | ERR JsonException |
| now rejected | json-write | dictionary key (consumer Dictionary<ShipmentState,int>) | host-options | `(ShipmentState)42` | OK "{\u002242\u0022:1}" | ERR JsonException |
| now rejected | json-write | top-level | host-options | `(ShipmentState)-1` | OK "-1" | ERR JsonException |
| now rejected | json-write | property | host-options | `(ShipmentState)-1` | OK "{\u0022state\u0022:-1,\u0022region\u0022:null,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" | ERR JsonException |
| now rejected | json-write | array item | host-options | `(ShipmentState)-1` | OK "{\u0022state\u0022:null,\u0022region\u0022:null,\u0022list\u0022:[-1],\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" | ERR JsonException |
| now rejected | json-write | dictionary value | host-options | `(ShipmentState)-1` | OK "{\u0022state\u0022:null,\u0022region\u0022:null,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:{\u0022k\u0022:-1},\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" | ERR JsonException |
| now rejected | json-write | dictionary key (consumer Dictionary<ShipmentState,int>) | host-options | `(ShipmentState)-1` | OK "{\u0022-1\u0022:1}" | ERR JsonException |
| now rejected | json-write | top-level | host-options | `(ShipmentState)3` | OK "3" | ERR JsonException |
| now rejected | json-write | property | host-options | `(ShipmentState)3` | OK "{\u0022state\u0022:3,\u0022region\u0022:null,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" | ERR JsonException |
| now rejected | json-write | array item | host-options | `(ShipmentState)3` | OK "{\u0022state\u0022:null,\u0022region\u0022:null,\u0022list\u0022:[3],\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" | ERR JsonException |
| now rejected | json-write | dictionary value | host-options | `(ShipmentState)3` | OK "{\u0022state\u0022:null,\u0022region\u0022:null,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:{\u0022k\u0022:3},\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" | ERR JsonException |
| now rejected | json-write | dictionary key (consumer Dictionary<ShipmentState,int>) | host-options | `(ShipmentState)3` | OK "{\u00223\u0022:1}" | ERR JsonException |
| value/output changed | json-write | inline property enum (HolderRegion) | host-options | `Eu` | OK "{\u0022state\u0022:null,\u0022region\u0022:\u0022Eu\u0022,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" | OK "{\u0022state\u0022:null,\u0022region\u0022:\u0022eu\u0022,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" |
| value/output changed | json-write | inline property enum (HolderRegion) | host-options | `UsEast` | OK "{\u0022state\u0022:null,\u0022region\u0022:\u0022UsEast\u0022,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" | OK "{\u0022state\u0022:null,\u0022region\u0022:\u0022us-east\u0022,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" |
| value/output changed | json-write | NumericCode | host-options | `Value1` | OK "\u0022Value1\u0022" | OK "\u00221\u0022" |
| value/output changed | json-write | NumericCode | host-options | `Value2` | OK "\u0022Value2\u0022" | OK "\u00222\u0022" |
| value/output changed | json-write | NumericCode | host-options | `Value10` | OK "\u0022Value10\u0022" | OK "\u002210\u0022" |
| value/output changed | json-write | EmptyValue | host-options | `Empty` | OK "\u0022Empty\u0022" | OK "\u0022\u0022" |
| value/output changed | json-write | EmptyValue | host-options | `None` | OK "\u0022None\u0022" | OK "\u0022none\u0022" |
| value/output changed | json-write | Accented | host-options | `Café` | OK "\u0022Caf\u00E9\u0022" | OK "\u0022caf\u00E9\u0022" |
| value/output changed | json-write | Accented | host-options | `WithSpace` | OK "\u0022WithSpace\u0022" | OK "\u0022with space\u0022" |
| value/output changed | json-write | Accented | host-options | `Quoted` | OK "\u0022Quoted\u0022" | OK "\u0022quote\\\u0022d\u0022" |
| value/output changed | json-write | Accented | host-options | `Backslash` | OK "\u0022Backslash\u0022" | OK "\u0022back\\\\slash\u0022" |
| value/output changed | json-write | Accented | host-options | `Emoji` | OK "\u0022Emoji\u0022" | OK "\u0022emoji-\\uD83D\\uDE00\u0022" |
| now rejected | json-write | union oneOf(PetStatus, Dog, Cat) | host-options | `(PetStatus)7` | OK "7" | ERR JsonException |
| now accepted | http-json | POST /json/holder | moa | `{"state":"in-transit"}` | 400  | 200 {"state":"in-transit","region":null,"list":null,"nested":null,"inlineItems":null,"map":null,"numeric":null,"shadow":null,"overlap":null,"empty":null,"accented":null,"status":null,"switch":null,"statusOrDog":null,"statusOrFlag":null,"switchOrDog":null} |
| value/output changed | http-json | POST /json/holder | moa | `{"state":"InTransit"}` | 200 {"state":"InTransit","region":null,"list":null,"nested":null,"inlineItems":null,"map":null,"numeric":null,"shadow":null,"overlap":null,"empty":null,"accented":null,"status":null,"switch":null,"statusOrDog":null,"statusOrFlag":null,"switchOrDog":null} | 200 {"state":"in-transit","region":null,"list":null,"nested":null,"inlineItems":null,"map":null,"numeric":null,"shadow":null,"overlap":null,"empty":null,"accented":null,"status":null,"switch":null,"statusOrDog":null,"statusOrFlag":null,"switchOrDog":null} |
| now rejected | http-json | POST /json/holder | moa | `{"state":1}` | 200 {"state":"Delivered","region":null,"list":null,"nested":null,"inlineItems":null,"map":null,"numeric":null,"shadow":null,"overlap":null,"empty":null,"accented":null,"status":null,"switch":null,"statusOrDog":null,"statusOrFlag":null,"switchOrDog":null} | 400  |
| now accepted | http-json | POST /json/holder | moa | `{"region":"us-east"}` | 400  | 200 {"state":null,"region":"us-east","list":null,"nested":null,"inlineItems":null,"map":null,"numeric":null,"shadow":null,"overlap":null,"empty":null,"accented":null,"status":null,"switch":null,"statusOrDog":null,"statusOrFlag":null,"switchOrDog":null} |
| value/output changed | http-json | POST /json/holder | moa | `{"map":{"k":"delivered"}}` | 200 {"state":null,"region":null,"list":null,"nested":null,"inlineItems":null,"map":{"k":"Delivered"},"numeric":null,"shadow":null,"overlap":null,"empty":null,"accented":null,"status":null,"switch":null,"statusOrDog":null,"statusOrFlag":null,"switchOrDog":null} | 200 {"state":null,"region":null,"list":null,"nested":null,"inlineItems":null,"map":{"k":"delivered"},"numeric":null,"shadow":null,"overlap":null,"empty":null,"accented":null,"status":null,"switch":null,"statusOrDog":null,"statusOrFlag":null,"switchOrDog":null} |
| now accepted | http-json | POST /union/status-or-pet | moa | `"OnHold"` | 400  | 200 "on-hold" |
| now rejected | http-json | POST /union/status-or-pet | moa | `1` | 200 "adopted" | 400  |
| now rejected | json-read | union oneOf(PetStatus, Dog, Cat) structural | consumer: Converters.Add(JsonStringEnumConverter()) | `1` | OK PetStatus:Adopted | ERR JsonException |
| now rejected | json-read | union oneOf(PetStatus, Dog) token | consumer: Converters.Add(JsonStringEnumConverter()) | `1` | OK PetStatus:Adopted | ERR JsonException |
| now rejected | json-read | union oneOf(PetStatus, Dog, Cat) structural | consumer: Converters.Add(JsonStringEnumConverter(KebabCaseLower)) | `1` | OK PetStatus:Adopted | ERR JsonException |
| now rejected | json-read | union oneOf(PetStatus, Dog) token | consumer: Converters.Add(JsonStringEnumConverter(KebabCaseLower)) | `1` | OK PetStatus:Adopted | ERR JsonException |
| now accepted | json-read | property | consumer: PropertyNameCaseInsensitive=false, strict numbers | `"in-transit"` | ERR JsonException | OK InTransit |
| now rejected | json-read | property | consumer: PropertyNameCaseInsensitive=false, strict numbers | `1` | OK Delivered | ERR JsonException |
| now accepted | json-read | union-read enum as property (PetStatus) | consumer: PropertyNameCaseInsensitive=false, strict numbers | `"OnHold"` | ERR JsonException | OK OnHold |
| now accepted | json-read | union oneOf(PetStatus, Dog, Cat) structural | consumer: PropertyNameCaseInsensitive=false, strict numbers | `"OnHold"` | ERR JsonException | OK PetStatus:OnHold |
| now accepted | json-read | union oneOf(PetStatus, Dog) token | consumer: PropertyNameCaseInsensitive=false, strict numbers | `"OnHold"` | ERR JsonException | OK PetStatus:OnHold |
| now rejected | json-read | union-read enum as property (PetStatus) | consumer: PropertyNameCaseInsensitive=false, strict numbers | `1` | OK Adopted | ERR JsonException |
| now rejected | json-read | union oneOf(PetStatus, Dog, Cat) structural | consumer: PropertyNameCaseInsensitive=false, strict numbers | `1` | OK PetStatus:Adopted | ERR JsonException |
| now rejected | json-read | union oneOf(PetStatus, Dog) token | consumer: PropertyNameCaseInsensitive=false, strict numbers | `1` | OK PetStatus:Adopted | ERR JsonException |
| value/output changed | json-write | property | consumer: PropertyNameCaseInsensitive=false, strict numbers | `InTransit` | OK "{\u0022state\u0022:\u0022InTransit\u0022,\u0022region\u0022:null,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" | OK "{\u0022state\u0022:\u0022in-transit\u0022,\u0022region\u0022:null,\u0022list\u0022:null,\u0022nested\u0022:null,\u0022inlineItems\u0022:null,\u0022map\u0022:null,\u0022numeric\u0022:null,\u0022shadow\u0022:null,\u0022overlap\u0022:null,\u0022empty\u0022:null,\u0022accented\u0022:null,\u0022status\u0022:null,\u0022switch\u0022:null,\u0022statusOrDog\u0022:null,\u0022statusOrFlag\u0022:null,\u0022switchOrDog\u0022:null}" |
| now rejected | json-write | top-level | consumer: PropertyNameCaseInsensitive=false, strict numbers | `(ShipmentState)42` | OK "42" | ERR JsonException |
