# MinimalOpenAPI

MinimalOpenAPI is a **contract-first OpenAPI framework for ASP.NET Core Minimal APIs**.

You author an OpenAPI 3.0 or 3.1 document in YAML or JSON. At build time, MinimalOpenAPI generates the C# contracts, handler base classes, dependency-injection registration, and endpoint mapping required to implement the API.

## Requirements

- Target ASP.NET Core on .NET 10 or .NET 11.
- Use the .NET SDK 10.0.400 or later (Roslyn 5.9+) for two-phase generation, generated JSON contexts and framework request validation. Earlier .NET 10 SDKs use single-phase generation.
- Use the .NET 11 SDK and C# 15 for schema unions. Native AOT and trimming are not supported in 1.2.

## Minimal setup

```xml
<ItemGroup>
  <PackageReference Include="MinimalOpenAPI" Version="1.1.0" />
  <OpenApi Include="openapi.yaml" />
</ItemGroup>
```

```csharp
using MinimalOpenAPI;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddMinimalOpenApi();

var app = builder.Build();
app.MapMinimalOpenApiEndpoints();
app.Run();
```

The version demonstrates the 1.1 feature set; verify the current stable version for new applications.

Implement the generated `<OperationId>EndpointBase` class for each operation. No manual route or handler registration is required.

## What the package includes

- Roslyn incremental source generator
- ASP.NET Core runtime services
- YAML and JSON OpenAPI parsers
- contract records and enums
- typed handler signatures and results
- abstract endpoint configuration base classes applied after contract metadata
- authored-schema publishing support

Parser and abstraction assemblies are bundled as implementation details. For schema-union projects targeting `net10.0`, add an explicit `System.Text.Json` 11 package reference; `net11.0` uses the framework's System.Text.Json 11.

## Selected features

- OpenAPI 3.0 and 3.1
- YAML and JSON documents
- multiple documents per project
- component and inline object schemas
- inline objects used as array items
- enums, dictionaries, validation metadata, and `allOf` flattening
- native C# 15 unions for supported JSON `oneOf` and `anyOf` schemas
- `readOnly` and `writeOnly` request/response contract splitting
- path, query, header, scalar cookie, reusable, and path-level parameters
- parameter default values
- typed results, `application/problem+json` wrappers, and binary/file response wrappers
- handler response filtering through `ExcludeStatusCodesFromHandlers` and per-operation `MinimalOpenApiHandler` include/exclude overrides
- recursively nested ASP.NET Core `Results<>` unions for more than six distinct effective handler result types
- [Generator diagnostics](https://github.com/Kralizek/MinimalOpenApi/blob/master/docs/architecture.md#8-diagnostics) for invalid contracts, unsupported shapes and incompatible configurations
- `multipart/form-data`, `IFormFile`, multiple files, and nested form objects, bound by authored field names
- contracts, handlers and endpoints in class libraries, including split `Contracts` / `Endpoints` projects
- existing CLR types for component schemas through `<MinimalOpenApiType>`
- two-phase generation (.NET SDK 10.0.400 or later): generated code visible to the Request Delegate Generator and ASP.NET Core validation, and generated JSON contexts for reflection-free JIT applications
- deterministic schema-name normalization with compile-time collision diagnostics
- explicit schema publication through `PublishAs` and `MapOpenApiSchemas()`

## Schema unions

Use the .NET 11 SDK and C# 15 for union contracts. Supported unions select one scalar or object case without changing the JSON payload or authored OpenAPI document. Cases must be distinguishable by token type, distinct required object properties, or an explicit string discriminator mapping to referenced object cases. This is classification, not validation of composition match counts. Two-phase generation supplies JSON metadata for generated unions. See the [schema union guide](https://github.com/Kralizek/MinimalOpenApi/blob/master/docs/unions.md) for supported shapes and limitations.

## Directional contracts

```xml
<OpenApi Include="openapi.yaml"
         ReadWriteSchemaHandling="Auto" />
```

- `Ignore` keeps neutral contracts.
- `Auto` creates request/response variants only when reachable `readOnly` or `writeOnly` properties require different shapes.
- `Split` always generates request and response graphs from operation body roots.

## Publishing authored schemas

```xml
<OpenApi Include="openapi.yaml"
         PublishAs="/openapi/schema.yaml"
         DisplayName="Todo API"
         DisplayVersion="1.0.0" />
```

```csharp
app.MapMinimalOpenApiEndpoints();
var schemas = app.MapOpenApiSchemas();
```

The returned descriptors can be used to configure Swagger UI, Scalar, or another OpenAPI viewer. MinimalOpenAPI serves the authored document; it does not generate a second document from C# at runtime.

## Handler response filtering

Handler response filtering models **response ownership**: the OpenAPI contract keeps every response callers can observe, while generated handler signatures contain only responses the handler implementation owns. Configuration remains layered: `<OpenApi>` sets document-level generation options, `<MinimalOpenApiHandler>` sets per-operation handler ownership, and `EndpointConfigurationBase` provides runtime endpoint customization.

The handler item's `Include` is the OpenAPI `operationId`:

```xml
<ItemGroup>
  <OpenApi Include="openapi.yaml" ExcludeStatusCodesFromHandlers="401;403" />
  <MinimalOpenApiHandler Include="getOrder"
                         IncludeStatusCodes="403" ExcludeStatusCodes="409" />
</ItemGroup>
```

A semicolon-separated `Include` uses normal MSBuild item expansion, so one declaration can apply the same handler settings to several operation IDs:

```xml
<MinimalOpenApiHandler Include="createName;updateName;createAddress;updateAddress"
                       ExcludeStatusCodes="400" />
```

The remaining metadata on that item applies to every expanded operation.

For multiple documents, `OpenApiFile` identifies the configured `<OpenApi>`
item path; basenames do not match paths in other directories:

```xml
<MinimalOpenApiHandler Include="getOrder"
                       OpenApiFile="contracts/orders/openapi.yaml"
                       ExcludeStatusCodes="409" />
```

`OpenApiFile` is optional with exactly one document and required with multiple
documents. An explicitly supplied path is always validated. Global exclusions
are applied before handler includes and excludes, with excludes taking
precedence. Status codes must be declared by the selected operation. Filtering
changes handler result types only; declared responses remain in endpoint
metadata.

## More documentation

Full documentation, samples, limitations, architecture notes, and release guidance are available in the repository:

https://github.com/Kralizek/MinimalOpenApi

Consumer agents: [portable skill](https://github.com/Kralizek/MinimalOpenApi/tree/master/skills/minimalopenapi) and [consumer guide](https://github.com/Kralizek/MinimalOpenApi/blob/master/docs/consumer-agents.md).
