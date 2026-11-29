# Compatibility: BodyFix vs Baseline

## Summary

| kind | strategy | class | count |
|---|---|---|---|
| http | moa | now accepted | 4 |
| http | moa | now rejected | 1 |
| http | moa | same | 180 |
| http | moa | value/output changed | 1 |
| json | consumer: Converters.Add(JsonStringEnumConverter()) | same | 16 |
| json | consumer: Converters.Add(JsonStringEnumConverter(KebabCaseLower)) | same | 16 |
| json | consumer: Converters.Add(JsonStringEnumConverter(allowIntegerValues:false)) | same | 16 |
| json | consumer: PropertyNameCaseInsensitive=false, strict numbers | same | 16 |
| json | host-options | same | 364 |
| json | moa | same | 9 |

- `http` Baseline: 0 outcome(s) differ between net10.0 and net11.0
- `http` BodyFix: 0 outcome(s) differ between net10.0 and net11.0

## http (net10.0)

`# mode=Baseline runtime=.NET 10.0.15 System.Text.Json=11.0.0.0`  
`# mode=BodyFix runtime=.NET 10.0.15 System.Text.Json=11.0.0.0`

| class | area | location | strategy | input | baseline | experimental |
|---|---|---|---|---|---|---|
| now accepted | binding | json-body(top-level enum) | moa | `"InTransit"` | 400 | 200 "InTransit" |
| now accepted | binding | json-body(top-level enum) | moa | `"DELIVERED"` | 400 | 200 "Delivered" |
| now accepted | binding | json-body(top-level enum) | moa | `1` | 400 | 200 "Delivered" |
| now rejected | binding | json-body(top-level enum) | moa | `?request=Delivered (query)` | 200 "Delivered" | 400 |
| now accepted | binding | json-body(top-level string) | moa | `"hello"` | 400 | 200 hello |
| value/output changed | binding | json-body(top-level string) | moa | `?request=fromquery (query)` | 200 fromquery | 200 hello |

- `json` Baseline: 0 outcome(s) differ between net10.0 and net11.0
- `json` BodyFix: 0 outcome(s) differ between net10.0 and net11.0

## json (net10.0)

`# mode=Baseline runtime=.NET 10.0.15 System.Text.Json=11.0.0.0`  
`# mode=BodyFix runtime=.NET 10.0.15 System.Text.Json=11.0.0.0`

| class | area | location | strategy | input | baseline | experimental |
|---|---|---|---|---|---|---|
