# Generated enums

A string `enum` schema generates a C# `enum`. Its wire format is the OpenAPI document's: every location
reads and writes the **authored values**, in JSON bodies, schema unions and route, query, header, cookie
and form inputs. MinimalOpenAPI accepts compatible spellings where they are unambiguous, and never lets
them override an authored value.

```yaml
ShipmentState: { type: string, enum: [in-transit, delivered] }
```

```csharp
public enum ShipmentState { InTransit, Delivered }
```

| Input | Result |
|---|---|
| `in-transit`, `delivered` | the authored values |
| `InTransit` | the C# member name |
| `IN-TRANSIT`, `intransit` | case-insensitive matches of either |
| ` delivered ` | surrounding white space is ignored, last |
| `0`, `1`, `"1"`, JSON number `1` | rejected: ordinals are not values |
| `InTransit, Delivered` | rejected: no flag combinations |

`ShipmentState.InTransit` is always written as `"in-transit"`.

These rules apply to every generated enum: component enums, inline property enums, array item enums
and enums read by schema unions. Enums mapped to existing types with `<MinimalOpenApiType>` keep their
own converters and parsing; MinimalOpenAPI applies none of this to them.

## Reading

Text is resolved in this order. The first step that identifies a member wins:

1. the exact authored value (ordinal comparison);
2. the exact C# member name, unless an authored value has that spelling;
3. a case-insensitive (`StringComparison.OrdinalIgnoreCase`) match across authored values and member
   names, only when it identifies one member;
4. the same steps for the text without leading and trailing white space, unless an authored value
   itself has leading or trailing white space;
5. otherwise the text is rejected.

Consequences:

- **Numbers are never ordinals.** JSON numbers and numeric strings are rejected, unless a numeric string
  is an authored value: for `enum: ["1", "2", "10"]` (members `Value1`, `Value2`, `Value10`), `"1"` is
  `Value1`, and `"0"` is rejected.
- **Ambiguous spellings are rejected** instead of resolved by declaration order. For
  `enum: [Active, ACTIVE]`, `"Active"` and `"ACTIVE"` are exact authored values and `"active"` is
  rejected. For `enum: [in-transit, intransit]`, `"INTRANSIT"` matches the authored `intransit` and the
  member name `InTransit` ignoring case, and is rejected.
- **Authored values win.** When an authored value equals another member's C# name, the authored value
  decides: for `enum: ["+z", "z"]` (members `z` and `Z`), `"z"` is `Z`.
- **Empty values** are values when authored (`enum: ["", none]`); white space alone is never an empty value.
- Comparisons of text with non-ASCII characters follow the runtime's `OrdinalIgnoreCase`
  (`"CAFÉ"` is `café`).

The precedence is decided when the code is generated; nothing is analyzed per request.

A rejected JSON value throws a `JsonException` with System.Text.Json's standard message, which names
the JSON path (`Path: $.event-type | LineNumber: ...`), so ASP.NET Core's log of a rejected request body
says which property was wrong.

## Writing

- A defined member is written as its exact authored value, including as a dictionary key.
- Writing a value that is not a defined member (for example `(ShipmentState)42`) throws a
  `JsonException`: the value has no representation in the contract. In a response this becomes a server
  error instead of an undocumented number.
- Naming policies (`PropertyNamingPolicy`, `DictionaryKeyPolicy`) do not change enum values. The
  configured `Encoder` escapes them like any other string.

## C# members

Member names and values are unchanged: `in-transit` is still `InTransit`, numbered in declaration order.
Authored values whose names collide, which previously failed to compile with CS0102, now get numeric
suffixes; the first value keeps the name (`enum: [a, A]` generates `A` and `A2`). A repeated authored
value generates one member.

## Schema unions

Unions stay native C# unions, serialized by System.Text.Json:

- A union with a generated enum case gets a generated classifier. With several object cases it uses
  System.Text.Json's structural classifier over a copy of the options in which the enum reads strings
  only (the copy is used to classify, never to read values); otherwise it routes JSON strings to the
  enum, objects to the object case and booleans to the boolean case.
- The enum case reads the same spellings as the enum elsewhere (`"OnHold"` selects `PetStatus.OnHold`),
  and numbers are rejected.
- A discriminator on a generated enum property matches the exact mapping values first, then the enum's
  other spellings (`"Created"` selects the `created` case). A spelling that would select several cases is
  rejected. Plain `type: string` discriminators match exactly, as before.

An enum still cannot share a union with string, number or other enum alternatives (MOA025).

## Route, query, header, cookie and form inputs

ASP.NET Core binds enums with `Enum.TryParse`, which knows neither the authored values nor these rules.
For an operation with generated enum inputs, the generated endpoint mapping therefore binds
`EnumParameter<TEnum, TCodec>` adapters, which implement `IParsable<T>`, and passes their values to the
handler. Binding stays with ASP.NET Core:

- an invalid value is a `400 Bad Request` (or a `BadHttpRequestException` with
  `RouteHandlerOptions.ThrowOnBadRequest`), also under `UseExceptionHandler` and problem details;
- a missing required value is a 400, a missing optional value is `null`;
- an explicit empty query value (`?state=`), query array element, or scalar header is rejected unless
  `""` is an authored value; an empty optional form field is `null` if the enum has no empty member;
- arrays read repeated query values and the elements produced by ASP.NET Core's comma-separated
  header parser. The header parser drops empty elements before enum binding;
- binding names, attributes, defaults and validation attributes are those of the generated `Parameters`
  record and the authored multipart field names.

Handlers and their `Parameters` and `Request` records are unchanged. Operations without generated enum
inputs or multipart bodies are mapped exactly as before.

### Endpoint filters and metadata

For operations with generated enum inputs or a multipart body, what the framework sees between binding
and the handler changes:

- `EndpointFilterInvocationContext.Arguments` holds the adapters (`EnumParameter<ShipmentState, …>`) and
  binding models instead of the enum and the handler's `Parameters` or `Request` record, in the
  same positions. `context.GetArgument<ShipmentState>(0)` throws `InvalidCastException`.
- `IParameterBindingMetadata` and ApiExplorer describe the adapter types and the binding models' form
  fields; parameter names are unchanged.
  Response metadata is unchanged. The authored OpenAPI document (`MapOpenApiSchemas()`) remains the
  description of the API.

Filters that read these arguments should use `GetHandlerArgument<T>` (namespace `MinimalOpenAPI`), which
returns the argument as the handler receives it, for every operation:

```csharp
endpoint.AddEndpointFilter(static (context, next) =>
{
    // Before: context.GetArgument<ShipmentState>(0) and context.GetArgument<GetShipmentEndpointBase.Parameters>(1)
    var state = context.GetHandlerArgument<ShipmentState>(0);
    var parameters = context.GetHandlerArgument<GetShipmentEndpointBase.Parameters>(1);
    return next(context);
});
```

`GetHandlerArgument` returns a projection for the binding types, so assigning a new value to
`context.Arguments[i]` with the handler's type is not supported for these operations.

## Application JSON converters

A converter registered in `JsonSerializerOptions.Converters` takes precedence over the generated
converter. A common one is `options.SerializerOptions.Converters.Add(new JsonStringEnumConverter())`:

- Generated enum members carry `[JsonStringEnumMemberName("<authored value>")]`, so such a converter
  writes the authored values too. It reads exact authored values (no C# names or case variants) and, by
  default, numbers.
- The generated union classifiers detect a replaced converter and classify as System.Text.Json does for
  it, so classification and deserialization agree; discriminators then match the exact mapping values only.
- Authored values with leading or trailing white space carry no `[JsonStringEnumMemberName]`, because
  `JsonStringEnumConverter` rejects such names.

Remove an application-wide enum converter to get the contract's reading rules for generated enums.

## Native AOT and trimming

The codecs, converter, adapters and union classifiers use no reflection or runtime code generation, and
publish without trimming or Native AOT warnings. This does not make MinimalOpenAPI applications Native AOT
compatible (see [#128](https://github.com/Kralizek/MinimalOpenApi/issues/128)).

## Generated code

Each document's contracts contain a `MinimalOpenApiEnumCodecs` class with one codec per generated enum
(`MinimalOpenApiEnumCodecs.ShipmentStateCodec`), implementing `MinimalOpenAPI.Enums.IEnumCodec<TEnum>`.
The codecs, `CodecEnumJsonConverter<TEnum, TCodec>`, `EnumParameter<TEnum, TCodec>` and
`OptionalEnumParameter<TEnum, TCodec>` are public so that contracts and endpoints can be generated in
different projects, and hidden from IntelliSense: they are infrastructure for generated code. A schema
named `MinimalOpenApiEnumCodecs` reports MOA014. See
[architecture](architecture.md#generated-enums-and-their-codecs) for the generated shapes.

## Migrating

The OpenAPI document's values are now the wire format. Handlers compile unchanged, but clients and
filters may observe:

| Before | Now |
|---|---|
| Enums written as C# names (`"InTransit"`), except enums read by unions | authored values (`"in-transit"`) everywhere |
| Integers and numeric strings read as ordinals, including undefined ones | rejected unless authored |
| `"InTransit, Delivered"` read as a flag combination | rejected |
| Case variants matching several members read as the first declared member | rejected |
| Path, query and header values: exact C# names only | authored values and the aliases above |
| Union enum cases and enum discriminators: exact authored values only | also C# names, case variants and white space |
| Undefined values written as numbers | `JsonException` |
| Top-level enum (and other scalar) JSON request bodies read from the query string | read from the body |
| Filters see the enum and `Parameters`/`Request` types of operations with enum inputs | binding types; use `GetHandlerArgument<T>` |

To migrate:

- Update clients that read C# names or numbers to the authored values. Clients sending C# names keep
  working; clients sending numbers must send the values.
- Replace `GetArgument<T>` with `GetHandlerArgument<T>` in filters of operations with enum inputs.
- If the application registers `JsonStringEnumConverter` globally, decide whether to keep it (it now
  writes authored values and reads them exactly) or remove it to use the contract's reading rules.
- Fix handlers that return values outside the enum.
