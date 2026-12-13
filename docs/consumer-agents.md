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

Reference only the `MinimalOpenAPI` package. This guide describes version 1.2. For new projects, use the current stable version listed on [NuGet](https://www.nuget.org/packages/MinimalOpenAPI) (1.2.0 or later for every feature described here). Never pick a prerelease (`-rc`, `-preview`) unless the user asks for it. For existing applications, keep the installed version unless you are upgrading; see the [MOA version migration guide](../skills/minimalopenapi/references/version-migration.md).

```xml
<PackageReference Include="MinimalOpenAPI" Version="1.2.0" />
```

The package contains both the source generator and the required ASP.NET Core runtime services. `MinimalOpenAPI.Abstractions`, `MinimalOpenAPI.Parser.Yaml`, and `MinimalOpenAPI.Parser.Json` are bundled implementation assemblies, not separately published consumer packages.

## Requirements

- `net10.0` or `net11.0` ASP.NET Core projects (a web SDK project, or a class library with `<FrameworkReference Include="Microsoft.AspNetCore.App" />`).
- OpenAPI 3.0 or 3.1 in YAML or JSON.
- A .NET SDK 10.0.400 or later, or the .NET 11 SDK, for **two-phase generation**. Older compilers (including an IDE that bundles an older compiler) fall back to single-phase generation, which compiles the same handlers. However, it loses framework validation, the generated JSON contexts and Request Delegate Generator interception. See [Compiler support](compiler-support.md).
- The .NET 11 SDK (C# 15) for native schema unions; on `net10.0` also reference System.Text.Json 11. See [Schema unions](unions.md).

Trimming and Native AOT are not supported in 1.2.

## Minimal integration

### 1. Add the package and document

```xml
<ItemGroup>
  <PackageReference Include="MinimalOpenAPI" Version="1.2.0" />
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
builder.Services.AddValidation();      // .NET 10: enforce the contract's constraints (see Validation below)

var app = builder.Build();
app.MapMinimalOpenApiEndpoints();
app.Run();
```

Call `AddMinimalOpenApi()` and `MapMinimalOpenApiEndpoints()` once per application.

### Validation

With two-phase generation, ASP.NET Core's validation enforces the contract's constraints (`required`, `minLength`, `maximum`, `pattern`, ...) on JSON bodies, query/header parameters and multipart fields, and answers 400 before the handler runs.

- **.NET 10:** call `builder.Services.AddValidation()` exactly once in each project that generates endpoints. For a class library, call it from a registration method in the library that the host invokes. MOA031 reports a missing call, and MOA032 several call sites in one project.
- **.NET 11:** `AddMinimalOpenApi()` registers each endpoint-generating project automatically. An explicit `AddValidation()` is harmless.
- **Opt-out:** a project that validates with its own stack sets `<MinimalOpenApiValidationRegistration>false</MinimalOpenApiValidationRegistration>`. This disables the automatic .NET 11 registration and MOA031/MOA033; it does not remove explicit `AddValidation()` calls.
- Single-phase generation does not validate generated endpoints (MOA033). Framework error keys use CLR names (`Details_Name` for `details.name`).
- Do **not** add a hand-written validation layer for constraints the contract declares.

See [Validation](validation.md).

### Inspect the generated code

Build, then read the generated signatures instead of guessing them. To write the generated files to disk:

```xml
<PropertyGroup>
  <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
  <CompilerGeneratedFilesOutputPath>Generated</CompilerGeneratedFilesOutputPath>
</PropertyGroup>
<ItemGroup>
  <Compile Remove="Generated/**/*.cs" />
</ItemGroup>
```

MinimalOpenAPI's files are under `Generated/MinimalOpenAPI/.../MinimalOpenApi/{SpecName}/` (`Operations/` holds the handler bases, `Infrastructure/` the contracts, mapping, registration and JSON context). Never edit them.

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

### Authenticated user and other request services

Handlers are scoped services resolved per request and receive dependencies through their constructors. MinimalOpenAPI
adds no request-context abstraction and no handler argument for the caller. To access the authenticated principal:

```csharp
builder.Services.AddHttpContextAccessor();

public sealed class GetMeHandler(IHttpContextAccessor accessor) : GetMeEndpointBase
{
    public override Task<Ok<UserInfo>> HandleAsync(CancellationToken cancellationToken)
    {
        var user = accessor.HttpContext!.User;    // read during HandleAsync, never in the constructor
        ...
    }
}
```

- Prefer an application-owned service (`ICurrentUser`) built on `IHttpContextAccessor` when several handlers need the
  caller; it keeps HTTP out of the handlers and is replaced by a fake in tests.
- `HttpContext` is `null` outside a request; an anonymous caller has an unauthenticated `User`, not `null`.
- Take identity only from the authenticated principal, never from operation parameters or body fields.
- Authentication and authorization are ASP.NET Core middleware. The document's `security` section does not configure
  or enforce them; use `RequireAuthorization()` on the group returned by `MapMinimalOpenApiEndpoints()` or in an
  endpoint configuration.
- In handler unit tests, set `new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = principal } }`.

See the [`AuthenticatedUser` sample](../sample/AuthenticatedUser) and
[Unit-testing handlers](testing-handlers.md#handlers-that-use-the-authenticated-user).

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

A library that maps validated endpoints must target every framework its hosts run on. A `net10.0`-only library calling `AddValidation()` makes every request of a `net11.0` host return 500 (a `TypeLoadException` at routing startup, with no build warning). Multi-target it with `<TargetFrameworks>net10.0;net11.0</TargetFrameworks>`, optionally wrapping its `AddValidation()` call in `#if NET10_0`. Do not run .NET 10 builds that use validation on .NET 11 through roll-forward. See [.NET 10 builds on the .NET 11 runtime](validation.md#net-10-builds-on-the-net-11-runtime).

## Reusing existing CLR types

Map a named component schema to an existing type with `<MinimalOpenApiType Include="SchemaName" ClrType="Namespace.Type" />` (add `OpenApiFile` when several documents are configured). Use it for strongly typed identifiers (a string schema mapped to a domain type) and to reuse existing DTOs, enums and value objects instead of generated duplicates.

- The schema generates no type; every reference to it, including parameters, bodies, results, properties, array items and dictionary values, uses the mapped type. Do **not** write adapters between a generated type and the domain type for mapped schemas.
- The type owns its wire format. Make route, query and header values parseable with `TryParse` / `IParsable<T>`; ASP.NET Core rejects invalid values with 400 before the handler. A mapped enum parameter is parsed by case-sensitive member name, so use a `TryParse` type when the wire values differ (generated enums read their authored values). Give JSON-bound types a converter (`[JsonConverter]` or `ConfigureHttpJsonOptions`) that reads and writes the authored representation; `[JsonStringEnumMemberName]` for enum values.
- No schema-derived validation is emitted for mapped values. Requiredness and nullability still follow the usage site.
- Do not change the authored contract to match the CLR type; the contract stays authoritative and is published unchanged.
- With `Generate="Contracts"` / `"Endpoints"`, declare mappings only in the Contracts project.
- MOA023: fix the item (unknown schema or document, missing metadata, duplicate). MOA024: the `ClrType` is not found, inaccessible, ambiguous or generic.

### Problem Details

When a component schema describes standard RFC 9457 Problem Details, map it to ASP.NET Core's types instead of using a generated record. Map a validation problem schema with an `errors` map to `HttpValidationProblemDetails`:

```xml
<MinimalOpenApiType Include="ProblemDetails" ClrType="Microsoft.AspNetCore.Mvc.ProblemDetails" />
<MinimalOpenApiType Include="ValidationProblem" ClrType="Microsoft.AspNetCore.Http.HttpValidationProblemDetails" />
```

- Every `application/problem+json` result wrapper using the schema then carries the mapped type. This includes referenced and inline responses and `readOnly`/`writeOnly` variants; it requires 1.2.0 or later.
- When the application calls `builder.Services.AddProblemDetails()`, generated problem wrappers whose value is a `ProblemDetails` (or a subclass) are written through `IProblemDetailsService`, like ASP.NET Core's own `TypedResults.Problem`. This keeps the declared status and content type, applies `CustomizeProblemDetails` and adds the standard `type`, `title` and `traceId`.
- If no writer accepts the request (for example `Accept: text/plain`), the wrapper writes the payload itself. Without `AddProblemDetails()`, the payload is written unchanged.
- Generated records for custom problem schemas are never passed to the service and keep exactly their authored shape.
- Do not enrich `ProblemDetails` (trace ids, extensions) by hand in handlers; use `AddProblemDetails(options => options.CustomizeProblemDetails = ...)`.

See [Reusing existing CLR types](type-reuse.md#problem-details).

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

When exact generated source is needed, enable generated-file emission (see [Inspect the generated code](#inspect-the-generated-code)).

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

MinimalOpenAPI 1.2 supports:

- OpenAPI 3.0 and 3.1;
- YAML and JSON;
- multiple documents, and documents in class libraries (including split `Contracts` / `Endpoints` projects);
- nested inline objects and inline array item objects;
- enums, dictionaries, validation metadata, and `allOf`;
- `readOnly` and `writeOnly` splitting;
- reusable and path-level parameters, including path, query, header and cookie parameters;
- parameter defaults, including defaults on referenced enum schemas;
- nullable schema references (`nullable: true` / `type: [..., "null"]` next to or around a `$ref`);
- typed problem responses, ASP.NET Core `ProblemDetails` mappings and `IProblemDetailsService` integration;
- multipart files and nested form objects;
- schema publishing and viewer integration;
- deterministic component-name normalization;
- reuse of existing CLR types for named component schemas (`<MinimalOpenApiType>`);
- handler response ownership/filtering and nested result unions;
- native C# 15 unions for supported JSON `oneOf` and `anyOf` schemas;
- two-phase generation: framework validation, generated JSON serializer contexts (reflection-free JSON) and Request Delegate Generator compatibility.

Before adding manual models or endpoints, check the repository README, samples, and feature support matrix.

## Unsupported or partially supported OpenAPI constructs

The following are limitations of MinimalOpenAPI's generator, **not** invalid OpenAPI syntax. Do not silently delete semantics or substitute a different construct to make generation succeed.

- **`oneOf` and `anyOf`:** use native unions for supported JSON shapes on a package version that implements them. Use the .NET 11 SDK, C# 15, and System.Text.Json 11 (explicit package reference on `net10.0`). See [schema unions](unions.md) for case selection, diagnostics, and metadata limitations. Neither keyword is equivalent to `allOf`, and mapping to a CLR union does not validate JSON Schema match counts.
- **OpenAPI 2.0:** not supported; use OpenAPI 3.0 or 3.1.
- **Request media types:** JSON and multipart are supported; other media types are deferred. Multiple request media types are limited, with JSON preferred where JSON and multipart coexist.
- **Response media types:** non-JSON text and multiple response media types are not generated; a response whose media types are all unsupported reports MOA018.
- **Multipart form shapes:** unmapped arrays of objects and dictionaries are unsupported (MOA011), unlike JSON inline object arrays. Compatible mapped objects and collections bind by authored field name. Other mapped shapes keep ASP.NET Core's CLR-name form mapper and retain framework validation in two-phase builds, with or without RDG.
- **Parameter serialization:** `style` and `explode` configuration is not generated.
- **Response headers:** not generated as typed response contracts.
- **DTO property `default`:** not generated; supported operation parameter defaults are generated.
- **`deprecated` mapping:** generation of corresponding C# obsolete metadata is deferred.
- **`example` / `examples`:** retained in authored documentation but not emitted as generated C# metadata.

See the [feature support reference](../skills/minimalopenapi/references/feature-support.md) and the detailed [feature roadmap](schema-feature-roadmap.md).

## Other runtime limitations

- Framework validation needs two-phase generation and, on .NET 10, an `AddValidation()` call in each endpoint-owning project (see [Validation](#validation)). Path constraints are not validated. Framework error keys use CLR names; document limitations rather than adding a custom validation framework.
- Trimming and Native AOT are not supported yet.
- Cookie parameters must be scalars, generated string enums, or schemas mapped to a CLR type with `TryParse`; other cookie schemas report MOA035.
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
| `MOA027` | `PublishAot` or `EnableRequestDelegateGenerator` with single-phase generation | Build with the .NET SDK 10.0.400+ or the .NET 11 SDK, and don't set `MinimalOpenApiPreCompilation=false`. |
| `MOA031` | .NET 10 two-phase project maps validated endpoints without a local `AddValidation()` call | Call `builder.Services.AddValidation()` once in that project, or set `MinimalOpenApiValidationRegistration=false` if it validates otherwise. |
| `MOA032` | Several `AddValidation()` call sites in one project | Keep exactly one. |
| `MOA033` | `AddValidation()` is called but single-phase generation hides the endpoints from validation | Use a compiler with two-phase generation; see [Compiler support](compiler-support.md). |
| `MOA034` | A referenced parameter default violates its schema or cannot be represented | Fix the default or the schema in the contract. |
| `MOA035` | Unsupported cookie parameter schema | Use a scalar, a generated enum, or a mapped type with `TryParse`. |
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
