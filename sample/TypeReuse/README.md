# TypeReuse sample

Named component schemas mapped to **existing CLR types** with `<MinimalOpenApiType>` (see
[`TypeReuse.csproj`](TypeReuse.csproj)). MinimalOpenAPI generates no type for these schemas and uses
the existing ones in parameters, bodies, results and generated DTO properties.

| Schema | Existing type | Shows |
|--------|---------------|-------|
| `GameContextId` (`type: string`) | [`GameContext`](Domain/GameContext.cs) | A strongly typed identifier. The route value is parsed by ASP.NET Core through `IParsable<T>` (unknown values are rejected with 400 before the handler runs), and an attribute-registered converter writes it as the plain string. |
| `Region` (`enum: [eu, us]`) | [`Realm`](Domain/Realm.cs) | An existing enum whose member names differ from the wire values; `[JsonStringEnumMemberName]` provides the wire values in JSON. |
| `Address` (`{ street, city }`) | [`PostalAddress`](Domain/PostalAddress.cs) | An existing contract with a different CLR shape; a converter registered for the whole application in [`Program`](Program.cs) keeps the authored wire format. |

**Consumer responsibilities.** A mapping is a declaration of trust: the type must read and write the
schema's wire representation. MinimalOpenAPI emits no schema-derived validation for mapped values and
does not compare the type with the schema.

- Route, query and header values bind through `TryParse` / `IParsable<T>`. A mapped enum is parsed by its
  case-sensitive member names (generated enums read their authored values), which is why `Realm` is only used in bodies here; map a parameter whose
  wire values differ from the member names to a type with `TryParse`, like `GameContext`.
- JSON bodies use System.Text.Json: put `[JsonConverter]` on the type, or register the converter with
  `builder.Services.ConfigureHttpJsonOptions(...)`.

```shell
dotnet run --project sample/TypeReuse
curl http://localhost:5000/games/retail/characters
curl -X POST http://localhost:5000/games/classic/characters -H "Content-Type: application/json" \
  -d '{"name":"Cora","region":"us","home":{"street":"3 Quay Street","city":"Westmouth"}}'
curl http://localhost:5000/games/unknown/characters   # 400: not a GameContext
curl http://localhost:5000/openapi/v1.yaml            # the authored contract, unchanged
```

End-to-end coverage: `tests/MinimalOpenAPI.TypeReuse.IntegrationTests`.
