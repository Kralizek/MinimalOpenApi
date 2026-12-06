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

The host references the library, and to register its endpoints it calls only `AddMinimalOpenApi()` and `MapMinimalOpenApiEndpoints()`. Validation is per project: on .NET 11 the library registers validation of its endpoints itself, through `AddMinimalOpenApi()`; on .NET 10 the library's endpoints are validated only when the library exposes its own `AddValidation()` registration and the host calls it (see [Validation](#validation)). It does not need its own `MinimalOpenAPI` package reference, because the package flows from the library, and it may declare `<OpenApi>` documents of its own.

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
| Composition | `allOf` object composition is flattened into one generated contract. |
| Schema unions | Supported `oneOf` and `anyOf` schemas generate native C# 15 unions for JSON payloads. |
| Enums | String enums generate C# enums whose wire format is the document's values, in JSON, unions and route, query, header and form inputs; C# names and case variants are also read. See [Generated enums](docs/enums.md). |
| Dictionaries | `additionalProperties` maps to `Dictionary<string, T>`. |
| Formats | Includes `uuid`, `date-time`, `date`, numeric formats, `email`, and `uri`. |
| Constraints | Data annotations for string, number, and array constraints, enforced by ASP.NET Core's `AddValidation()` (see [Validation](#validation)). |
| Directionality | `readOnly` and `writeOnly` properties can produce request/response-specific contract graphs. |
| Parameters | Typed path parameters with route constraints; query, header, reusable component, and path-level parameters. |
| Defaults | Supported parameter defaults generate C# property initializers. |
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

Classification selects a CLR case; it is **not JSON Schema validation** and does not enforce `oneOf` exclusivity or `anyOf` match counts. The authored document and JSON wire shape are unchanged. With [two-phase generation](#compiler-support-and-other-source-generators), generated JSON contexts can see the union contracts. Older compilers require reflection-based metadata. Trimming and Native AOT certification for these contracts is not complete.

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

Unmapped array-of-object and dictionary form fields are not supported and produce diagnostic `MOA011`.

Form fields of components mapped to existing CLR types through `<MinimalOpenApiType>` are bound field by field as well, by their authored names, and the generated code constructs the mapped type. An object is created with its parameterless constructor, or with a constructor whose parameters match the schema's properties by name. Required and `init`-only members are set in the object initializer, and optional settable members only when the form contains them, so property initializers keep their values. A primitive collection (for example a `List<int>` subclass mapped to an array component) is created and filled with its `Add` method, or bound directly when the mapped type is an array. When the form contains a mapped object, the properties its schema requires are enforced like those of a generated record (`400 Bad Request` naming them by authored path, such as `contact.name`), and the object is not constructed without them, or with any value that check rejects (an empty value of a field that does not accept one, a repeated value of a single-valued field, or a nested mapped object that is present but incomplete, even an optional one), even when an application filter reads the handler argument first. Each mapped object is constructed at most once per request, and the consumer type's own validation attributes are validated by `AddValidation()` (error keys such as `Contact.Name`). These operations are intercepted by the Request Delegate Generator and run under Native AOT.

A mapped type that cannot be constructed conventionally (for example an immutable domain type with a private constructor) can create itself by implementing `IMinimalOpenApiFactory<TSelf, TInput>` (namespace `MinimalOpenAPI`, .NET 10 and later). For an object schema, `TInput` is a record that MinimalOpenAPI generates from the component schema, in the project that declares the mapping, only when the mapped type implements the interface: `{Schema}FactoryInput` in the document's `Contracts` namespace, with the schema's properties typed as the transport binds them (required ones `required`, absent optional ones, including file lists, `null`). For a primitive collection (an array component of scalars, enums or strings), `TInput` is the item array (for example `int[]`) or an interface it implements, such as `IReadOnlyList<int>`. Explicit interface implementations are supported. When a type implements the interface several times, the implementation with that input is used (a collection prefers the exact array type); if none or several match, the form falls back to the complex form mapper.

```csharp
public sealed class PassCard : IMinimalOpenApiFactory<PassCard, PassFactoryInput>
{
    private PassCard(string code, string holder) => (Code, Holder) = (code, holder);

    [StringLength(3)]
    public string Code { get; }
    public string Holder { get; }

    static PassCard IMinimalOpenApiFactory<PassCard, PassFactoryInput>.Create(PassFactoryInput input)
        => new(input.Code, input.Holder ?? "anonymous");
}
```

`Create` is called once per request and form path, only when the form contains the field and every property the schema requires, with no value the required-field check rejects (empty or repeated scalars, an incomplete nested mapped object); missing required properties are rejected with `400 Bad Request` before the handler (and before any application route-group filter reads the argument). `Create` converts values only: it does not report validation errors (the created value's validation attributes and `IValidatableObject` run under `AddValidation()`), and exceptions it throws propagate and are not translated into client errors. A generated input that would collide with a generated schema type is reported as `MOA014` and the form falls back to the complex form mapper, as it does when the type implements the interface with a different input type (including the input of another document, in another namespace). No input is generated for a schema with an inline `oneOf`/`anyOf` property, which the input could not declare; such a form falls back too.

The generated code inspects the mapped CLR type when the project compiles. When the type cannot be constructed from the schema, the whole form keeps the framework's reflection-based complex form binding, as in earlier versions. This happens when a constructor parameter or a required member has no form field, an optional field is `init`-only or a C# `required` member (assigning it would replace its initial value), a member has an incompatible type or is hidden by a member of another kind in a derived type (for example a `new` method of the same name), the only constructors take parameters by reference, or a collection has `required` members or no non-generic `Add(T)` taking its item by value. A mapped array of files is not constructed either. It also happens when the form contains an array of objects, a dictionary or an `allOf` composition, even if mapped. The complex binding uses CLR member names, does not honor property-level `FromForm(Name)`, and treats a required mapped field as present when at least one of its members binds. It is not Native AOT-compatible. When the Request Delegate Generator does not run (the default for JIT applications), such an operation is mapped with the other endpoints and `AddValidation()` validates it as before. When it runs (`PublishAot`, `PublishTrimmed` or `EnableRequestDelegateGenerator=true`, including a class library that sets it for a native host), the operation is mapped where neither the Request Delegate Generator (which cannot build it, `RDG003`) nor the validation generator sees it, so `AddValidation()` does not validate it. A project published with `PublishAot` or `PublishTrimmed` fails with error `MOA029` for each such operation, naming the reason, and a class library records it for the application that publishes it (`MOA028`). A JIT project in which the Request Delegate Generator runs (with two-phase generation) reports `MOA029` too, with a message saying that `AddValidation()` does not validate the operation; that warning is about the lost validation, not about Native AOT. Without the Request Delegate Generator nothing is reported, because the operation is validated. A comment in the generated `*.MappedForms.g.cs` file says how each form is bound.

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

MinimalOpenAPI does not validate requests itself. It translates the contract's `minLength`, `maxLength`, `pattern`, `minimum`, `maximum`, `minItems`, `maxItems` and the `email` and `uri` formats into data annotations, and ASP.NET Core's validation (`AddValidation()`) enforces them. How validation is registered depends on the target framework:

- **.NET 11 and later:** automatic. With [two-phase generation](#compiler-support-and-other-source-generators), every project that generates endpoints (an application, a full API library or a `Generate="Endpoints"` library) gets one generated, assembly-local `AddValidation()` call, which `AddMinimalOpenApi()` runs. You do not call `AddValidation()` for the generated endpoints; existing calls are harmless and can stay.

  To manage registration yourself, opt a project out of the generated call:

  ```xml
  <PropertyGroup>
    <MinimalOpenApiValidationRegistration>false</MinimalOpenApiValidationRegistration>
  </PropertyGroup>
  ```

  The property omits only the generated `AddValidation()` call of the project that sets it. Validation attributes are still generated, and the project's endpoints are validated once it calls `AddValidation()` itself (in a library, through an extension method the host calls, as on .NET 10). It is assembly-local: setting it in the host does not remove the registrations generated in referenced endpoint-generating libraries, which still validate their own endpoints when `AddMinimalOpenApi()` runs. To opt a library out, set the property in the library's project (a `Directory.Build.props` file covers several projects at once). The property changes nothing on .NET 10 or with single-phase generation, where no registration is generated.
- **.NET 10:** explicit. Call `AddValidation()` once in each project that maps endpoints:

  ```csharp
  builder.Services.AddValidation();
  ```

  MinimalOpenAPI does not generate the call on .NET 10, because a second call site in a project fails ASP.NET Core's validation generator there (`CS8785`). Warning `MOA031` reports a project whose generated endpoints have validated request inputs but no `AddValidation()` call site, and `MOA032` a project with several call sites. Both are suppressible; they detect call sites in the project's code and do not prove that the application runs them.

`MOA031`, `MOA032` and `MOA033` are warnings. With `TreatWarningsAsErrors` they fail the build: address them (add or remove the call site, or enable two-phase generation), or suppress them explicitly, for example with `<NoWarn>$(NoWarn);MOA031</NoWarn>` in the project that reports them.

> **Behavior change on .NET 11:** applications that did not call `AddValidation()` previously accepted requests violating the contract's constraints. On .NET 11 with two-phase generation, these requests are now answered with a validation problem (400) before the handler runs. The registration also covers handwritten endpoints mapped in the same project, as an explicit `AddValidation()` call would. To keep the previous behavior for a project, set `<MinimalOpenApiValidationRegistration>false</MinimalOpenApiValidationRegistration>` in that project and in each endpoint-generating library it references that should not validate (the setting is per project, see above). Native AOT support is unaffected.

Once registered, a request violating the constraints is answered with a validation problem (400) before the handler runs, with or without the Request Delegate Generator, and with Native AOT. This covers JSON request bodies, query and header parameters (also for operations with generated enum inputs), and multipart form fields, including nested fields, arrays and file lists. Without validation registered nothing is enforced. Missing required multipart fields, malformed values and invalid enum values are rejected whether validation is enabled or not. With validation, ASP.NET Core can report its errors before MinimalOpenAPI's required-field check, so a multipart request that is both incomplete and invalid may get the validation problem instead of the required-field one; either way it is rejected with a 400 validation problem and the handler does not run.

Omitted optional multipart arrays do not violate `minItems`: validation uses presence-aware properties rather than the empty arrays produced by framework binding. Handlers retain their existing values (including an empty file list when no files were posted).

String length constraints use `StringLength`; generated arrays and multipart file lists use the reflection-free `CollectionLengthAttribute` with direct count access. These replace reflection-annotated `MinLength`/`MaxLength` metadata without weakening constraints. Code inspecting validation attributes must account for the new attribute types; default validation message wording can change, while error keys remain CLR property names. Mapped values remain opaque and receive no additional inferred validation.

**Filter ordering:** the required-field check is always an endpoint filter, added when the endpoint is mapped, so filters added to the route group (for example `app.MapMinimalOpenApiEndpoints().AddEndpointFilter(...)`) run before it, as for a handwritten endpoint with its own filter: such a filter returning 401/403 takes precedence over missing fields. Filters added in an operation's `Configure` are added after the check and run after it. ASP.NET Core inserts its validation filter ahead of all endpoint filters, so with `AddValidation()` an invalid request is answered with a validation 400 before your filters run, exactly as for handwritten endpoints. Use ASP.NET Core authentication/authorization middleware for access control; middleware, antiforgery enforcement and parameter binding run before all of these.

Limitations:

- Single-phase generation (older compilers, or `MinimalOpenApiPreCompilation=false`): generated endpoints are not validated, and no registration is generated. A project that calls `AddValidation()` and generates endpoints with validated request inputs in a single phase gets warning `MOA033`.
- Validation is per project. ASP.NET Core's validation generator only describes endpoints mapped in the project that calls `AddValidation()`, so the host's call does not cover endpoints mapped in a referenced class library (handwritten ones included). On .NET 11 each endpoint-generating library registers its own (generated endpoints and the library's handwritten ones), unless that library sets `MinimalOpenApiValidationRegistration=false`. On .NET 10, a library that maps endpoints opts in with its own extension method calling `AddValidation()`, which the host calls next to its own (ASP.NET Core's documented [cross-assembly pattern](https://learn.microsoft.com/aspnet/core/fundamentals/validation#register-validation-across-assemblies)). The order does not matter, and this also works with Native AOT:

  ```csharp
  // In the class library
  public static class CatalogValidationExtensions
  {
      public static IServiceCollection AddCatalogValidation(this IServiceCollection services)
          => services.AddValidation();
  }

  // In the host
  builder.Services.AddValidation();         // the host's own endpoints
  builder.Services.AddCatalogValidation();  // the library's endpoints
  ```

  On .NET 10, keep one `AddValidation()` call site per project: a project with two call sites fails ASP.NET Core's validation generator (warning `CS8785`, reported in advance by `MOA032`), and that project's endpoints are silently not validated. A library without such a method is not validated on .NET 10. A library that is not an ASP.NET Core project needs the `Microsoft.Extensions.Validation` package for `AddValidation()`.
- Path parameters get no data annotations, so their constraints are not enforced.
- Error keys are C# property names (for example `Name`, or `Details_Name` for the multipart field `details.name`), not the authored names, as for handwritten endpoints.
- Only the keywords above are translated: `exclusiveMinimum`, `exclusiveMaximum`, `multipleOf`, `uniqueItems` and constraints on array items are not validated. MinimalOpenAPI is not a JSON Schema validator.
- `pattern` matches anywhere in the value, as in OpenAPI (anchor it with `^` and `$` to match the whole value). `integer` bounds are exact for both `int` and `int64`, including beyond 2^53 and near both `long` limits: `int64` uses generated `Int64RangeAttribute` metadata, which compares integers without reflection or floating-point conversion, and `int` keeps `Range(int, int)`. Fractional lower/upper bounds are rounded inward to the permitted integers (`minimum: 1.5` rejects `1`); a range containing no value of the property's CLR type rejects every supplied value, not an absent optional value. Other numeric formats retain their existing range validation.
- Length and pattern constraints of `uuid`, `date`, `date-time` and enum strings are not enforced: these bind `Guid`, date and enum types, not the submitted text.
- A JSON or parameter property declared as a `$ref` to a constrained component (for example an array component with `maxItems`) does not take the component's constraints; multipart fields do.

To implement validation, generated endpoints bind through binding models in `{Namespace}.Endpoints.MinimalOpenApiEndpointBindings`. They are public, so the validation generator sees them on every SDK, but hidden from IntelliSense and not meant to be used directly; handlers receive the generated `Parameters` and `Request` records as before.

## Compiler support and other source generators

On a compiler with Roslyn's pre-compilation source output (Roslyn 5.9 or later: the .NET SDK 10.0.400 or later, or the .NET 11 SDK), MinimalOpenAPI generates in two phases:

- **Before compilation**, everything that depends only on the contract: DTOs, generated enums and unions, handler and endpoint configuration base classes, and endpoint mapping. Other source generators see these types and calls, as if you had written them: the ASP.NET Core Request Delegate Generator (`EnableRequestDelegateGenerator`, on by default with `PublishAot`) intercepts the generated `Map*` calls, and the System.Text.Json source generator can see generated contracts.
- **During compilation**, everything that depends on your code: handler discovery, DI registration, the document entry point and every `MOA` diagnostic.

With two-phase generation, every project that generates a document's endpoints also gets a generated, internal `JsonSerializerContext` (`{SpecName}MinimalOpenApiJsonContext_{hash}`) of the document's JSON request and response payloads, including inline, problem, union and mapped types and the types they reach. The generated registration adds it to the HTTP JSON options, so the payloads use source-generated metadata on JIT as they would under Native AOT, with no JSON type list to maintain. It works with reflection-based serialization disabled (`JsonSerializerIsReflectionEnabledByDefault=false`).

Each context also includes framework validation problems, even for documents without multipart operations, so validation responses retain their `errors` dictionary with reflection disabled. Generated typed and untyped problem wrappers use the configured HTTP JSON metadata, including application resolver modifiers.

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

Native compatibility problems fail early. A project that publishes with `PublishAot` or `PublishTrimmed` but generates in a single phase gets error `MOA027`; a JIT project that sets `EnableRequestDelegateGenerator` to `true` and generates in a single phase gets warning `MOA027` (its endpoints still run, built with reflection). A project that publishes with `PublishAot` or `PublishTrimmed` but sets `EnableRequestDelegateGenerator` to `false` gets error `MOA030`. Ordinary JIT builds get none of these, and none is reported in IDE design-time builds.

MinimalOpenAPI never enables the Request Delegate Generator; it respects your settings and the SDK's defaults (the SDK enables it in a project that sets `PublishAot` or `PublishTrimmed`). The Request Delegate Generator only intercepts `Map*` calls compiled in the same project, and a host's `PublishAot` does not reach the libraries it references, so a class library that maps endpoints for a Native AOT host must opt in explicitly in its own project:

```xml
<PropertyGroup>
  <EnableRequestDelegateGenerator>true</EnableRequestDelegateGenerator>
</PropertyGroup>
```

This applies to full API libraries, to each of several libraries, and to a `Generate="Endpoints"` library over a Contracts library (the Contracts library needs nothing). `IsAotCompatible` does not enable it. Each library records in its assembly whether its endpoints were intercepted. A host that publishes with `PublishAot` or `PublishTrimmed` and references a library whose endpoints were not intercepted (no opt-in, or built in a single phase) fails with error `MOA028`, naming the document, the assembly, the reason and how to rebuild it; a library compiled by an earlier MinimalOpenAPI release records nothing, so it is reported too, with unknown compatibility. JIT hosts are not affected: without the opt-in, library endpoints are built at run time as before.

Two-phase generation is a prerequisite for Native AOT and trimming. With it, `<PublishAot>true</PublishAot>` (or `PublishTrimmed`) is the only MinimalOpenAPI-related configuration of a single application; a class library that maps endpoints for a native host also sets `<EnableRequestDelegateGenerator>true</EnableRequestDelegateGenerator>` in its own project. The packed package was published and exercised over HTTP, with ILLink and ILC warnings treated as errors, in exactly these combinations on linux-x64 ([#128](https://github.com/Kralizek/MinimalOpenApi/issues/128), [details](docs/native-aot-phase5.md#work-package-f-certification-matrix)):

| Publishing | SDK | Target | Layout |
|---|---|---|---|
| Native AOT (`PublishAot`) | .NET 11 SDK (11.0.100) | `net10.0`, `net11.0` | single application (all features, including unions) |
| Native AOT (`PublishAot`) | .NET SDK 10.0.404 | `net10.0` | single application (no unions: they need C# 15) |
| Native AOT (`PublishAot`) | .NET 11 SDK (11.0.100) | `net10.0`, `net11.0` | two full API class libraries with a thin host, a `Generate="Endpoints"` library over a Contracts library, and a host document |
| Trimmed CoreCLR (`PublishTrimmed`, self-contained) | .NET 11 SDK (11.0.100) | `net10.0`, `net11.0` | single application, with the framework startup workaround below |

Other combinations (for example trimmed class-library layouts, trimming on SDK 10.0.4xx, or Windows and macOS runtimes) are expected to behave the same but were not verified. SDKs before 10.0.400 (for example 10.0.100) generate in a single phase: JIT only, and publishing such an application natively fails with error `MOA027`, a host referencing such a library with error `MOA028`. **Not supported:** multipart forms that fall back to the framework's complex form mapper (`MOA029`), libraries whose endpoints were not intercepted (`MOA028`), single-phase generation (`MOA027`) and a native publish with the Request Delegate Generator turned off (`MOA030`). These are errors when publishing with Native AOT or trimming: fix the cause instead of suppressing them.

A framework trimming defect, unrelated to MinimalOpenAPI, can stop a `PublishTrimmed` (not Native AOT) application from starting with `TypeLoadException: Method 'GetEnumerator' in type 'X509Certificate2Collection' ... does not have an implementation`. A handwritten `WebApplication.CreateSlimBuilder` application without MinimalOpenAPI reproduces it with the 10.0.15 and 11.0.0 runtime packs; `WebApplication.CreateBuilder` and applications that call `AddAntiforgery()` start. If a trimmed `CreateSlimBuilder` application is affected, apply the [verified workaround](docs/native-aot-phase5.md#framework-reproduction-trimmed-startup) in the application. MinimalOpenAPI does not apply it: the trimmed certification fixture enables it in its own test code.

Two differences from single-phase generation:

- With the Request Delegate Generator enabled (also implied by `PublishAot`), it now builds the generated endpoints, including multipart operations, and it reports its own diagnostics for any it cannot build. With `TreatWarningsAsErrors`, such a build fails.
- ASP.NET Core's validation source generator now sees the generated endpoints and enforces the generated data annotations (for example `minLength`) on them, returning a validation problem (400) before the handler runs: on .NET 11 through the registration MinimalOpenAPI generates, on .NET 10 in a project that calls `builder.Services.AddValidation()`. This covers JSON bodies, parameters and multipart form fields. Single-phase generation does not, as before. See [Validation](#validation) for what is and is not validated.
- A `<MinimalOpenApiType>` whose `ClrType` cannot be resolved still reports `MOA024`, but because the contract was generated before compilation the build also reports compiler errors for the missing type.

The [phase 5 notes](docs/native-aot-phase5.md) record the certification matrix, the evidence and the remaining limitations. CI publishes the packed package natively and trimmed and checks every generated mapping's Request Delegate Generator interception, then runs the binaries over HTTP. The checks cover parameters, enums, JSON with application converters, contexts and modifiers, unions, `allOf`, `readOnly`/`writeOnly` projections in nested objects and dictionary values, dictionary requests and responses, typed problems, tail-nested `Results<…>` with a handler-returned file result, mapped types (including factories), nested multipart forms with files, antiforgery, filters, validation with and without an explicit `AddValidation()` call, and schema publishing.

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
- Generated data annotations are metadata; ASP.NET Core Minimal APIs do not automatically execute `DataAnnotations` validation. ASP.NET Core validation enforces them only with two-phase generation: automatically on .NET 11, and on .NET 10 only in projects that call `AddValidation()` themselves, including each class library that maps endpoints (see [Validation](#validation)).
- Cookie parameters are surfaced in the generated parameter model but require application-specific binding or access through `HttpContext`.
- OpenAPI 2.0 documents are not supported.

See [`docs/schema-feature-roadmap.md`](docs/schema-feature-roadmap.md) for the detailed support matrix and post-1.0 roadmap.

## Diagnostics

The generator reports stable `MOA001`–`MOA033` diagnostics for missing implementations, duplicate handlers or configurations, parser failures, unsupported configuration, unresolved references, unsupported multipart shapes, generated-name collisions, invalid handler-response configuration, duplicate operation IDs, unsupported schema references, responses whose media types are all unsupported, unresolved response references, contracts that are missing or out of date in projects that generate only endpoints, invalid `MinimalOpenApiType` mappings, unsupported schema unions, missing JSON union support, Native AOT builds whose generated code other source generators cannot see, Native AOT or trimmed hosts referencing library endpoints that were not intercepted, native publishing with the Request Delegate Generator disabled, and validation registration problems (.NET 10 projects without or with several `AddValidation()` call sites, and single-phase projects calling it).

See [`docs/architecture.md`](docs/architecture.md) for the complete diagnostic table and internal design.

## Versioning and releases

MinimalOpenAPI follows [Semantic Versioning](https://semver.org/). Starting with `1.0.0`, breaking public API or generated-code changes require a major version.

Versions are derived from Git tags through MinVer. Release instructions are documented in [`docs/releasing.md`](docs/releasing.md), and notable changes are recorded in [`CHANGELOG.md`](CHANGELOG.md).

## Contributing

Contributions are welcome. Read [`CONTRIBUTING.md`](CONTRIBUTING.md) before opening a pull request. Changes to generated behavior should include tests and corresponding documentation.

Coding agents working inside this repository should also read [`AGENTS.md`](AGENTS.md). Agents consuming MinimalOpenAPI in another project—including migrating an existing code-first API—should use the [portable consumer skill](skills/minimalopenapi/SKILL.md), its [agent evaluation scenario](skills/minimalopenapi/evals/consumer-scenario.md), or the [consumer guide](docs/consumer-agents.md).
