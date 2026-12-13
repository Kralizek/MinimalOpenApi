# Reusing existing CLR types

A `<MinimalOpenApiType>` item maps a named component schema to a type you already have, for example a strongly typed identifier or an existing contract. MinimalOpenAPI generates no type for the schema and uses yours wherever the schema is referenced: path, query and header parameters, request and response bodies, typed results, DTO properties, array items and dictionary values.

```yaml
components:
  schemas:
    GameContextId: { type: string, example: retail }
    Address:
      type: object
      required: [street, city]
      properties:
        street: { type: string }
        city: { type: string }
```

```xml
<ItemGroup>
  <OpenApi Include="openapi.yaml" />
  <MinimalOpenApiType Include="GameContextId" ClrType="MyApp.History.GameContext" />
  <MinimalOpenApiType Include="Address" ClrType="MyApp.Contracts.PostalAddress" />
</ItemGroup>
```

```csharp
public override Task<NoContent> HandleAsync(GameContext gameContext, CancellationToken cancellationToken)
{
    // "retail" was already parsed into a GameContext by ASP.NET Core.
    return Task.FromResult(TypedResults.NoContent());
}
```

- `Include` is the exact component schema name, and `ClrType` the namespace-qualified metadata name of a public, non-generic type in the project or a referenced assembly (nested types use `+`).
- `OpenApiFile` selects the document when several are configured, matched like `<MinimalOpenApiHandler>` items. Each document can map an identically named schema to a different type. `ItemDefinitionGroup` defaults apply.
- Requiredness and nullability still come from where the schema is used: an optional value type becomes `Nullable<T>`.
- A mapped schema has no `Request`/`Response` variants and does not make the schemas referencing it directional. `allOf` flattening of other schemas is unchanged.
- With `Generate="Contracts"` / `"Endpoints"`, declare the mappings in the Contracts project; the Endpoints project uses them.
- The authored document is published unchanged.

### Problem details

`application/problem+json` payloads resolve mappings like every other response: map the document's problem schemas to ASP.NET Core's types and the generated `<Status>Problem` wrappers, endpoint metadata and JSON metadata use them instead of generated records.

```xml
<MinimalOpenApiType Include="ProblemDetails" ClrType="Microsoft.AspNetCore.Mvc.ProblemDetails" />
<MinimalOpenApiType Include="ValidationProblem" ClrType="Microsoft.AspNetCore.Http.HttpValidationProblemDetails" />
```

```csharp
return new NotFoundProblem(new ProblemDetails { Title = "Document not found", Status = StatusCodes.Status404NotFound });
```

As for any mapped type, the CLR type owns the wire format: `ProblemDetails` writes its extension members at the top level and omits unset standard members.

When the application registers the Problem Details service, payloads that are ASP.NET Core `ProblemDetails` (including the payload of a problem response without schema) are written by it, as ASP.NET Core's own `TypedResults.Problem(...)`:

```csharp
builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context => context.ProblemDetails.Extensions["region"] = "eu-north-1");
```

The service fills `type`, `title` and `status` when unset, adds `traceId`, applies `CustomizeProblemDetails` and runs any custom `IProblemDetailsWriter`. The wrapper still sets the declared status code. When no service is registered, or no writer accepts the request (for example an `Accept` header without JSON), the wrapper writes the payload unchanged as `application/problem+json`. These additions are the application's choice: if the document's problem schema does not allow them (`additionalProperties: false`), don't register the service or don't map the schema to `ProblemDetails`. A custom writer is responsible for writing the declared content type. Generated problem records are not `ProblemDetails` and are never passed to the service.

**The type owns its wire format.** MinimalOpenAPI does not check that it matches the schema and emits no schema-derived validation for it:

- **Route, query and header values** are bound by ASP.NET Core through the type's `TryParse` / `IParsable<T>`. Invalid values are rejected with 400 before the handler runs. A mapped enum is parsed by its case-sensitive member names, so if its wire values differ from its member names, map the parameter to a type with `TryParse` instead. (Generated enums read the document's values; see [Generated enums](enums.md).)
- **JSON bodies** go through System.Text.Json: register a converter with `[JsonConverter]` on the type, or for the whole application with `builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(...))`. For enums, `[JsonStringEnumMemberName]` sets the wire values.

MOA023 reports invalid items, and MOA024 a `ClrType` that is not found, inaccessible, ambiguous or generic. See [`sample/TypeReuse`](../sample/TypeReuse).
