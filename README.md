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

- .NET 10 or .NET 11 and ASP.NET Core
- An OpenAPI 3.0 or 3.1 document in YAML or JSON
- The .NET SDK 10.0.400 or later is recommended: it enables [two-phase generation](docs/compiler-support.md), which framework validation, generated JSON metadata and the Request Delegate Generator need. [Schema unions](docs/unions.md) need the .NET 11 SDK and C# 15.

## Installation

```shell
dotnet add package MinimalOpenAPI
```

Then add the OpenAPI document to the project file:

```xml
<ItemGroup>
  <OpenApi Include="openapi.yaml" />
</ItemGroup>
```

`MinimalOpenAPI` is the only package you need: the generator, its parsers and the ASP.NET Core runtime services ship together.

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

Handlers are ordinary classes, so they can be [unit-tested](docs/testing-handlers.md) without an HTTP host. For a complete walkthrough, see [Getting started](docs/getting-started.md).

## What gets generated

For each OpenAPI document, the source generator emits contract records and enums, one handler base class per operation with a typed `HandleAsync` signature, dependency-injection registration, endpoint mapping with OpenAPI metadata, and an optional endpoint configuration hook. You write only the handlers.

## Features

- OpenAPI 3.0 and 3.1, YAML and JSON, several documents per project.
- Object, inline, nested, array and dictionary schemas, `allOf` flattening and [`readOnly` / `writeOnly` request and response variants](docs/configuration.md#readonly-and-writeonly).
- [String enums](docs/enums.md) that use the document's values on the wire, and native C# [schema unions](docs/unions.md) for supported `oneOf` / `anyOf` payloads.
- Path, query, header and cookie parameters, typed results, problem details and file responses.
- [Multipart forms and file uploads](docs/multipart.md), bound by authored field names.
- [Request validation](docs/validation.md) of the contract's constraints by ASP.NET Core.
- [Handler response ownership](docs/configuration.md#handler-response-ownership): keep middleware-produced statuses out of handler signatures.
- [Class-library layouts](docs/class-libraries.md), including contracts and endpoints split across projects.
- [Existing CLR types](docs/type-reuse.md) in place of generated ones.
- [Publishing the authored document](docs/configuration.md#publishing-authored-schemas) for Swagger UI, Scalar or other viewers.
- [Two-phase generation](docs/compiler-support.md) visible to the Request Delegate Generator, ASP.NET Core validation and System.Text.Json source generation.
- Compile-time `MOA` diagnostics for invalid contracts, unsupported shapes and configuration mistakes.

See the [feature support matrix](docs/schema-feature-roadmap.md) for the exact OpenAPI surface.

## Documentation

| Guide | Covers |
|---|---|
| [Getting started](docs/getting-started.md) | From installation to the first running endpoint. |
| [Project configuration](docs/configuration.md) | `<OpenApi>` and `<MinimalOpenApiHandler>` metadata, namespaces, response ownership and result types, schema publishing, inspecting generated source. |
| [Contracts in class libraries](docs/class-libraries.md) | Documents and handlers in libraries, handlers in other projects, split `Contracts` / `Endpoints` projects. |
| [Reusing existing CLR types](docs/type-reuse.md) | `<MinimalOpenApiType>` mappings and how the mapped type owns its wire format. |
| [Generated enums](docs/enums.md) | Wire format, accepted spellings, JSON converters and migration. |
| [Schema unions](docs/unions.md) | Supported `oneOf` / `anyOf` shapes, discriminators and requirements. |
| [File uploads and multipart forms](docs/multipart.md) | Form binding, required fields, files and mapped types. |
| [Validation](docs/validation.md) | Which constraints ASP.NET Core enforces and how to register validation. |
| [Compiler support](docs/compiler-support.md) | Two-phase generation, generated JSON contexts and other source generators. |
| [Unit-testing handlers](docs/testing-handlers.md) | Testing handlers directly, without a host. |
| [Feature support and roadmap](docs/schema-feature-roadmap.md) | The supported OpenAPI surface and deferred features. |
| [Architecture](docs/architecture.md) | Generator internals and the full diagnostic table. |
| [Changelog](CHANGELOG.md) | Changes and migration notes by release. |

**Coding agents** using MinimalOpenAPI in an application, including migrating an existing code-first API, should load the [consumer skill](skills/minimalopenapi/SKILL.md) or read the [consumer guide](docs/consumer-agents.md). Agents changing this repository should read [`AGENTS.md`](AGENTS.md).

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
| [`AuthenticatedUser`](sample/AuthenticatedUser) | Reading the authenticated principal in handlers through `IHttpContextAccessor` and constructor injection, and unit-testing those handlers. |
| [`UnionsAndEnums`](sample/UnionsAndEnums) | Native schema unions and generated enums in handler signatures, with handlers that are unit-tested directly. |
| [`SmokeTest`](sample/SmokeTest) | Clean downstream consumption of the packed NuGet artifact. |
| [`ClassLibrarySmokeTest`](sample/ClassLibrarySmokeTest) | The class-library layout consuming the packed NuGet artifact, published and run in CI. |

The repository also includes a BenchmarkDotNet comparison under [`benchmarks/`](benchmarks/).

## Limitations and non-goals

- MinimalOpenAPI does not generate an OpenAPI document from C# at runtime; it serves the authored one.
- Schema unions classify JSON payloads; MinimalOpenAPI is not a JSON Schema validator.
- Native AOT and trimming are not supported yet ([#128](https://github.com/Kralizek/MinimalOpenApi/issues/128)).
- OpenAPI 2.0 documents are not supported.

## Versioning and releases

MinimalOpenAPI follows [Semantic Versioning](https://semver.org/): breaking public API or generated-code changes require a major version. Notable changes are recorded in the [changelog](CHANGELOG.md), and the release process is described in [`docs/releasing.md`](docs/releasing.md).

## Contributing

Contributions are welcome. Read [`CONTRIBUTING.md`](CONTRIBUTING.md) before opening a pull request. Changes to generated behavior should include tests and documentation in the relevant guide under [`docs/`](docs/).
