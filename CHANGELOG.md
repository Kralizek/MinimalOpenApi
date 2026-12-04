# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## Unreleased

### Added

- Binary/file responses (`application/octet-stream`, `application/pdf`, `image/*`, `audio/*`, `video/*`, or a `type: string, format: binary` schema) now generate status-specific file result wrappers such as `OkFile`, instead of a body-less result. Wildcard media types require a concrete, validated content type.
- MOA018 warning when a response declares only unsupported media types and is generated without a body.
- MOA019 error when a response `$ref` cannot be resolved to a response declared under `components/responses`.
- Every OpenAPI document generates a public entry point, `{RootNamespace}.{SpecName}.{SpecName}MinimalOpenApi`, with an idempotent `Register()` method, and marks its assembly with `[assembly: MinimalOpenApiDocument(...)]`.
- `MapMinimalOpenApiEndpoints()` logs a warning when no MinimalOpenAPI document is registered.
- `<MinimalOpenApiType Include="Schema" ClrType="Namespace.Type" />` maps a named component schema to an existing CLR type, declared in the project or a referenced assembly. The component generates no type, and parameters, request and response bodies, typed results and DTO properties referencing it use the existing type. ASP.NET Core binds it through its `TryParse`/`IParsable<T>`, and System.Text.Json serializes it through its converters. Mapped object, array and dictionary components are reused without generated duplicates or `Request`/`Response` variants, and do not make the schemas referencing them directional; `allOf` flattening is unchanged. With `Generate="Contracts"` / `"Endpoints"`, the mappings are declared in the Contracts project and used by the Endpoints project. `OpenApiFile` selects the document when several are configured. MOA023 reports invalid items and MOA024 unresolvable types.
- Handlers and endpoint configurations can be implemented in any project that references the library declaring the document, for example the host, by deriving from the generated base class. The project needs no `<OpenApi>` item; its implementations are registered in place of the library's defaults. MOA002 and MOA003 also detect duplicates across projects.
- `Generate` metadata on `<OpenApi>` items: `Contracts` generates only the DTOs, `Endpoints` only the handler and configuration bases, mapping and registration on top of the DTOs of a referenced project generating `Contracts` for the same document; the default is both. MOA020 reports missing referenced contracts, MOA021 contracts generated from a different version of the document, and MOA022 an invalid `Generate` value.
- Native C# 15 schema unions for supported OpenAPI `oneOf` and `anyOf` JSON payloads on .NET 10 and .NET 11 with System.Text.Json 11. Supports inline and named unions, mixed scalar, string enum and object cases (for example an id or the expanded object), directional contracts, object and string enum cases mapped to existing types with `<MinimalOpenApiType>`, and authored discriminator mappings without changing the wire shape. Enum alternatives, and discriminators declared as generated enum properties, read the same spellings as the enum elsewhere (see the enum change below). Unsupported union representations report MOA025; missing System.Text.Json union support reports MOA026.
- `context.GetHandlerArgument<T>(index)` (namespace `MinimalOpenAPI`) reads an endpoint filter argument as the generated handler receives it, also for operations whose enum inputs are bound through adapters (`IHandlerArgument<T>`).
- On compilers with Roslyn's experimental pre-compilation source output (the .NET SDK 10.0.400 or later, and the .NET 11 SDK), the generated contracts, handler and endpoint configuration bases and endpoint mapping are generated before compilation, so other source generators see them: the ASP.NET Core Request Delegate Generator, when enabled, builds the generated endpoints, and the System.Text.Json source generator sees generated contracts. Handler discovery, registration and diagnostics are unchanged. Consequences: the Request Delegate Generator reports its own warnings for generated endpoints it cannot build, and in applications calling `AddValidation()` the generated data annotations are now enforced, the same way on .NET 10 and .NET 11, on JSON bodies, parameters (including operations with generated enum inputs) and multipart form fields (including nested fields, arrays and file lists), before the handler runs. Endpoints mapped in a referenced class library are not validated, because ASP.NET Core's validation generator only sees endpoints mapped in the project calling `AddValidation()`; constraints of path parameters are not generated. Older compilers generate as before. `<MinimalOpenApiPreCompilation>false</MinimalOpenApiPreCompilation>` opts out. This is a step towards Native AOT support, which is not complete yet ([#128](https://github.com/Kralizek/MinimalOpenApi/issues/128)).
- MOA027 warning when a project sets `PublishAot` or `EnableRequestDelegateGenerator` but its generated code is not visible to other source generators.
- With two-phase generation, each project that generates endpoints also generates a `JsonSerializerContext` of every JSON request and response payload of its documents and registers it in the HTTP JSON options, once, ahead of the reflection-based resolver: payloads use source-generated System.Text.Json metadata on JIT as under Native AOT, with no hand-maintained type list. It works with reflection-based serialization disabled. The registration runs before the application's own JSON configuration: application contexts inserted first keep precedence, resolver modifiers wrapped around the resolver apply to generated payloads in either order, converters and options apply, and an application that replaces the resolver keeps it first with the generated contexts appended after it.

### Changed

- **Breaking:** generated enums use the OpenAPI document's values as their wire format everywhere, through a codec generated for each enum. JSON (properties, arrays, dictionary values and keys, top-level bodies, responses and schema unions) and route, query, header, cookie and multipart form inputs read the authored values, the C# member names, unambiguous case-insensitive matches and values with surrounding white space, with an exact authored value always taking precedence. They write the authored value (previously the C# member name, except for enums a union read). Integers and numeric strings are no longer read as ordinals (authored numeric strings such as `"1"` are values), comma-separated flag combinations and spellings matching several members are rejected, and writing an undefined value throws a `JsonException`. Endpoint filters and `IParameterBindingMetadata` of operations with generated enum inputs observe binding types (`EnumParameter<TEnum, TCodec>` and binding models, public but hidden from IntelliSense, in `{Namespace}.Endpoints.MinimalOpenApiEndpointBindings`) instead of the enum and the `Parameters`/`Request` records; handler signatures and generated models are unchanged. Enum members carry `[JsonStringEnumMemberName]`, so an application-registered `JsonStringEnumConverter` writes the authored values too. Mapped enums (`<MinimalOpenApiType>`) are unchanged. See [Generated enums](docs/enums.md) for the rules and migration.
- Class libraries (`OutputType=Library`) no longer report MOA001 for handlers they do not implement. The application that references the library reports MOA001 when no project implements them, naming the library; other libraries and test projects do not.
- Generated endpoint mapping always looks up the operation's endpoint configuration from DI at startup, rather than only when one was found at build time.
- `multipart/form-data` request bodies are normally bound field by field by ASP.NET Core form binding, by their authored (dotted) names, and the handler receives the reconstructed `Request` record; handler signatures and generated records are unchanged. The Request Delegate Generator now builds these multipart endpoints (previously `RDG003`); forms containing mapped complex CLR types retain complex-form binding and `RDG003`. Malformed and empty values of fields that are not strings, files or enums with an empty member (for example `count=`) are rejected with `400 Bad Request`, as are repeated values of such single-valued fields; previously empty values were bound as `null` and repeated values as the first one. Repeated values of string fields are now joined with commas, as ASP.NET Core form binding does for handwritten endpoints, instead of binding the first one. Missing required fields are reported as validation problems keyed by authored name. With active `AddValidation()` validation, the required-field check runs before binding and all endpoint filters, so its 400 can pre-empt a filter-produced 401/403. Without validation (also with `DisableValidation()`), existing route-group filter precedence is preserved. Omitted optional arrays do not violate `minItems`. Endpoint filters and `IParameterBindingMetadata` of multipart operations observe a binding model (in `MinimalOpenApiEndpointBindings`) instead of the `Request` record; read it with `context.GetHandlerArgument<T>(index)`. A request failing antiforgery validation is rejected with `400 Bad Request` also with the Request Delegate Generator, which otherwise answers it with a 500 ([dotnet/aspnetcore#58441](https://github.com/dotnet/aspnetcore/issues/58441)).

### Fixed

- Top-level scalar JSON request bodies (enums, strings, numbers) are read from the request body. Previously Minimal APIs inferred the query string for them and ignored the body.
- String enums whose authored values map to the same C# identifier (for example `[a, A]` or `[on-hold, on_hold]`) now compile: later members get a numeric suffix (`A2`). Previously they failed with CS0102.
- Responses declared with `$ref: '#/components/responses/{name}'`, including chains of references, now generate the same handler result types and endpoint metadata as the same response written inline. Previously they lost their payload type, problem-details wrapper and media type.
- Generated sources no longer depend on the consuming project's implicit usings or namespace layout. They now compile in `Microsoft.NET.Sdk` class libraries, in web projects with `ImplicitUsings` disabled, and when the root namespace or a handler namespace collides with a generated namespace (for example `RootNamespace=Contracts`, or a root namespace equal to the `OpenApi` `Namespace`).
- Multipart form request bodies now enforce the schema's `required` list before the handler runs. A form missing a required field or file is rejected with `400 Bad Request`, and handlers never receive a `null` `Request`. Previously a form containing none of the record's fields invoked the handler with `request == null`.
- OpenAPI documents declared in referenced class libraries are now registered by the consuming host at build time, so their endpoints, handlers, endpoint configurations and schema files are included by `AddMinimalOpenApi()` and `MapMinimalOpenApiEndpoints()`. Previously they were silently missing (404) unless a library type had been used before `AddMinimalOpenApi()`.
- OpenAPI documents declared in referenced class libraries are now copied to the build and publish output of the consuming host (and of projects referencing it), so `MapOpenApiSchemas()` serves them at their `PublishAs` path without manual `Content` items. The files are added through the SDK's standard copy-to-output items; `Generate="Contracts"` items are not copied.
- A required property that references a nullable component schema (OpenAPI 3.0 `nullable: true` or an OpenAPI 3.1 `"null"` type) is now generated as a nullable, non-`required` C# property, so the explicit `null` the contract allows is accepted. Previously it was generated as non-nullable and `required`, and System.Text.Json rejected `null`. Code that dereferences such properties may now see nullable warnings.
- A `$ref` to a named scalar, array or dictionary component schema (for example `GameContextId: { type: string }`) now maps to the C# type of that schema (`string`, `T[]`, `Dictionary<string, T>`) in properties, parameters, request bodies, responses, array items, dictionary values and multipart fields. Previously it referenced a type named after the component that was never generated, so the project did not compile.
- **Breaking:** multipart form fields whose authored names are not C# identifiers (for example `display-name`) are now bound by their authored names. Previously they were ignored, while the C# property spelling (`DisplayName`) bound instead; that spelling is no longer an alias. Forms containing mapped complex CLR types retain the previous complex-form binding and CLR-name behavior (framework `RDG003`, not Native AOT-compatible).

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
