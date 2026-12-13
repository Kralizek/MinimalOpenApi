# Samples

This directory contains focused, single-purpose samples rather than one large kitchen-sink application.
Each sample demonstrates one clear capability area so you can find exactly what you need.

## Sample catalog

| Sample | When to open it |
|--------|-----------------|
| [BasicTodo](BasicTodo/README.md) | **Start here.** Minimal contract-first workflow — a simple Todo API with list, create, get, and delete. |
| [SchemaPublishing](SchemaPublishing/README.md) | When you need `PublishAs`, `MapOpenApiSchemas()`, or Swagger UI wiring. |
| [Parameters](Parameters/README.md) | Path, query, header, cookie, and component `$ref` parameters; defaults and format annotations. |
| [SchemaShapes](SchemaShapes/README.md) | DTO generation from schema shapes: enums, `allOf`, `readOnly`/`writeOnly`, `additionalProperties`, `DateOnly`. |
| [ResponseResults](ResponseResults/README.md) | Typed result unions (`Created<T>`, `Ok<T>`, `NoContent`), `application/problem+json` wrappers, and file response wrappers. |
| [GeneratedFiles](GeneratedFiles/README.md) | `EmitCompilerGeneratedFiles` — how to see and inspect the C# source that MinimalOpenAPI generates. |
| [TypeReuse](TypeReuse/README.md) | Strongly typed identifiers and existing contracts reused with `<MinimalOpenApiType>`, with their JSON converters. |
| [ClassLibrary](ClassLibrary/README.md) | Contracts and handlers in class libraries (`Microsoft.NET.Sdk`) consumed by a separate web host. |
| [UnionsAndEnums](UnionsAndEnums/README.md) | Native `oneOf` unions and generated enums as JSON payloads and route, query, header and multipart inputs; handlers with a mockable dependency. |
| [AuthenticatedUser](AuthenticatedUser/README.md) | Handlers that read the authenticated principal through `IHttpContextAccessor` and constructor injection, and their unit tests. |
| [SmokeTest](SmokeTest/README.md) | CI/package-consumption validation via `PackageReference`. Not the recommended learning sample. |
| [ClassLibrarySmokeTest](ClassLibrarySmokeTest/README.md) | CI/package-consumption validation of the class-library layout; the published host is run and exercised over HTTP. |

## Where to start

Open [BasicTodo](BasicTodo/README.md) first. Once you understand the contract-first workflow,
browse the other samples in any order depending on what you want to learn.
