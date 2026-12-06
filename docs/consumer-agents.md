# Consumer Agent Guide — MinimalOpenAPI

This guide is for coding agents integrating `MinimalOpenAPI` into an ASP.NET Core application. An installable [consumer agent skill](../skills/minimalopenapi/SKILL.md) provides a concise workflow and focused references.

## Purpose

MinimalOpenAPI is a **contract-first** framework for ASP.NET Core Minimal APIs.

- The OpenAPI document is the source of truth.
- A Roslyn incremental generator reads the document at build time.
- The generator emits contracts, handler base classes, DI registration, endpoint mapping, and endpoint metadata.
- Consumer code implements the generated handler base classes.

Do not treat the generated C# as the primary contract and do not edit generated files.

## Package selection

Reference only the `MinimalOpenAPI` package. Version 1.1.0 below illustrates 1.1 features; for new projects verify the current stable package version, and preserve the installed version of existing applications unless upgrading:

```xml
<PackageReference Include="MinimalOpenAPI" Version="1.1.0" />
```

The package contains both the source generator and the required ASP.NET Core runtime services. `MinimalOpenAPI.Abstractions`, `MinimalOpenAPI.Parser.Yaml`, and `MinimalOpenAPI.Parser.Json` are bundled implementation assemblies, not separately published consumer packages.

## Requirements

- .NET 10
- ASP.NET Core
- OpenAPI 3.0 or 3.1 in YAML or JSON

## Minimal integration

### 1. Add the package and document

```xml
<ItemGroup>
  <PackageReference Include="MinimalOpenAPI" Version="1.1.0" />
  <OpenApi Include="openapi.yaml" />
</ItemGroup>
```

### 2. Build before writing handlers

```shell
dotnet build
```

The generated types become available to the compilation after the first successful build.

### 3. Register services and endpoints

```csharp
using MinimalOpenAPI;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddMinimalOpenApi();

var app = builder.Build();
app.MapMinimalOpenApiEndpoints();
app.Run();
```

Call `AddMinimalOpenApi()` and `MapMinimalOpenApiEndpoints()` once per application.

### 4. Implement each generated handler

Given:

```yaml
paths:
  /todos/{id}:
    get:
      operationId: getTodo
      parameters:
        - name: id
          in: path
          required: true
          schema:
            type: string
            format: uuid
      responses:
        "200":
          description: Found
          content:
            application/json:
              schema:
                $ref: "#/components/schemas/Todo"
        "404":
          description: Not found
```

Implement the generated base class:

```csharp
public sealed class GetTodoEndpoint(ITodoStore store)
    : GetTodoEndpointBase
{
    public override async Task<Results<Ok<Todo>, NotFound>> HandleAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var todo = await store.FindAsync(id, cancellationToken);
        return todo is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(todo);
    }
}
```

Do not call `base.HandleAsync(...)`; the base implementation throws `NotImplementedException` by design.

Unit-test handlers directly: construct the handler with its dependencies, build the generated `Request`,
`Parameters` and contract records with object initializers, call `HandleAsync` and inspect the typed result
(`Results<...>.Result`, problem wrapper `Value`). No host is needed, and tests must not use generated
infrastructure (enum codecs, union classifiers, `EnumParameter` adapters) or reflection. See
[Unit-testing handlers](testing-handlers.md).

## Handler response ownership (1.1+)

The authored OpenAPI contract lists **all** HTTP responses callers can observe. The generated handler only needs types for responses it actually produces; authentication, authorization or exception middleware may produce other statuses. Filtering changes handler signatures only, **never** the contract or endpoint response metadata.

```xml
<ItemGroup>
  <OpenApi Include="openapi.yaml" ExcludeStatusCodesFromHandlers="401;403" />
  <MinimalOpenApiHandler Include="getOrder"
                         IncludeStatusCodes="403"
                         ExcludeStatusCodes="409" />
</ItemGroup>
```

Here `Include` is the OpenAPI `operationId`; `IncludeStatusCodes` restores a globally excluded status and `ExcludeStatusCodes` removes a handler-unowned status. Filters apply global excludes, per-handler includes, then per-handler excludes; excludes win. Every named status must be declared for the operation. Semicolon expansion permits `Include="createName;updateName"` with the same metadata.

With one document, `OpenApiFile` may be omitted; with multiple `<OpenApi>` items it is required and must match the **full configured** `<OpenApi Include="...">` path. Explicit selectors are validated even for one document. Invalid selectors or statuses cause MOA015.

**Verify ownership before filtering:** a response is not automatically middleware-owned because it is 400, 401, 403 or 500. Configure the middleware and test it. Do not exclude business-owned responses solely to reduce union arity.

Two through six distinct effective handler result types use flat `Results<...>`; more than six use recursively tail-nested `Results<...>` (five outer alternatives plus a sixth nested union). Rebuild and inspect the generated signature; nested alternatives can require explicit conversion through the inner union.

See [response-handling reference](../skills/minimalopenapi/references/response-handling.md) and [ResponseResults sample](../sample/ResponseResults/README.md).

## Contracts in class libraries

An OpenAPI document and its handlers may be declared in a class library (`Microsoft.NET.Sdk` plus `<FrameworkReference Include="Microsoft.AspNetCore.App" />` and the `MinimalOpenAPI` package) that a separate host references. The host calls only `AddMinimalOpenApi()` and `MapMinimalOpenApiEndpoints()`; it needs no own package reference, because the package flows from the library, and may declare its own documents.

The generator running in the host registers every referenced library's document at build time, through the generated `{RootNamespace}.{SpecName}.{SpecName}MinimalOpenApi` entry points. Do **not** add workarounds such as `RuntimeHelpers.RunModuleConstructor` or touching a library type before `AddMinimalOpenApi()`. Only when the generator cannot run in the host, call `<SpecName>MinimalOpenApi.Register()` before `AddMinimalOpenApi()`.

Handlers and endpoint configurations may be implemented in the library or in any project referencing it (for example the host): derive from the generated base class. That project needs no `<OpenApi>` item; its generator registers the implementation. A library does not report MOA001 for handlers it leaves unimplemented; the application reports it when no project implements one, and MOA002/MOA003 when two projects do.

`<OpenApi Generate="...">` selects what an item generates: `Contracts` (DTOs only), `Endpoints` (handler and configuration bases, mapping, registration, entry point; the DTOs come from a referenced project generating `Contracts` for the same document), or both (the default). Point both items at the same file. MOA020 means no referenced project generates the contracts, and MOA021 means they were generated from a different version of the document or with a different `ReadWriteSchemaHandling`.

## Reusing existing CLR types

Map a named component schema to an existing type with `<MinimalOpenApiType Include="SchemaName" ClrType="Namespace.Type" />` (add `OpenApiFile` when several documents are configured). Use it for strongly typed identifiers (a string schema mapped to a domain type) and to reuse existing DTOs, enums and value objects instead of generated duplicates.

- The schema generates no type; every reference to it, including parameters, bodies, results, properties, array items and dictionary values, uses the mapped type. Do **not** write adapters between a generated type and the domain type for mapped schemas.
- The type owns its wire format. Make route, query and header values parseable with `TryParse` / `IParsable<T>`; ASP.NET Core rejects invalid values with 400 before the handler. A mapped enum parameter is parsed by case-sensitive member name, so use a `TryParse` type when the wire values differ (generated enums read their authored values). Give JSON-bound types a converter (`[JsonConverter]` or `ConfigureHttpJsonOptions`) that reads and writes the authored representation; `[JsonStringEnumMemberName]` for enum values.
- No schema-derived validation is emitted for mapped values. Requiredness and nullability still follow the usage site.
- Do not change the authored contract to match the CLR type; the contract stays authoritative and is published unchanged.
- With `Generate="Contracts"` / `"Endpoints"`, declare mappings only in the Contracts project.
- MOA023: fix the item (unknown schema or document, missing metadata, duplicate). MOA024: the `ClrType` is not found, inaccessible, ambiguous or generic.

## Generated namespaces

Each OpenAPI document gets a namespace segment derived from the file name:

```text
{RootNamespace}.{SpecName}.Contracts
{RootNamespace}.{SpecName}.Endpoints
```

When multiple files would derive the same spec name, set explicit `Namespace` metadata:

```xml
<ItemGroup>
  <OpenApi Include="apis/orders/openapi.yaml" Namespace="Orders" />
  <OpenApi Include="apis/payments/openapi.yaml" Namespace="Payments" />
</ItemGroup>
```

Duplicate resolved spec names produce `MOA009`.

## Generated shapes

Agents should inspect the generated signatures rather than guessing them.

General rules:

- component object schemas produce records;
- string enums produce C# enums whose wire format is the document's values everywhere (JSON, unions, route, query, header, cookie and form); C# names and unambiguous case variants are also read, numbers are not (see `docs/enums.md`);
- inline request bodies produce nested `Request` records;
- non-path parameters are grouped into a nested `Parameters` record;
- path parameters are direct handler arguments;
- multiple distinct effective response result types use flat `Results<>` for two through six types and tail-nested unions beyond six;
- inline response objects produce status-specific nested records;
- `application/problem+json` produces status-specific typed wrappers;
- binary/file responses produce status-specific file wrappers such as `OkFile`;
- `additionalProperties` maps to `Dictionary<string, T>`;
- inline object array items produce generated item records rather than `object[]`;
- `allOf` object branches are flattened into one contract shape.

When exact generated source is needed, enable Roslyn generated-file emission as documented in the repository README.

## Intentional schema sharing and independent endpoint evolution

For new endpoints, prefer **inline** request/response shapes under the operation's `requestBody` or response media type when those transport contracts should evolve independently. Use `components/schemas` for **intentionally shared contracts**, whether they represent business concepts (such as value objects) or transport DTOs that multiple operations deliberately share and are expected to evolve together.

The decision is about **semantic ownership and intentional coupling**, not the business-versus-transport label or the number of identical fields. Do not extract identical endpoint DTOs merely for deduplication. When migrating an existing API, **preserve named schemas and deliberate reuse**, even for transport schemas; do not mechanically inline them. An inline endpoint shape may `$ref` any intentionally shared component.

Nested inline objects and arrays of inline objects are supported for JSON and produce generated typed records. For example:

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
                    required: [sku]
                    properties:
                      sku:
                        type: string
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

MinimalOpenAPI generates operation-scoped request/response records and nested types from supported inline shapes. Endpoint-specific transport types can evolve without forcing changes to unrelated operations, while intentionally shared business or transport schemas can remain referenced through `$ref`. Build and inspect the emitted names before implementing handlers; never invent nested C# symbols. This advice applies to JSON payloads: **multipart form arrays of objects and dictionaries are not supported**, even though JSON inline array item objects are.

See the [generated-types reference](../skills/minimalopenapi/references/generated-types.md) and [feature matrix](schema-feature-roadmap.md).

## `readOnly` and `writeOnly`

The default mode is `Auto`:

```xml
<OpenApi Include="openapi.yaml"
         ReadWriteSchemaHandling="Auto" />
```

- `Ignore` keeps neutral contracts.
- `Auto` generates request/response variants only when reachable directional properties require different shapes.
- `Split` always generates request and response graphs from operation body roots.

Do not assume a component type such as `Account` is always used directly in an operation. Build and use the generated `AccountRequest` or `AccountResponse` type when the handler signature requires it.

## Schema-name normalization

OpenAPI component keys are normalized deterministically into valid C# type names.

Examples:

```text
Billing.InvoiceStatus -> BillingInvoiceStatus
123-invoice           -> Value123Invoice
order_item             -> OrderItem
```

Always keep `$ref` values pointed at the original OpenAPI key. The generator resolves the original key and applies the shared name map internally.

Do not recreate the normalization algorithm in consumer code. Name collisions are reported through `MOA012`–`MOA014` and must be fixed in the contract.

## Multipart request bodies

A `multipart/form-data` request generates a form-bound nested `Request` record.

- `type: string`, `format: binary` maps to `IFormFile`;
- an array of binary strings maps to `IReadOnlyList<IFormFile>`;
- scalar fields use normal primitive mappings;
- nested objects bind through dotted keys such as `metadata.title`.

Required form fields and files are enforced before the handler runs: a form missing any of them is rejected with `400 Bad Request`, and the handler never receives a `null` `Request`. Malformed values, and empty values of fields that are not strings, files or enums with an empty member, are rejected with `400` too. Handlers do not need null checks for required members, and should not return their own `400` for missing required fields.

Use the generated request type exactly as emitted. Do not replace it with a manually authored form model. The generated endpoint binds the form field by field and reconstructs the `Request` record; endpoint filters see a binding model and must read it with `context.GetHandlerArgument<T>(index)`.

Form fields of components mapped with `<MinimalOpenApiType>` are bound field by field and the generated code constructs the mapped type: through its parameterless constructor or a constructor whose parameters match the schema properties, setting optional members only when posted, and filling primitive collections with `Add`. The consumer type's own validation attributes run under `AddValidation()`. If the type cannot be constructed from the schema (an unmatched constructor parameter or required member, an `init`-only optional member, an incompatible member type), or the form contains an array of objects, a dictionary or `allOf`, the whole form falls back to the framework's reflection-based complex form mapper; that path is not Native AOT-compatible and fails with error `MOA029` under `PublishAot`/`PublishTrimmed`; with the Request Delegate Generator on in a JIT build (`EnableRequestDelegateGenerator=true`, also in a library) the `MOA029` warning instead says that `AddValidation()` does not validate the operation. Fix the CLR type rather than suppressing the warning; `*.MappedForms.g.cs` states how each form is bound. Required properties of a mapped component's schema are enforced with a `400` when the form contains the component, and the type is never constructed without them. For an immutable domain type that cannot be constructed conventionally, implement `IMinimalOpenApiFactory<TSelf, TInput>` with `TInput` the generated `{Schema}FactoryInput` record (Contracts namespace), or the item array (for example `int[]`) for a primitive collection; keep `Create` a pure conversion (no validation errors, no exceptions for client input) and validate the created value with attributes or `IValidatableObject` under `AddValidation()`. Do not author your own input DTO.

Array-of-object and dictionary form fields produce `MOA011`. Restructure the contract rather than bypassing the diagnostic unless the endpoint is intentionally implemented outside MinimalOpenAPI.

Antiforgery, request-size limits, file validation, and storage remain application concerns. Configure them through ASP.NET Core and a concrete class inheriting from the generated `<OperationId>EndpointConfigurationBase` type.

## Endpoint configuration

For operation-specific policies, inherit from the generated abstract `<OperationId>EndpointConfigurationBase` type and override `Configure(RouteHandlerBuilder endpoint)`.

MinimalOpenAPI applies contract-derived endpoint metadata before invoking this method, so the application configuration is the final configuration layer. Configure authorization, rate limiting, request limits, antiforgery, OpenAPI metadata, and other endpoint conventions here rather than editing generated mapping code.

Only one concrete configuration may exist per operation; duplicates produce `MOA003`. Configurations are generated as singleton registrations and run during endpoint mapping, **not per request**. Do not inject scoped services into them. The `RouteGroupBuilder` returned by `app.MapMinimalOpenApiEndpoints()` may be configured for policies shared by **all** generated endpoints across all OpenAPI documents; this is distinct from per-operation configuration. Published schemas from `MapOpenApiSchemas()` are mapped separately and must be secured separately when necessary.

See the [dedicated endpoint-configuration reference](../skills/minimalopenapi/references/endpoint-configuration.md) for examples, policy registration, lifetime and troubleshooting.

## Publishing the authored document

Configure an explicit public path:

```xml
<OpenApi Include="openapi.yaml"
         PublishAs="/openapi/schema.yaml"
         DisplayName="Todo API"
         DisplayVersion="1.1.0" />
```

Map published documents:

```csharp
app.MapMinimalOpenApiEndpoints();
var schemas = app.MapOpenApiSchemas();
```

Every document that generates endpoints is copied to the build and publish output, including those of projects referencing the declaring library, so a host serves a library's documents with `MapOpenApiSchemas()`. Do **not** add `Content` items that copy the document to `openapi/schemas/...` yourself. Only documents with `PublishAs` are exposed over HTTP.

`MapOpenApiSchemas()` returns descriptors containing `PublicPath`, `Name`, `Version`, `FullName`, and `Endpoint`. These can be passed to Swagger UI, Scalar, or another viewer.

Do not add runtime OpenAPI generation unless the application intentionally needs a separate code-first document.

## Key invariants

Agents must preserve these rules:

1. Change the OpenAPI document before changing generated contract behavior.
2. Rebuild after every contract change.
3. Never edit files under `obj/` or files marked `// <auto-generated/>`.
4. Implement generated handler base classes instead of duplicating generated routes.
5. Keep exactly one concrete handler per generated operation.
6. Keep exactly one concrete endpoint configuration per generated operation.
7. Do not add manual `app.Map*` routes for operations already generated.
8. Do not reference bundled parser or abstraction assemblies directly from consumer projects.
9. Use generated request, response, parameter, and result types exactly as required by the handler signature.
10. Fix generator diagnostics in the contract or implementation rather than suppressing them without analysis.

## Supported surface to consider before designing workarounds

MinimalOpenAPI 1.1 supports:

- OpenAPI 3.0 and 3.1;
- YAML and JSON;
- multiple documents;
- nested inline objects and inline array item objects;
- enums, dictionaries, validation metadata, and `allOf`;
- `readOnly` and `writeOnly` splitting;
- reusable and path-level parameters;
- parameter defaults;
- typed problem responses;
- multipart files and nested form objects;
- schema publishing and viewer integration;
- deterministic component-name normalization;
- reuse of existing CLR types for named component schemas (`<MinimalOpenApiType>`);
- handler response ownership/filtering and nested result unions;
- native C# 15 unions for supported JSON `oneOf` and `anyOf` schemas.

Before adding manual models or endpoints, check the repository README, samples, and feature support matrix.

## Unsupported or partially supported OpenAPI constructs

The following are limitations of MinimalOpenAPI's generator, **not** invalid OpenAPI syntax. Do not silently delete semantics or substitute a different construct to make generation succeed.

- **`oneOf` and `anyOf`:** use native unions for supported JSON shapes on a package version that implements them. Use the .NET 11 SDK, C# 15, and System.Text.Json 11 (explicit package reference on `net10.0`). See [schema unions](../README.md#schema-unions) for case selection, diagnostics, and metadata limitations. Neither keyword is equivalent to `allOf`, and mapping to a CLR union does not validate JSON Schema match counts.
- **OpenAPI 2.0:** not supported; use OpenAPI 3.0 or 3.1.
- **Request media types:** JSON and multipart are supported; other media types are deferred. Multiple request media types are limited, with JSON preferred where JSON and multipart coexist.
- **Response media types:** non-JSON text and multiple response media types are not generated; a response whose media types are all unsupported reports MOA018.
- **Multipart form shapes:** arrays of objects and dictionaries are unsupported (MOA011), unlike JSON inline object arrays.
- **Parameter serialization:** `style` and `explode` configuration is not generated.
- **Response headers:** not generated as typed response contracts.
- **DTO property `default`:** not generated; supported operation parameter defaults are generated.
- **`deprecated` mapping:** generation of corresponding C# obsolete metadata is deferred.
- **`example` / `examples`:** retained in authored documentation but not emitted as generated C# metadata.

See the [feature support reference](../skills/minimalopenapi/references/feature-support.md) and the detailed [feature roadmap](schema-feature-roadmap.md).

## Other runtime limitations

- Native AOT and trimming are verified for specific combinations only (linux-x64; see the README table and the [phase 5 notes](native-aot-phase5.md#work-package-f-certification-matrix)): Native AOT of a single application (SDK 11.0.100 on `net10.0`/`net11.0`, SDK 10.0.404 on `net10.0`) and of the class-library layouts (SDK 11.0.100, `net10.0`/`net11.0`); `PublishTrimmed` of a single application only (SDK 11.0.100, `net10.0`/`net11.0`, with a framework startup workaround enabled in the test fixture). Do not claim other combinations as verified. Set only `<PublishAot>true</PublishAot>` (or `PublishTrimmed`). A trimmed `CreateSlimBuilder` application that fails at startup with `TypeLoadException` for `X509Certificate2Collection.GetEnumerator` hits a framework defect: apply the [documented workaround](native-aot-phase5.md#framework-reproduction-trimmed-startup) in the application; do not add it to MinimalOpenAPI. Treat `MOA027`, `MOA028` and `MOA029` as unsupported configurations: fix the cause rather than suppressing them. A successful build, reflection-free JSON test, or `MOA027`-free build is not by itself sufficient evidence; publish and exercise the application. Generated contexts include framework validation problems for JSON-only documents too; preserve this metadata when deliberately replacing the resolver chain.
- Runtime `DataAnnotations` validation is not automatically executed by ASP.NET Core Minimal APIs. With two-phase generation, ASP.NET Core enforces the generated constraints on JSON bodies, query/header parameters and multipart fields before the handler runs: on .NET 11 automatically (each endpoint-generating project registers its own validation through `AddMinimalOpenApi()`; this is a behavior change, previously accepted invalid requests now get 400; `<MinimalOpenApiValidationRegistration>false</MinimalOpenApiValidationRegistration>` omits that generated call in the project that sets it only, so a host opt-out does not disable the registrations of referenced endpoint-generating libraries, and the project's endpoints are then validated only through its own explicit `AddValidation()`), on .NET 10 only in projects that call `builder.Services.AddValidation()`. Not validated: single-phase generation (MOA033 when the project calls `AddValidation()`) and path parameters. On .NET 10, endpoints mapped in a referenced class library are validated only if the library exposes an extension method calling `AddValidation()` and the host calls it, besides its own (ASP.NET Core validates per project); keep one call site per project, because two call sites silently disable that project's validation (MOA032); MOA031 reports a project with validated inputs and no call site. MOA031–MOA033 are warnings: under warnings-as-errors, fix the cause or suppress the specific code in the reporting project with a reason. Do not suppress MOA031 to hide missing validation unless it is intended. Error keys are C# property names (`Details_Name` for the multipart field `details.name`). Do not add a custom validation framework to work around these; document the gap instead.
- Generated `integer` range validation is exact for `int` and `int64`, including beyond 2^53, near both `long` limits and fractional authored bounds (rounded inward: `minimum: 1.5` rejects `1`). `int64` uses trim-safe `Int64RangeAttribute` metadata rather than `Range(double, double)`; `int` keeps `Range(int, int)`; handler signatures are unchanged. Other numeric formats retain their existing validation.
- String length metadata uses `StringLength`; generated arrays and multipart file lists use reflection-free `CollectionLengthAttribute`, not `MinLength`/`MaxLength`. Optional absent collections still pass minimum-length validation. Attribute-inspecting code and message assertions must account for the changed metadata/default wording; error keys remain CLR names.
- Cookie parameters require application-specific binding or `HttpContext` access.
- Multipart arrays of objects and dictionaries are not supported.
- Non-JSON text response families are not yet generated.
- Endpoint filters of operations with generated enum inputs or a multipart body see binding types in `context.Arguments`; read them with `context.GetHandlerArgument<T>(index)`. Do not replace those arguments with the handler's types.

## Troubleshooting

| Symptom | Likely cause | Action |
|---|---|---|
| Generated types are missing | Missing or invalid `<OpenApi>` item | Verify the path and rebuild. |
| `MOA001` | No concrete handler implementation (in an application, also reported for handlers a referenced library leaves unimplemented) | Inherit from the generated endpoint base and override `HandleAsync`, in the declaring project or in any project referencing it. |
| `MOA002` | Duplicate handlers, possibly in different projects | Keep one concrete handler for the operation. |
| `MOA003` | Duplicate endpoint configuration implementations, possibly in different projects | Keep one concrete configuration. |
| `MOA004` | YAML/JSON parse failure | Validate and minimize the document. |
| `MOA008` | Unresolved parameter `$ref` | Correct the reference to `components/parameters`. |
| `MOA009` | Duplicate resolved document namespace | Add unique `Namespace` metadata. |
| `MOA010` | Invalid read/write mode | Use `Ignore`, `Auto`, or `Split`. |
| `MOA011` | Unsupported multipart field shape | Restructure arrays of objects or dictionaries. |
| `MOA012`–`MOA014` | Generated-name collision | Rename the conflicting schema or property in OpenAPI. |
| `MOA015` | Invalid handler-response configuration | Verify document selector, operation ID, declared statuses and filter precedence. |
| `MOA016` | Duplicate operation ID | Give each operation a unique `operationId`. |
| `MOA017` | Unsupported/unresolved schema `$ref` | Correct the contract to use supported local schema references. |
| `MOA018` | Response declares only unsupported media types | Use JSON, problem details or a binary/file media type, or accept a body-less generated result. |
| `MOA019` | Unsupported/unresolved response `$ref` | Reference a response declared under `components/responses` in the same document. |
| `MOA020` | `Generate="Endpoints"` but no (or several) referenced projects generate the document's contracts | Reference exactly one project with `Generate="Contracts"` (or the default) for the same file, or add `Contracts`. |
| `MOA021` | Referenced contracts were generated from a different document version or `ReadWriteSchemaHandling` | Point both items at the same file with the same settings and rebuild. |
| `MOA022` | Invalid `Generate` value | Use `Contracts`, `Endpoints`, or `Contracts;Endpoints`. |
| `MOA023` | Invalid `MinimalOpenApiType` item (missing `Include`/`ClrType`, unknown document or component schema, missing `OpenApiFile` with several documents, duplicate) | Fix the item; map each component schema once per document. |
| `MOA024` | The `ClrType` of a `MinimalOpenApiType` cannot be resolved (not found, inaccessible, ambiguous or generic) | Use the namespace-qualified metadata name of a public, non-generic type the project can see. |
| `MOA025` | Unsupported schema union | Check the reported schema path and use a supported JSON shape with distinguishable cases. |
| `MOA026` | Missing System.Text.Json union API | Reference System.Text.Json 11 or later on .NET 10, or target .NET 11 or later. |
| `MOA027` | Single-phase generation: other source generators cannot see the generated code (error with `PublishAot`/`PublishTrimmed`, warning for a JIT build with `EnableRequestDelegateGenerator=true`) | Build with the .NET SDK 10.0.400 or later (or the .NET 11 SDK); remove `MinimalOpenApiPreCompilation=false`. |
| `MOA028` | A `PublishAot`/`PublishTrimmed` host references a library whose generated endpoints were not intercepted (error) | Set `EnableRequestDelegateGenerator=true` in that library's own project and rebuild it; MinimalOpenAPI never enables it. |
| `MOA030` | A `PublishAot`/`PublishTrimmed` project that generates endpoints sets `EnableRequestDelegateGenerator=false` (error) | Remove the setting or set it to `true`. |
| `MOA031` | .NET 10: validated request inputs but no `AddValidation()` call site in the project (warning) | Call `AddValidation()` once in the project (a library: from an extension method the host calls), or suppress if intended. |
| `MOA032` | .NET 10: several `AddValidation()` call sites in one project (warning) | Keep one call site in that project. |
| `MOA033` | Single-phase generation in a project calling `AddValidation()`: generated endpoints are not validated (warning) | Build with the .NET SDK 10.0.400 or later (or the .NET 11 SDK) without `MinimalOpenApiPreCompilation=false`. |
| `NotImplementedException` at runtime | Missing override or call to base implementation | Override `HandleAsync` and remove the base call. |
| `InvalidCastException` from `context.GetArgument<T>` in an endpoint filter | The operation has generated enum inputs or a multipart body, which are bound through adapters and binding models | Use `context.GetHandlerArgument<T>(index)` (namespace `MinimalOpenAPI`). |
| A JSON enum value is rejected or written differently than expected | Generated enums read and write the authored values; an application-wide `JsonStringEnumConverter` replaces that converter | Send the authored value (or the C# name); remove the global converter to use the contract's rules. See `docs/enums.md`. |
| Duplicate route at startup | Manual and generated mapping both register the operation | Remove the manual mapping. |
| Library endpoints return 404, or the log warns that `MapMinimalOpenApiEndpoints()` mapped no endpoints | The MinimalOpenAPI generator does not run in the host | Let the package flow to the host (no `PrivateAssets` on its analyzers), or call each document's `<SpecName>MinimalOpenApi.Register()` before `AddMinimalOpenApi()`. |

## Migrating existing code-first applications

Follow the [code-first migration playbook](../skills/minimalopenapi/references/migration.md) when replacing manual Minimal API or controller endpoints. Preserve established named schemas, deliberate transport-level reuse, and client-generator compatibility where relevant. Establish existing HTTP behavior as the compatibility baseline, create a per-endpoint migration report, and migrate one cohesive group at a time. Preserve route, serializer, middleware, authorization and error behavior; remove old mappings at cutover to avoid duplicates. The [MOA version migration guide](../skills/minimalopenapi/references/version-migration.md) addresses a different task: upgrading applications already using MOA.

When integrating into an established application:

1. Inspect existing route registration, DI, authorization, validation, and error-handling conventions.
2. Add new contract-first endpoints without rewriting unrelated endpoints.
3. Avoid registering the same route through multiple frameworks.
4. Place handler and endpoint configuration classes according to the project's existing structure.
5. Add focused build or integration tests for each generated operation.
6. Preserve the authored OpenAPI document in source control and review it as an API contract.
