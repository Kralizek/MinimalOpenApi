# Generated contracts and handler implementation

After adding or changing an `<OpenApi>` item, run `dotnet build`; inspect the emitted `<OperationId>EndpointBase` and its exact `HandleAsync` override. Generated namespaces are `{RootNamespace}.{SpecName}.Contracts` and `{RootNamespace}.{SpecName}.Endpoints`. Use the actual emitted signature and namespace; never infer them solely from an OpenAPI name.

## Choose schema ownership by intended coupling

For **new API design**, prefer inline request/response schemas beneath the operation's media-type `schema` when an endpoint's transport contract should evolve independently. This includes endpoint-specific projections, commands, envelopes, filters, and response wrappers. Use `components/schemas` for schemas whose identity and evolution are **intentionally shared**: business concepts such as a value object **or** shared transport contracts that multiple operations deliberately commit to maintain together.

Semantic ownership and planned coupling matter more than whether the schema is called *business* or *transport*. Identical wire shapes alone do not justify sharing; conversely, a deliberately shared transport schema is valid. **When migrating**, preserve existing named component schemas and intended reuse unless there is an explicit, compatibility-reviewed redesign. Do not mechanically inline an established component because it represents a transport DTO.

Inline schemas can contain **nested object properties**, inline arrays of objects, and deeper nested combinations: these generate additional typed records rather than falling back to `object` or `object[]` for supported JSON shapes.

```yaml
paths:
  /orders:
    post:
      operationId: createOrder
      requestBody:
        required: true
        content:
          application/json:
            schema:
              type: object
              required: [customer]
              properties:
                customer:
                  type: object
                  required: [name]
                  properties:
                    name:
                      type: string
                lines:
                  type: array
                  items:
                    type: object
                    required: [sku, quantity]
                    properties:
                      sku:
                        type: string
                      quantity:
                        type: integer
      responses:
        "201":
          description: Created
          content:
            application/json:
              schema:
                type: object
                properties:
                  orderId:
                    type: string
                    format: uuid
```

Generated names are scoped and deterministic, but **inspect generated C# before coding against them**; do not invent nested type names. Both shared business concepts and intentionally shared transport schemas may be referenced from inline operation shapes. Do not extract components merely to deduplicate fields, or inline existing components solely to enforce a style preference. Preserve intentional reuse during migrations.

This recommendation concerns **JSON** request/response schemas. Multipart form arrays of objects and dictionaries remain unsupported (MOA011), even though JSON inline arrays of objects work.

Typical mappings:
- Path parameters become direct handler parameters; query, header, and cookie parameters appear in nested `Parameters` records. Cookie binding needs application-specific access.
- Inline body objects become nested `Request` records; component object schemas become contracts; string enums become C# enums that read and write the authored values (also reading C# names), including in route, query, header and form inputs; `allOf` object branches flatten.
- `readOnly` / `writeOnly` may yield separate `*Request` and `*Response` contracts.
- JSON and `application/problem+json` responses yield status-specific result types. A single distinct effective type yields one result, multiple yield `Results<...>`.
- Binary/file responses yield nested `<Status>File` wrappers (for example `OkFile`) built from a `Stream` or `byte[]`. A concrete media type is fixed; a wildcard such as `image/*` requires a matching concrete `contentType` argument.
- Properties are nullable when they are optional (not in the parent's `required` list) or when their schema, or the component a `$ref` points to, is nullable (`nullable: true` or a 3.1 `"null"` type). Do not add `null!` suppressions for such properties; assign `null` directly.
- `multipart/form-data` binary strings become `IFormFile`; binary arrays become `IReadOnlyList<IFormFile>`; nested form objects bind via dotted keys. Required form fields and files are enforced with a `400` before the handler runs, as are malformed values and empty values of non-string fields, and the handler never receives a `null` `Request`, so do not add null checks for required members. Endpoint filters of multipart operations see a binding model; read it with `context.GetHandlerArgument<T>(index)`. Object arrays and dictionaries in forms are unsupported (MOA011).
- A component mapped with `<MinimalOpenApiType>` generates no type: every `$ref` to it (parameters, bodies, results, properties, items, dictionary values) uses the mapped CLR type, with usage-site nullability (`Nullable<T>` for value types), no schema-derived validation and no `Request`/`Response` variants. Use the mapped type directly in handlers.
- In multipart forms a mapped type is constructed from its schema; a type that cannot be (for example an immutable domain type) implements `IMinimalOpenApiFactory<TSelf, TInput>` (namespace `MinimalOpenAPI`, .NET 10+), with `TInput` the generated `{Schema}FactoryInput` record in the Contracts namespace (for a primitive collection, the item array such as `int[]`). Required schema properties of a posted mapped component are enforced with a `400`, and `Create` is never called without them. `Create` converts only (exceptions propagate); validate the result with attributes or `IValidatableObject` under `AddValidation()`.
- Named scalar, array and dictionary components (`GameContextId: { type: string }`) generate no type: a `$ref` to them uses the underlying C# type (`string`, `T[]`, `Dictionary<string, T>`). Only object and enum components become named types.
- `additionalProperties` becomes `Dictionary<string, T>`; component keys are normalized to C# identifiers. Keep `$ref` using the original OpenAPI key.

Handlers are unit-testable without a host: construct the handler, build its `Request`/`Parameters`/contract records with object initializers (multipart files with ASP.NET Core's `FormFile`, unions by converting a case), call `HandleAsync` and inspect `Results<...>.Result` or the result's `Value`. Handler bases are public, non-sealed and `HandleAsync` is `public virtual`, so they can be mocked or subclassed. Never test through generated infrastructure (enum codecs, union classifiers, `EnumParameter` adapters) or reflection.

One concrete handler per operation, and at most one concrete `<OperationId>EndpointConfigurationBase` class. Never call base `HandleAsync` (it throws) or manually map the generated operation.

To inspect emitted files, enable Roslyn emission using `EmitCompilerGeneratedFiles` and `CompilerGeneratedFilesOutputPath` as described in [the upstream README](https://github.com/Kralizek/MinimalOpenApi/blob/master/README.md#inspecting-generated-source). Exclude emitted files from `Compile` to avoid compiling duplicates.

ASP.NET Core does not automatically execute generated `DataAnnotations` validation; on .NET 11 MinimalOpenAPI registers ASP.NET Core validation for each endpoint-generating project automatically (a project opts out of its own registration with `MinimalOpenApiValidationRegistration=false`), and on .NET 10 the application opts in with `builder.Services.AddValidation()` in each such project (see [feature support](feature-support.md)). Configure antiforgery, request limits, authentication, and storage policies in application code.
