# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## Unreleased

### Fixed

- A dotted `Namespace` item metadata value (`Namespace="Admin.OpenAPI"`) builds again. The generated code stays under `{RootNamespace}.Admin.OpenAPI`, and the entry point and JSON context class names drop the dots (`AdminOpenAPIMinimalOpenApi`).

## 1.2.0

### Added

- **Schema unions.** Supported `oneOf` and `anyOf` JSON payloads generate native C# 15 unions on .NET 10 and .NET 11 with System.Text.Json 11. A union can mix scalar, string enum and object cases, and objects can be selected by an authored discriminator. MOA025 reports unsupported shapes and MOA026 missing System.Text.Json union support. See [Schema unions](docs/unions.md).
- **Two-phase generation** on the .NET SDK 10.0.400 or later. Generated contracts and endpoints are visible to the System.Text.Json source generator, ASP.NET Core validation and the Request Delegate Generator. Each endpoint project registers a generated `JsonSerializerContext`, so JIT applications can disable reflection-based JSON. Opt out with `<MinimalOpenApiPreCompilation>false</MinimalOpenApiPreCompilation>`. MOA027 warns when `PublishAot` or `EnableRequestDelegateGenerator` is set but generation is single-phase. See [Compiler support](docs/compiler-support.md).
- **Existing CLR types for component schemas.** `<MinimalOpenApiType Include="Schema" ClrType="Namespace.Type" />` uses an existing type wherever the schema is referenced, instead of generating one. MOA023 and MOA024 report invalid mappings. See [Reusing existing CLR types](docs/type-reuse.md).
- **Class-library layouts.** Handlers and endpoint configurations can be implemented in any project that references the library declaring the document. `Generate="Contracts"` and `Generate="Endpoints"` split a document across projects, with MOA020–MOA022 for missing, outdated or invalid configurations. Each document generates a public entry point, `{RootNamespace}.{SpecName}.{SpecName}MinimalOpenApi.Register()`. See [Contracts in class libraries](docs/class-libraries.md).
- **File responses.** Binary media types (`application/octet-stream`, `application/pdf`, `image/*`, `audio/*`, `video/*`) and `format: binary` schemas generate file result wrappers such as `OkFile`.
- `context.GetHandlerArgument<T>(index)` reads an endpoint filter argument as the handler receives it.
- `MapMinimalOpenApiEndpoints()` logs a warning when no document is registered.
- Diagnostics MOA018 (response with only unsupported media types) and MOA019 (unresolved response `$ref`).
- **`const` validation (OpenAPI 3.1).** A string, boolean, integer or number `const` on a JSON property, multipart field or query, header or cookie parameter generates `[AllowedValues]`, so requests with another value return 400 once validation is enabled; previously these requests reached the handler, and such documents can now report MOA031 on .NET 10 without `AddValidation()`. Generated types are unchanged and no default or fixed value is generated. See [Validation](docs/validation.md).

### Changed

- **Breaking: generated enums** use the document's values as their wire format in JSON and in route, query, header, cookie and form inputs. They still read C# member names and unambiguous case-insensitive spellings. Integers are no longer read as ordinals, flag combinations and ambiguous spellings are rejected, and writing an undefined value throws. Handler signatures are unchanged. Endpoint filters of operations with enum inputs see binding types; read arguments with `GetHandlerArgument<T>`. See [Generated enums](docs/enums.md#migrating).
- **Breaking: `multipart/form-data` bodies** bind field by field by their authored names (`display-name`, not `DisplayName`), also with the Request Delegate Generator. Malformed or empty non-string values and repeated single values return 400, and repeated string values are joined with commas. Missing required fields are reported by authored name. Endpoint filters see a binding model. Handler signatures are unchanged. See [File uploads](docs/multipart.md).
- On .NET 11 with two-phase generation, endpoint projects register ASP.NET Core request validation automatically, so previously accepted invalid requests can return 400. Opt out per project with `<MinimalOpenApiValidationRegistration>false</MinimalOpenApiValidationRegistration>`. On .NET 10, call `AddValidation()` once in each assembly that maps endpoints. MOA031–MOA033 report missing, duplicate or ineffective registrations; projects that validate with their own stack set the same property to silence MOA031/MOA033. Set it before moving such a project to .NET 11: no diagnostic reports the automatic registration, and 400 responses change from the application's own errors to ASP.NET Core validation problems. See [Validation](docs/validation.md).
- The runtime assemblies no longer contain compiler code or depend on Roslyn or the parsers.
- Class libraries no longer report MOA001 for handlers implemented elsewhere. The application reports it when no project implements a handler.
- Endpoint mapping always resolves the operation's endpoint configuration from DI at startup.
- `application/problem+json` results whose payload is an ASP.NET Core `ProblemDetails` (responses without schema, or schemas mapped to `ProblemDetails`) are written by the application's `IProblemDetailsService` when `AddProblemDetails()` is registered, as `TypedResults.Problem(...)` is: the response gains the framework defaults (`type`, `title`, `traceId`) and `CustomizeProblemDetails`. Without the service, or when it cannot write the response, the payload is written as before. See [Problem details](docs/type-reuse.md#problem-details).

### Fixed

- `head`, `options` and `trace` operations compile and route to their handlers.
- Cookie parameters bind from the authored cookie name instead of the query string. Missing required cookies and invalid values return 400, and MOA035 reports unsupported cookie schemas.
- Top-level scalar JSON request bodies (enums, strings, numbers) are read from the body instead of the query string.
- Empty enum query, header and query-array values return 400 when the enum has no empty member, also with the Request Delegate Generator.
- Enum values that map to the same C# identifier (`[a, A]`) compile, with a numeric suffix (`A2`).
- Optional query, header and cookie parameters apply defaults from referenced schemas. MOA034 reports invalid or unsupported defaults.
- A `$ref` to a named scalar, array or dictionary schema maps to its C# type (`string`, `T[]`, `Dictionary<string, T>`) instead of a type that was never generated.
- `$ref` aliases of enum components and nullable reference wrappers (`nullable` with a single `allOf` in OpenAPI 3.0, `anyOf` with `type: 'null'` in 3.1) use the referenced type. Handlers that used the generated alias or wrapper records must use the referenced type.
- Response `$ref`s generate the same results and metadata as inline responses.
- `application/problem+json` result wrappers (`NotFoundProblem`, ...) use the same payload type as endpoint and JSON metadata: mapped CLR types such as `ProblemDetails` and `HttpValidationProblemDetails`, the `Response` variant of directional schemas, named scalar, array and dictionary schemas, and nullable reference wrappers. They previously referenced a generated type that did not exist or ignored the mapping.
- Unset optional properties whose schema does not permit `null` are omitted from generated JSON instead of written as `null`. Required properties and optional properties whose schema permits `null` are still written, as `null` when unset. Required nullable properties accept `null` but can't be omitted.
- Generated sources compile without implicit usings, in `Microsoft.NET.Sdk` class libraries, and when a namespace collides with a generated one.
- Documents in referenced class libraries are registered and copied to the host's build and publish output.
- Reflection-free JSON applications can serialize problem responses and validation problems.
- Integer bounds are exact (including `int64` beyond 2^53), `pattern` matches anywhere in the value, and length attributes are not emitted for GUID, date and enum strings. Framework error text may change.

### Limitations

- 1.2 supports JIT execution. Native AOT, trimming and library capability metadata are deferred to 1.3. Mapped-type factories are not included.
- Framework validation uses CLR error keys ([#172](https://github.com/Kralizek/MinimalOpenApi/issues/172)). Path value constraints, general array-item and dictionary constraints, and ASP.NET Core header-array parsing remain unchanged ([#173](https://github.com/Kralizek/MinimalOpenApi/issues/173)). See [Validation](docs/validation.md).
- Validation code compiled for `net10.0` does not load on the .NET 11 runtime: a `net10.0`-only library that maps validated endpoints, or a `net10.0` application rolled forward to .NET 11, returns 500 for every request. Target `net11.0` as well ([#176](https://github.com/Kralizek/MinimalOpenApi/issues/176)). See [Validation](docs/validation.md).

## 1.1.0

### Added

- Handler response filtering through `OpenApi.ExcludeStatusCodesFromHandlers` and per-operation `MinimalOpenApiHandler` items using `IncludeStatusCodes` / `ExcludeStatusCodes`, without removing declared endpoint response metadata.
- Recursive tail-nested ASP.NET Core `Results<>` unions for more than six distinct effective handler result types.
- Compile-time diagnostics: MOA015 for invalid handler response configuration, MOA016 for duplicate `operationId`, and MOA017 for unresolved or unsupported schema references.

### Fixed

- Body-bearing non-success responses now use the appropriate status-specific ASP.NET Core typed result when one exists.
- Body-bearing statuses without a compatible built-in typed result safely fall back to `IResult` instead of an incorrect `Ok<T>`.
- Unsupported, external, relative, missing, empty, and otherwise unresolved schema `$ref` values now fail with MOA017 before malformed generated code can be emitted.

## 1.0.0

### Added

- **Contract-first source generation**: a Roslyn incremental generator reads OpenAPI YAML or JSON documents at build time and emits contract records and enums, handler base classes, dependency-injection registration, endpoint mapping, and endpoint metadata.
- **OpenAPI 3.0 and 3.1 support** with YAML and JSON parsers. OpenAPI 3.1 nullable type arrays are normalized into the common document model.
- **Rich schema generation** for component and inline objects, nested inline objects, inline objects used as array items, string enums, dictionaries through `additionalProperties`, and `allOf` object flattening.
- **Directional contracts** through `ReadWriteSchemaHandling="Ignore|Auto|Split"`, including reachable `readOnly` and `writeOnly` analysis and request/response-specific contract graphs.
- **Schema validation metadata** for string, number, and array constraints. `format: email` emits `[EmailAddress]`, `format: uri` emits `[Url]`, and `format: date` maps to `DateOnly`.
- **Operation parameters** for path, query, header, and cookie declarations, including path-level parameters, reusable component parameters, operation-level overrides, route constraints, and supported default-value initializers.
- **Typed response results**, including status-specific wrappers for `application/problem+json` payloads.
- **Request-body media type tracking** so generation can deliberately distinguish JSON, multipart form data, and unsupported media types.
- **`multipart/form-data` generation** with form-bound nested request records, `IFormFile`, `IReadOnlyList<IFormFile>`, mixed file and scalar fields, and nested object binding through dotted form keys.
- **Multiple OpenAPI documents per project**, each isolated in a document-specific generated namespace with optional `Namespace` item metadata.
- **Authored schema publishing**: OpenAPI documents are copied to build and publish output; documents with `PublishAs` can be served through `MapOpenApiSchemas()` and exposed to Swagger UI, Scalar, or another viewer.
- **Endpoint configuration hooks** through generated abstract `<OperationId>EndpointConfigurationBase` classes for authorization, rate limiting, antiforgery, request limits, and other endpoint policies. Application configuration runs after contract-derived endpoint metadata.
- **Generated-source inspection support** with stable, structured Roslyn hint names below `MinimalOpenApi/{SpecName}/`.
- **Deterministic schema-name normalization** across component declarations, `$ref` resolution, scoped contracts, inline types, handler signatures, and endpoint mapping. TypeSpec-style dotted names and other separator-based names now produce valid PascalCase C# identifiers.
- **Compile-time diagnostics `MOA001`–`MOA014`** for missing or duplicate implementations, invalid documents or configuration, unresolved references, unsupported multipart shapes, duplicate spec names, and component or generated-symbol collisions.
- **Focused samples and package-consumption smoke tests** covering the primary generator and runtime capabilities.

### Changed

- Prerelease `<OperationId>EndpointRegistration` types were replaced by abstract `<OperationId>EndpointConfigurationBase` types. Existing prerelease consumers must update the inherited base type and implement `Configure(RouteHandlerBuilder endpoint)`.
- The `MinimalOpenAPI` package now contains both the Roslyn source generator and the required ASP.NET Core runtime services. Parser and abstraction assemblies are bundled as implementation details and are not published separately.
- Generated handler signatures, contracts, and endpoint mappings consistently use the same normalized schema-name map.
- OpenAPI files are copied to collision-safe internal output paths and are exposed over HTTP only when an explicit `PublishAs` value is configured.

### Known limitations

- `oneOf` and `anyOf` schema composition are not supported.
- Generated data annotations are metadata; ASP.NET Core Minimal APIs do not automatically execute `DataAnnotations` validation.
- Cookie parameters require application-specific binding or access through `HttpContext`.
- Multipart array-of-object and dictionary fields are rejected with `MOA011` because they cannot be represented reliably by generated ASP.NET Core form binding.
- MinimalOpenAPI does not generate an OpenAPI document from C# at runtime and does not support OpenAPI 2.0 documents.
