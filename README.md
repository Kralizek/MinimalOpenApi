# MinimalOpenAPI

[![CI](https://github.com/Kralizek/MinimalOpenApi/actions/workflows/ci.yml/badge.svg)](https://github.com/Kralizek/MinimalOpenApi/actions/workflows/ci.yml)
[![GitHub Release](https://img.shields.io/github/v/release/Kralizek/MinimalOpenApi)](https://github.com/Kralizek/MinimalOpenApi/releases/latest)
[![Stable](https://img.shields.io/nuget/v/MinimalOpenAPI?label=stable)](https://www.nuget.org/packages/MinimalOpenAPI)
[![Latest](https://img.shields.io/nuget/vpre/MinimalOpenAPI?label=latest)](https://www.nuget.org/packages/MinimalOpenAPI)
[![Downloads](https://img.shields.io/nuget/dt/MinimalOpenAPI?label=downloads)](https://www.nuget.org/packages/MinimalOpenAPI)

MinimalOpenAPI is a **contract-first OpenAPI framework for ASP.NET Core Minimal APIs**.

You author an OpenAPI document first. At build time, MinimalOpenAPI reads the document and generates the C# contracts, handler base classes, dependency-injection registration, and endpoint mapping needed to implement the API.

The OpenAPI document remains the source of truth; application code supplies only the business logic.

## Requirements

- .NET 10 or .NET 11
- ASP.NET Core
- An OpenAPI 3.0 or 3.1 document in YAML or JSON

## Installation

```shell
dotnet add package MinimalOpenAPI --version 1.1.0
```

Or add the package and OpenAPI document directly to the project file:

```xml
<ItemGroup>
  <PackageReference Include="MinimalOpenAPI" Version="1.1.0" />
  <OpenApi Include="openapi.yaml" />
</ItemGroup>
```

`MinimalOpenAPI` is the only package consumers need. The parser and abstraction assemblies are bundled with the source generator and are not published as separate packages.

For a focused walkthrough from installation to the first generated endpoint, see [Getting started](docs/getting-started.md).

For new applications, verify the current stable NuGet version; 1.1.0 is illustrative, not a permanent pin. Preserve existing dependencies unless upgrading.

## Quick start

### 1. Define the contract

```yaml
openapi: "3.1.0"
info:
  title: Items API
  version: "1.0.0"
paths:
  /items/{id}:
    get:
      operationId: getItem
      parameters:
        - name: id
          in: path
          required: true
          schema:
            type: string
            format: uuid
      responses:
        "200":
          description: Item found
          content:
            application/json:
              schema:
                $ref: "#/components/schemas/Item"
        "404":
          description: Item not found
components:
  schemas:
    Item:
      type: object
      required: [id, name]
      properties:
        id:
          type: string
          format: uuid
        name:
          type: string
```

### 2. Register MinimalOpenAPI

```csharp
using MinimalOpenAPI;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddMinimalOpenApi();

var app = builder.Build();
app.MapMinimalOpenApiEndpoints();
app.Run();
```

### 3. Implement the generated handler base class

```csharp
public sealed class GetItemEndpoint(IItemRepository repository)
    : GetItemEndpointBase
{
    public override async Task<Results<Ok<Item>, NotFound>> HandleAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var item = await repository.FindAsync(id, cancellationToken);
        return item is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(item);
    }
}
```

No manual route registration or handler registration is required.

### 4. Unit-test the handler

A handler is an ordinary class: a test project references the application, constructs the handler with its
dependencies, calls `HandleAsync` and inspects the typed result, without an HTTP host.

```csharp
var handler = new GetItemEndpoint(new InMemoryItemRepository());

var result = await handler.HandleAsync(Guid.NewGuid(), CancellationToken.None);

Assert.That(result.Result, Is.TypeOf<NotFound>());
```

See [Unit-testing handlers](docs/testing-handlers.md) for request and parameter records, multipart files,
unions, problem wrappers and test doubles.

## What gets generated

For each OpenAPI document, the incremental source generator emits:

- contract records and enums;
- request- and response-specific contract variants when required;
- one `<OperationId>EndpointBase` handler base class per operation;
- typed `HandleAsync` signatures and result unions;
- dependency-injection registration;
- endpoint mapping and OpenAPI metadata;
- an optional abstract `<OperationId>EndpointConfigurationBase` hook for final application configuration.

With multiple documents, generated code is isolated under a document-specific namespace:

```text
{RootNamespace}.{SpecName}.Contracts
{RootNamespace}.{SpecName}.Endpoints
```

Use the `Namespace` item metadata when two documents would otherwise resolve to the same spec name:

```xml
<ItemGroup>
  <OpenApi Include="orders.yaml" />
  <OpenApi Include="payments.yaml" Namespace="Payments" />
</ItemGroup>
```

## Contracts in class libraries

The OpenAPI document and its handlers can live in a class library that a separate host references:

```xml
<!-- Contracts.csproj -->
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <FrameworkReference Include="Microsoft.AspNetCore.App" />
    <PackageReference Include="MinimalOpenAPI" Version="..." />
    <OpenApi Include="openapi.yaml" Namespace="Petstore" />
  </ItemGroup>
</Project>
```

The host references the library and calls only `AddMinimalOpenApi()` and `MapMinimalOpenApiEndpoints()`. It does not need its own `MinimalOpenAPI` package reference, because the package flows from the library, and it may declare `<OpenApi>` documents of its own.

Each document generates a public entry point, `{RootNamespace}.{SpecName}.{SpecName}MinimalOpenApi`, and marks its assembly with it. When the generator runs in the host, it finds the entry points of every referenced library at build time and registers them before `Main` runs. Registration therefore never depends on a library type having been used first, and no assembly scanning happens at runtime.

If the generator cannot run in the host (for example when the package is referenced with `PrivateAssets="analyzers"`), call each document's entry point before `AddMinimalOpenApi()`:

```csharp
Contracts.Petstore.PetstoreMinimalOpenApi.Register();
builder.Services.AddMinimalOpenApi();
```

`MapMinimalOpenApiEndpoints()` logs a warning when no document is registered at all. See [`sample/ClassLibrary`](sample/ClassLibrary).

### Handlers in other projects

Handlers and endpoint configurations do not have to live where the document is declared. Any project that references the library may implement them: it only derives from the generated base class and needs no `<OpenApi>` item of its own.

```csharp
// In the host (or in a handlers library referenced by it)
public sealed class GetPetHandler : Contracts.Petstore.Endpoints.GetPetEndpointBase
{
    public override Task<Ok<Pet>> HandleAsync(long petId, CancellationToken cancellationToken) => ...;
}
```

The generator in that project registers the implementation in place of the library's default, which throws `NotImplementedException`. A library does not report MOA001 for handlers it leaves to others. The application reports MOA001 when no project implements one, and MOA002 / MOA003 when a handler or endpoint configuration is implemented in two projects. Test projects and other libraries stay silent.

### Splitting contracts and endpoints

The `Generate` metadata selects what an `<OpenApi>` item generates, so the same document can be shared by several projects:

| `Generate` | Generates |
|---|---|
| `Contracts` | The DTOs (`{RootNamespace}.{SpecName}.Contracts`), for example in a library shared with API clients. |
| `Endpoints` | Handler and endpoint configuration bases, endpoint mapping, DI registration, entry point and schema file. The DTOs come from the referenced project that generates `Contracts` for the same document. |
| `Contracts;Endpoints` (default) | Both. |

```xml
<!-- Shop.Contracts.csproj -->
<OpenApi Include="shop.yaml" Generate="Contracts" />

<!-- Shop.Api.csproj, which references Shop.Contracts -->
<OpenApi Include="../Shop.Contracts/shop.yaml" Generate="Endpoints" />
```

The handlers can then live in `Shop.Api` or in any project that references it, such as the host. The `Contracts` layer records a hash of the document and of `ReadWriteSchemaHandling`. A project that generates only `Endpoints` reports MOA020 when no referenced project generates its contracts, and MOA021 when they were generated from a different version of the document.

## Reusing existing CLR types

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

**The type owns its wire format.** MinimalOpenAPI does not check that it matches the schema and emits no schema-derived validation for it:

- **Route, query and header values** are bound by ASP.NET Core through the type's `TryParse` / `IParsable<T>`. Invalid values are rejected with 400 before the handler runs. A mapped enum is parsed by its case-sensitive member names, so if its wire values differ from its member names, map the parameter to a type with `TryParse` instead. (Generated enums read the document's values; see [Generated enums](docs/enums.md).)
- **JSON bodies** go through System.Text.Json: register a converter with `[JsonConverter]` on the type, or for the whole application with `builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(...))`. For enums, `[JsonStringEnumMemberName]` sets the wire values.

MOA023 reports invalid items, and MOA024 a `ClrType` that is not found, inaccessible, ambiguous or generic. See [`sample/TypeReuse`](sample/TypeReuse).

## OpenAPI item metadata

| Metadata | Purpose |
|---|---|
| `Namespace` | Overrides the generated document namespace segment. |
| `ReadWriteSchemaHandling` | Controls request/response contract splitting: `Ignore`, `Auto`, or `Split`. |
| `ExcludeStatusCodesFromHandlers` | Semicolon-separated HTTP status codes omitted from generated handler results; endpoint metadata and the authored contract are unchanged. Defaults to empty. |
| `PublishAs` | Exposes the authored document at an exact HTTP path through `MapOpenApiSchemas()`. |
| `DisplayName` | Optional display name returned by the schema descriptor. |
| `DisplayVersion` | Optional display version returned by the schema descriptor. |
| `Generate` | `Contracts`, `Endpoints`, or both separated by `;` (the default). See [Splitting contracts and endpoints](#splitting-contracts-and-endpoints). |

Example:

```xml
<OpenApi Include="openapi.yaml"
         Namespace="PublicApi"
         ReadWriteSchemaHandling="Auto"
         PublishAs="/openapi/schema.yaml"
         DisplayName="Public API"
         DisplayVersion="1.1.0" />
```

Handler response filtering models **response ownership**: the OpenAPI contract describes every response a caller can observe, while the generated handler signature should contain only responses the handler implementation is responsible for producing. `<OpenApi>` configures document-wide generation settings, `<MinimalOpenApiHandler>` configures per-operation handler ownership, and `EndpointConfigurationBase` customizes the mapped endpoint at runtime.

Use the OpenAPI `operationId` as the `<MinimalOpenApiHandler>` item identity (`Include`):

```xml
<ItemGroup>
  <OpenApi Include="openapi.yaml" ExcludeStatusCodesFromHandlers="401;403" />
  <MinimalOpenApiHandler Include="getOrder"
                         IncludeStatusCodes="403" ExcludeStatusCodes="409" />
</ItemGroup>
```

Because `MinimalOpenApiHandler` is an MSBuild item, normal semicolon item expansion can apply the same metadata to multiple operations:

```xml
<MinimalOpenApiHandler Include="createName;updateName;createAddress;updateAddress"
                       ExcludeStatusCodes="400" />
```

The `OpenApiFile`, `IncludeStatusCodes`, and `ExcludeStatusCodes` metadata are applied to each expanded operation item.

With multiple documents, select one using `OpenApiFile`, which matches the configured `<OpenApi Include="...">` path:

```xml
<ItemGroup>
  <OpenApi Include="contracts/orders/openapi.yaml" />
  <OpenApi Include="contracts/admin/openapi.yaml" />

  <MinimalOpenApiHandler Include="getOrder"
                         OpenApiFile="contracts/orders/openapi.yaml"
                         ExcludeStatusCodes="409" />
</ItemGroup>
```

`OpenApiFile` may be omitted when exactly one `<OpenApi>` item is configured; if supplied, it is validated even for a single document. With multiple documents it is required and must match the full configured item path (a basename alone does not match). `Include` must name an operation in the selected document. The operation must declare every status code named by `IncludeStatusCodes` and `ExcludeStatusCodes`. Global exclusions are applied first, then handler includes, then handler excludes (excludes win). Invalid document selectors, operation IDs and status codes produce `MOA015` errors. Filtering affects generated handler result types only; all declared responses remain in endpoint/OpenAPI metadata.

Handlers use a single typed result for one effective response type and a flat
ASP.NET Core `Results<>` union for two to six distinct types. Beyond six, the
generator nests framework `Results<>` unions in the tail: the outer union holds
the first five types and a sixth `Results<>` containing the rest, recursively.
Types follow the OpenAPI response declaration order, with duplicate result
types appearing only once at their first occurrence. Adding a seventh effective
type changes a flat six-type signature to a nested signature; implementations
must update their overrides. An outer alternative converts directly, while a
nested-tail alternative may need explicit conversion to the inner `Results<>`
before conversion to the outer union.

Handler response filtering can keep responses produced outside the handler
(such as authentication middleware responses) out of its union without changing
endpoint metadata. Do not filter responses actually produced by the handler
merely to reduce the union size.

## Supported features

| Area | Support |
|---|---|
| Documents | OpenAPI 3.0 and 3.1; YAML and JSON; multiple documents per project. |
| Object schemas | Component and inline object records, nested inline objects, and inline objects used as array items. |
| Composition | `allOf` object composition is flattened into one generated contract. A 3.0 `nullable: true` wrapper with only one `$ref` in `allOf` is a supported compatibility convention, not a general reinterpretation of `allOf`. That wrapper, or a 3.1 `anyOf` containing only one `$ref` and a `type: 'null'` branch, uses the referenced CLR type with nullability. `oneOf` is not treated as equivalent: an already nullable target could make null match both branches. |
| Schema unions | Supported `oneOf` and `anyOf` schemas generate native C# 15 unions for JSON payloads. |
| Enums | String enums generate C# enums whose wire format is the document's values, in JSON, unions and route, query, header and form inputs; C# names and case variants are also read. Pure `$ref` aliases use the referenced enum type. See [Generated enums](docs/enums.md). |
| Dictionaries | `additionalProperties` maps to `Dictionary<string, T>`. |
| Formats | Includes `uuid`, `date-time`, `date`, numeric formats, `email`, and `uri`. |
| Constraints | Data annotations for string, number, and array constraints, enforced by ASP.NET Core's `AddValidation()` (see [Validation](#validation)). |
| Directionality | `readOnly` and `writeOnly` properties can produce request/response-specific contract graphs. |
| Parameters | Typed path parameters with route constraints; query, header, scalar cookie, reusable component, and path-level parameters. Cookies use the authored cookie name, never a query fallback. |
| Defaults | Supported parameter defaults generate C# property initializers. Optional query, header and cookie parameters use a supported referenced default when omitted. Defaults must satisfy the generated scalar constraints; malformed supplied input is still rejected. |
| JSON bodies | Component and inline request/response schemas with typed handler signatures. |
| JSON responses | Body-bearing 200, 201, 202, 400, 404, 409, 422, and 500 responses use status-specific typed results; schema-less 500 uses `InternalServerError`. Combinations without a compatible typed payload result use `IResult` rather than an incorrect `Ok<T>`. |
| Problem details | `application/problem+json` responses generate status-specific typed wrappers. |
| File responses | Binary/file responses (`application/octet-stream`, `application/pdf`, `image/*`, `audio/*`, `video/*`, or a `string`/`binary` schema) generate status-specific file wrappers such as `OkFile`. |
| Multipart forms | Form-bound request records, `IFormFile`, multiple files, and nested object fields. |
| Endpoint policies | Per-operation endpoint configurations for authorization, rate limiting, antiforgery, request limits, and other metadata. |
| Schema publishing | Authored documents are copied to build/publish output and can be served at explicit paths. |
| Schema names | OpenAPI schema keys are normalized deterministically into valid C# identifiers; collisions produce diagnostics. |
| Type reuse | Named component schemas can be mapped to existing CLR types with `<MinimalOpenApiType>`. |

## Generated enums

A string enum generates a C# enum whose wire format is the OpenAPI document's. For `ShipmentState: { type: string, enum: [in-transit, delivered] }`, `ShipmentState.InTransit` is written as `"in-transit"` in every JSON location, and `in-transit`, `InTransit`, `IN-TRANSIT` and ` in-transit ` are read in JSON bodies, schema unions and route, query, header, cookie and form inputs. An exact authored value always wins; ambiguous spellings, numbers that are not authored values and flag combinations are rejected, and writing a value that is not a member fails. Member names and values are unchanged.

> **Changed in this release.** Earlier versions wrote C# member names (`"InTransit"`), read integers as ordinals and read route, query and header values by exact C# name only. Handlers compile unchanged, but clients may observe the new wire format, and endpoint filters of operations with enum inputs see binding types (use `context.GetHandlerArgument<T>(index)`). See [Generated enums](docs/enums.md) for the rules, application JSON converters and migration.

## Schema unions

Both `oneOf` and `anyOf` can generate the same native C# union. This component generates `public union Value(int, bool);`:

```yaml
components:
  schemas:
    Value:
      oneOf:
        - type: integer
          format: int32
        - type: boolean
```

Unions can also be inline in JSON request and response schemas, object properties, and array items. The generated handler can use a schema union as a typed result payload, such as `Results<Ok<Value>, NoContent>`; the outer `Results<>` still represents HTTP statuses.

Use the .NET 11 SDK and C# 15 (`<LangVersion>15.0</LangVersion>` if not already selected). On `net11.0`, use the framework's System.Text.Json 11. On `net10.0`, add an explicit `System.Text.Json` 11 package reference to the application; MinimalOpenAPI supplies the compiler marker types for unions. If the union API is missing, MOA026 points to the OpenAPI file. Applications without schema unions don't need this additional reference.

On `net10.0`, PolySharp sees MinimalOpenAPI's union markers with the default two-phase generation. With single-phase generation, both generators can emit `IUnion` and `UnionAttribute`, causing duplicate-type errors. If PolySharp (1.17.1 or later, with both markers enabled) supplies them, set `<MinimalOpenApiEmitUnionPolyfills>false</MinimalOpenApiEmitUnionPolyfills>` in that project. Leave the default unchanged unless another source supplies both markers. This setting does not disable other PolySharp features or change generated union declarations.

For split `Contracts` and `Endpoints` projects, set the opt-out in the project that generates the union, not in the project that only consumes it. MinimalOpenAPI does not infer marker availability from a PolySharp package reference: PolySharp's settings and the compilation's existing types determine which markers it emits.

Use a generated union through its own type: convert from a case (`Pet pet = new Dog { ... };`), read `Value`, and pattern-match on the cases (`pet switch { Dog d => ..., Cat c => ... }`). That code is the same on `net10.0` and `net11.0`. Don't depend on `System.Runtime.CompilerServices.IUnion`:

- On `net11.0`, generated unions implement the framework's public `IUnion`.
- On `net10.0`, the framework has no `IUnion`. Each assembly that generates unions declares its own **internal** copy, so other assemblies can't use generated unions as `IUnion`. A single public copy would conflict with any other library that publishes one.
- A library built only for `net10.0` keeps its internal copy when a `net11.0` application uses it: its unions don't implement the framework `IUnion` there, although they still serialize, deserialize and pattern-match normally. Multi-target the library (`net10.0;net11.0`) if its `net11.0` consumers need the framework interface.

- Use scalar alternatives with distinct JSON token types, or object alternatives with distinct required properties. Object alternatives can be inline or local component references. Under ASP.NET Core's web JSON defaults, strings and numbers cannot share a union because quoted numbers may be accepted as numbers.
- Scalar and object alternatives can be mixed, for example an id or the expanded object (`string | Pet`): JSON objects select an object case and other tokens the scalar case of their type. Several object cases still need distinct required properties.
- A string enum component (declaring `type: string`) can be an alternative next to boolean or object cases, for example `PetStatus | Dog | Cat`. An enum cannot share a union with string, number or other enum alternatives. Reference the enum as a component; inline enum alternatives, and enums without `type: string`, are not supported. A generated enum alternative reads the same spellings as the enum elsewhere (`on-hold`, `OnHold`) and writes its schema value (`on-hold`); see [Generated enums](docs/enums.md#schema-unions).
- For objects that cannot be distinguished structurally, use an authored string discriminator with explicit mappings for every referenced object case. The property must survive directionality filtering. Missing, unknown, or duplicate discriminator properties and payloads that cannot be classified are rejected during JSON binding (HTTP 400 with default Minimal API error handling). A discriminator declared as a generated enum property also accepts the enum's other spellings, after the exact mapping values.
- An object alternative mapped to an existing CLR type with `<MinimalOpenApiType>` becomes that type in the union; it is still classified by the wire shape its schema declares. An enum alternative can be mapped to an existing enum that declares `[JsonConverter(typeof(JsonStringEnumConverter))]` (or a converter deriving from it) whose names match the schema's values; a converter registered only in the JSON options cannot be seen at build time. A union component that is itself mapped generates no union and needs no System.Text.Json 11 reference.
- MOA025 reports unsupported shapes, including unions in parameters or multipart bodies, an enum next to string, number or other enum alternatives, mapped scalar alternatives, mapped enums without a string enum converter, a discriminator combined with scalar alternatives, nullable union schemas/cases, a union used directly as another union's case, and conflicting composition. See the [schema roadmap](docs/schema-feature-roadmap.md) for boundaries.

Classification selects a CLR case; it is **not JSON Schema validation** and does not enforce `oneOf` exclusivity or `anyOf` match counts. The authored document and JSON wire shape are unchanged. Two-phase generation supplies JSON metadata for generated unions; a single-phase build needs reflection-based metadata for generated types. Trimming and Native AOT are not supported.

## `readOnly` and `writeOnly`

The default mode is `Auto`:

```xml
<OpenApi Include="openapi.yaml"
         ReadWriteSchemaHandling="Auto" />
```

- `Ignore` keeps one neutral contract shape.
- `Auto` creates request or response variants only when the reachable schema graph differs.
- `Split` always creates request and response graphs from operation body roots.

For example, a schema with a `readOnly` identifier and a `writeOnly` password can produce `AccountRequest` and `AccountResponse` contracts while retaining a neutral `Account` contract.

## File uploads

A `multipart/form-data` request body generates a form-bound nested `Request` record. Binary string fields map to `IFormFile`; arrays of binary strings map to `IReadOnlyList<IFormFile>`.

```yaml
requestBody:
  required: true
  content:
    multipart/form-data:
      schema:
        type: object
        required: [file]
        properties:
          file:
            type: string
            format: binary
          description:
            type: string
```

Nested object fields use ASP.NET Core dotted form keys such as `metadata.title`. Fields are bound by their authored names, including names that are not C# identifiers (`display-name`). C# property spellings such as `DisplayName` are no longer aliases for a different authored name.

The form is bound field by field by ASP.NET Core form binding (also by the Request Delegate Generator) and the handler receives the reconstructed `Request` record. The schema's `required` list is enforced before the handler runs. A form that omits a required field or file is rejected with `400 Bad Request` and validation problem details that list the missing fields by their authored names, and the handler always receives a non-null `Request`. Required fields of an optional nested object are checked only when the form contains that object. Malformed values (`count=abc`), empty values of fields that are not strings, files or enums with an empty member (`count=`), and repeated values of single-valued fields that are not strings are rejected with `400 Bad Request` as well. Repeated values of a string field are joined with commas (`title=a&title=b` binds `"a,b"`), as ASP.NET Core binds them for a handwritten `[FromForm] string` parameter. The `400` is produced outside the handler, so it is not part of the handler's result type.

Endpoint filters of multipart operations see a binding model in place of the `Request` record; read it with `context.GetHandlerArgument<T>(index)` (namespace `MinimalOpenAPI`).

Antiforgery, request-size limits, file validation, and storage policies remain application responsibilities. Configure them through normal ASP.NET Core services, middleware, and the generated endpoint configuration. A request that fails antiforgery validation is rejected with `400 Bad Request`, with or without the Request Delegate Generator.

Compatible objects and collections mapped through `<MinimalOpenApiType>` bind using the authored multipart field names. MinimalOpenAPI constructs the mapped values through accessible constructors and assignable members, including nested mapped values. Optional settable members retain their initializers when omitted. A present mapped object must contain its required wire fields. The handler still receives the mapped CLR type; framework validation, when active, validates that type's own attributes.

Unmapped array-of-object and dictionary form fields still report `MOA011`. If a mapped shape cannot be constructed field by field, the operation keeps ASP.NET Core's complex form mapper. This fallback uses CLR member names, not property-level `FromForm(Name)`, and a required mapped field is present only when at least one member binds. It retains framework validation in two-phase builds, even with RDG enabled; the fallback itself still binds at runtime.

## Publishing authored schemas

Every `<OpenApi />` document is copied to build and publish output under a collision-safe internal path:

```text
openapi/schemas/<SchemaId>/<filename>
```

Documents are exposed over HTTP only when `PublishAs` is configured:

```csharp
app.MapMinimalOpenApiEndpoints();
var schemas = app.MapOpenApiSchemas();
```

Documents declared in a referenced class library are copied to the host's build and publish output too, so `MapOpenApiSchemas()` in the host serves them at their `PublishAs` path without extra `Content` items.

`MapOpenApiSchemas()` returns descriptors containing `PublicPath`, `Name`, `Version`, `FullName`, and `Endpoint`. These descriptors can be used to configure Swagger UI, Scalar, or another OpenAPI viewer without generating a second document at runtime.

## Inspecting generated source

Enable standard Roslyn generated-file emission:

```xml
<PropertyGroup>
  <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
  <CompilerGeneratedFilesOutputPath>Generated</CompilerGeneratedFilesOutputPath>
</PropertyGroup>

<ItemGroup>
  <Compile Remove="Generated/**/*.cs" />
</ItemGroup>
```

MinimalOpenAPI organizes emitted files beneath `MinimalOpenApi/{SpecName}/`, split into contracts, operations, and infrastructure.

## Validation

MinimalOpenAPI translates the contract's `minLength`, `maxLength`, `pattern`, `minimum`, `maximum`, `minItems`, `maxItems` and the `email` and `uri` formats into data annotations. With [two-phase generation](#compiler-support-and-other-source-generators), ASP.NET Core can enforce them, with or without the Request Delegate Generator.

On **.NET 10**, call `builder.Services.AddValidation()` once in each project that maps endpoints needing validation. A class library can expose an extension method containing its own call, and the host must invoke that method. A host's own call does not validate endpoints mapped by its libraries. Multiple call sites in one .NET 10 project cause the framework's validation generator to fail.

On **.NET 11**, each project that generates endpoints registers validation through `AddMinimalOpenApi()` automatically. This also covers handwritten endpoints mapped in that project. Explicit `AddValidation()` calls can coexist. Previously accepted invalid requests can now return HTTP 400. To opt out of generated registration in one project:

```xml
<MinimalOpenApiValidationRegistration>false</MinimalOpenApiValidationRegistration>
```

This does not remove validation attributes, suppress explicit `AddValidation()` calls, or affect other assemblies' registrations. Contracts-only projects do not register automatically.

When validation is enabled, ASP.NET Core answers violations with a validation problem (400) before the handler runs. This covers JSON request bodies, query, header and scalar cookie parameters, and multipart fields, including nested fields, arrays and file lists. Missing required multipart fields and malformed values are rejected by binding even without framework validation. A multipart request that is both incomplete and invalid may report the framework validation problem before the required-field check.

Omitted optional multipart and query/header arrays do not violate `minItems`. Handlers retain the same bound values (including an empty file list when no files were posted).

JSON DTO properties, multipart fields, and query, header and cookie parameters that reference scalar or collection components inherit the component's supported constraints, including through aliases. Components mapped to existing CLR types use the domain type's own validation metadata.

**Filter ordering:** the required-field check is always an endpoint filter, added when the endpoint is mapped, so filters added to the route group (for example `app.MapMinimalOpenApiEndpoints().AddEndpointFilter(...)`) run before it, as for a handwritten endpoint with its own filter: such a filter returning 401/403 takes precedence over missing fields. Filters added in an operation's `Configure` are added after the check and run after it. ASP.NET Core inserts its validation filter ahead of all endpoint filters, so with `AddValidation()` an invalid request is answered with a validation 400 before your filters run, exactly as for handwritten endpoints. Use ASP.NET Core authentication/authorization middleware for access control; middleware, antiforgery enforcement and parameter binding run before all of these.

Limitations:

- Single-phase generation (older compilers, or `MinimalOpenApiPreCompilation=false`): generated endpoints are not validated.
- Path parameter value constraints such as `minLength` and `minimum` are not translated. Existing route type constraints and route selection are unchanged.
- Framework validation error keys use C# property paths (for example `Name`, or `Details_Name` for the multipart field `details.name`). MinimalOpenAPI does not rewrite them; authored error paths are tracked in [#172](https://github.com/Kralizek/MinimalOpenApi/issues/172). The separate multipart required-field check uses authored wire names.
- Only the keywords above are translated: `exclusiveMinimum`, `exclusiveMaximum`, `multipleOf`, `uniqueItems`, scalar array-item constraints and dictionary key/value constraints are not translated. For header arrays, ASP.NET Core's comma splitting can discard empty elements before validation; MinimalOpenAPI preserves that binding convention. MinimalOpenAPI is not a JSON Schema validator.
- `pattern` matches anywhere in the value, as in OpenAPI (anchor it with `^` and `$` to match the whole value). Integer `minimum` and `maximum` are exact, including `int64` values beyond 2^53. Fractional integer bounds are rounded inward; if no value of the CLR type satisfies both bounds, validation rejects every supplied value. Generated validation uses `Int64RangeAttribute` for `int64` bounds and empty integer ranges, `StringLengthAttribute` for string lengths, and `CollectionLengthAttribute` for item counts. HTTP validation messages for these constraints may differ from earlier versions.
- Length and pattern constraints of `uuid`, `date`, `date-time` and enum strings are not enforced: these bind `Guid`, date and enum types, not the submitted text.

To implement validation, generated endpoints bind through binding models in `{Namespace}.Endpoints.MinimalOpenApiEndpointBindings`. They are public, so the validation generator sees them on every SDK, but hidden from IntelliSense and not meant to be used directly; handlers receive the generated `Parameters` and `Request` records as before.

## Compiler support and other source generators

On a compiler with Roslyn's pre-compilation source output (Roslyn 5.9 or later: the .NET SDK 10.0.400 or later, or the .NET 11 SDK), MinimalOpenAPI generates in two phases:

- **Before compilation**, everything that depends only on the contract: DTOs, generated enums and unions, handler and endpoint configuration base classes, and endpoint mapping. Other source generators see these types and calls, as if you had written them: the ASP.NET Core Request Delegate Generator (`EnableRequestDelegateGenerator`, on by default with `PublishAot`) intercepts the generated `Map*` calls, and the System.Text.Json source generator can see generated contracts.
- **During compilation**, everything that depends on your code: handler discovery, DI registration, the document entry point and every `MOA` diagnostic.

With two-phase generation, every project that generates a document's endpoints also gets a generated, internal `JsonSerializerContext` (`{SpecName}MinimalOpenApiJsonContext_{hash}`) of the document's JSON request and response payloads, including inline, problem, union and mapped types and the types they reach. The generated registration adds it to the HTTP JSON options, so JIT applications use source-generated metadata with no JSON type list to maintain. It works with reflection-based serialization disabled (`JsonSerializerIsReflectionEnabledByDefault=false`).

The registration runs before your own `ConfigureHttpJsonOptions` calls, wherever they are made:

- Contexts you insert at the start of `TypeInfoResolverChain` keep precedence.
- Resolver modifiers you wrap around `TypeInfoResolver` (`options.SerializerOptions.TypeInfoResolver = options.SerializerOptions.TypeInfoResolver!.WithAddedModifier(...)`) apply to generated payloads, configured before or after `AddMinimalOpenApi()`.
- Converters, naming policies and the other settings of the options apply to the generated metadata.
- Prefer **additive configuration**: insert your contexts into the existing chain or wrap the existing resolver with modifiers. These patterns work before or after `AddMinimalOpenApi()`.
- If you **replace** the resolver during ordinary `ConfigureHttpJsonOptions` configuration (`options.SerializerOptions.TypeInfoResolver = MyContext.Default`), MOA's post-configuration appends its generated contexts after yours. A modifier on the replacement resolver does not reach the appended contexts.

**Configuration boundary:** replacing `TypeInfoResolver` or clearing `TypeInfoResolverChain` discards existing metadata. In particular, a later `PostConfigure<Microsoft.AspNetCore.Http.Json.JsonOptions>(...)` callback can remove MOA's contexts after MOA's own post-configuration has run. MOA does not force its registration to run last. If you replace or clear the resolver chain, you are responsible for preserving the required metadata or supplying equivalent metadata for all payloads. Missing metadata may cause serialization failures (including HTTP 500 responses) when reflection-based serialization is disabled. Prefer extending the existing resolver even in post-configuration.

Older compilers (earlier SDKs, or an IDE that bundles an older compiler than your SDK) generate everything during compilation, as before, without JSON contexts. Your handlers, the generated types and their public API are the same either way.

Pre-compilation source output is an **experimental Roslyn API** ([dotnet/roslyn#83089](https://github.com/dotnet/roslyn/issues/83089)). MinimalOpenAPI detects it in the compiler that runs the generator and falls back to the single-phase generation when it is missing or changed. To opt out:

```xml
<PropertyGroup>
  <MinimalOpenApiPreCompilation>false</MinimalOpenApiPreCompilation>
</PropertyGroup>
```

A project that sets `PublishAot` or `EnableRequestDelegateGenerator` but generates in a single phase gets warning `MOA027`. Not reported in IDE design-time builds.

Two-phase generation is a prerequisite for Native AOT, not Native AOT support. Trimming and Native AOT are not supported yet; [#128](https://github.com/Kralizek/MinimalOpenApi/issues/128) tracks the remaining work. Two differences from single-phase generation:

- With the Request Delegate Generator enabled (also implied by `PublishAot`), it now builds the generated endpoints, including multipart operations, and it reports its own diagnostics for any it cannot build. With `TreatWarningsAsErrors`, such a build fails.
- ASP.NET Core's validation source generator can see generated endpoints and enforce generated data annotations. Registration is explicit per assembly on .NET 10 and automatic by default on .NET 11. See [Validation](#validation).
- A `<MinimalOpenApiType>` whose `ClrType` cannot be resolved still reports `MOA024`, but because the contract was generated before compilation the build also reports compiler errors for the missing type.

## Samples

| Sample | Demonstrates |
|---|---|
| [`BasicTodo`](sample/BasicTodo) | Minimal contract-first API. |
| [`Parameters`](sample/Parameters) | Path, query, header, cookie, reusable, and path-level parameters. |
| [`SchemaShapes`](sample/SchemaShapes) | Enums, `allOf`, dictionaries, validation metadata, and read/write splitting. |
| [`ResponseResults`](sample/ResponseResults) | Typed results and problem-details wrappers. |
| [`SchemaPublishing`](sample/SchemaPublishing) | `PublishAs`, `MapOpenApiSchemas()`, and Swagger UI integration. |
| [`GeneratedFiles`](sample/GeneratedFiles) | Inspecting compiler-generated files. |
| [`MultipartNested`](sample/MultipartNested) | File uploads and nested form objects. |
| [`TypeReuse`](sample/TypeReuse) | Strongly typed identifiers and existing contracts reused with `<MinimalOpenApiType>`, with their JSON converters. |
| [`ClassLibrary`](sample/ClassLibrary) | Contracts and handlers in class libraries consumed by a separate host. |
| [`UnionsAndEnums`](sample/UnionsAndEnums) | Native schema unions and generated enums in handler signatures, with handlers that are unit-tested directly. |
| [`SmokeTest`](sample/SmokeTest) | Clean downstream consumption of the packed NuGet artifact. |
| [`ClassLibrarySmokeTest`](sample/ClassLibrarySmokeTest) | The class-library layout consuming the packed NuGet artifact, published and run in CI. |

The repository also includes a BenchmarkDotNet comparison under [`benchmarks/`](benchmarks/).

## Limitations and non-goals

- MinimalOpenAPI does not generate an OpenAPI document from C# at runtime.
- Schema unions are limited to supported JSON shapes and are not a JSON Schema validator.
- Generated data annotations are enforced by ASP.NET Core only with two-phase generation and a validation registration in the assembly that maps the endpoint (see [Validation](#validation)).
- Cookie parameters are surfaced in the generated parameter model but require application-specific binding or access through `HttpContext`.
- OpenAPI 2.0 documents are not supported.

See [`docs/schema-feature-roadmap.md`](docs/schema-feature-roadmap.md) for the detailed support matrix and post-1.0 roadmap.

## Diagnostics

The generator reports stable diagnostics for missing implementations, duplicate handlers or configurations, parser failures, unsupported configuration, unresolved references, unsupported multipart shapes, generated-name collisions, invalid handler-response configuration, duplicate operation IDs, unsupported schema references, responses whose media types are all unsupported, unresolved response references, contracts that are missing or out of date in projects that generate only endpoints, invalid `MinimalOpenApiType` mappings, unsupported schema unions, missing JSON union support, builds whose generated code other source generators cannot see, and invalid or unsupported referenced parameter defaults.

See [`docs/architecture.md`](docs/architecture.md) for the complete diagnostic table and internal design.

## Versioning and releases

MinimalOpenAPI follows [Semantic Versioning](https://semver.org/). Starting with `1.0.0`, breaking public API or generated-code changes require a major version.

Versions are derived from Git tags through MinVer. Release instructions are documented in [`docs/releasing.md`](docs/releasing.md), and notable changes are recorded in [`CHANGELOG.md`](CHANGELOG.md).

## Contributing

Contributions are welcome. Read [`CONTRIBUTING.md`](CONTRIBUTING.md) before opening a pull request. Changes to generated behavior should include tests and corresponding documentation.

Coding agents working inside this repository should also read [`AGENTS.md`](AGENTS.md). Agents consuming MinimalOpenAPI in another project—including migrating an existing code-first API—should use the [portable consumer skill](skills/minimalopenapi/SKILL.md), its [agent evaluation scenario](skills/minimalopenapi/evals/consumer-scenario.md), or the [consumer guide](docs/consumer-agents.md).
