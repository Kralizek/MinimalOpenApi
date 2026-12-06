# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## Unreleased

## 1.2.0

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
  On .NET 10, `<MinimalOpenApiEmitUnionPolyfills>false</MinimalOpenApiEmitUnionPolyfills>` lets single-phase consumers use another source of the compiler markers, such as PolySharp, without duplicate definitions.
- `context.GetHandlerArgument<T>(index)` (namespace `MinimalOpenAPI`) reads an endpoint filter argument as the generated handler receives it, also for operations whose enum inputs are bound through adapters (`IHandlerArgument<T>`).
- On the .NET SDK 10.0.400 or later, two-phase generation makes generated contracts and endpoints visible to the System.Text.Json source generator, ASP.NET Core validation and the Request Delegate Generator when enabled. Older compilers use single-phase generation; `<MinimalOpenApiPreCompilation>false</MinimalOpenApiPreCompilation>` opts out.
- MOA027 warning when a project sets `PublishAot` or `EnableRequestDelegateGenerator` but its generated code is not visible to other source generators.
- With two-phase generation, each endpoint-generating project registers a `JsonSerializerContext` for its JSON payloads. JIT applications can disable reflection-based serialization without maintaining their own type list. Configured converters and options still apply; application resolvers take precedence without discarding the generated context.

### Changed

- The package's runtime assemblies no longer contain compiler code or depend on Roslyn or the bundled parsers. The generator remains packaged as an analyzer; its implementation types are not a supported runtime API.
- With two-phase generation on .NET 11, endpoint-generating projects automatically register ASP.NET Core request validation, including referenced libraries. Previously accepted invalid requests can now return HTTP 400. Set `MinimalOpenApiValidationRegistration=false` in an individual project to suppress only its generated registration. .NET 10 still requires one explicit registration per endpoint-owning assembly. MOA031–MOA033 describe missing or conflicting `AddValidation()` call sites and single-phase limits; static discovery does not prove runtime execution.

- **Breaking:** generated enums use the OpenAPI document's values as their wire format everywhere, through a codec generated for each enum. JSON (properties, arrays, dictionary values and keys, top-level bodies, responses and schema unions) and route, query, header, cookie and multipart form inputs read the authored values, the C# member names, unambiguous case-insensitive matches and values with surrounding white space, with an exact authored value always taking precedence. They write the authored value (previously the C# member name, except for enums a union read). Integers and numeric strings are no longer read as ordinals (authored numeric strings such as `"1"` are values), comma-separated flag combinations and spellings matching several members are rejected, and writing an undefined value throws a `JsonException`. Endpoint filters and `IParameterBindingMetadata` of operations with generated enum inputs observe binding types (`EnumParameter<TEnum, TCodec>` and binding models, public but hidden from IntelliSense, in `{Namespace}.Endpoints.MinimalOpenApiEndpointBindings`) instead of the enum and the `Parameters`/`Request` records; handler signatures and generated models are unchanged. Enum members carry `[JsonStringEnumMemberName]`, so an application-registered `JsonStringEnumConverter` writes the authored values too. Mapped enums (`<MinimalOpenApiType>`) are unchanged. See [Generated enums](docs/enums.md) for the rules and migration.
- Class libraries (`OutputType=Library`) no longer report MOA001 for handlers they do not implement. The application that references the library reports MOA001 when no project implements them, naming the library; other libraries and test projects do not.
- Generated endpoint mapping always looks up the operation's endpoint configuration from DI at startup, rather than only when one was found at build time.
- `multipart/form-data` request bodies are normally bound field by field by ASP.NET Core form binding, by their authored (dotted) names, and the handler receives the reconstructed `Request` record; handler signatures and generated records are unchanged. This includes compatible mapped CLR objects and collections: absent optional settable fields keep their initializers, and required nested fields are checked against the wire data. The Request Delegate Generator can build these endpoints. Unsupported mapped shapes retain complex CLR-name binding, with framework validation in two-phase builds whether or not RDG is enabled. Malformed and empty values of fields that are not strings, files or enums with an empty member (for example `count=`) are rejected with `400 Bad Request`, and repeated values of such single-valued fields with a validation problem keyed by authored name; previously empty values were bound as `null` and repeated values as the first one. Repeated values of string fields are now joined with commas, as ASP.NET Core form binding does for handwritten endpoints, instead of binding the first one. Missing required fields are reported as validation problems keyed by authored name. The required-field check remains an endpoint filter, so application route-group filters keep running before it (filters added in an operation's `Configure` run after it); with `AddValidation()`, ASP.NET Core validation runs before all endpoint filters and may report its errors before missing required fields. Omitted optional arrays do not violate `minItems`. Endpoint filters and `IParameterBindingMetadata` of multipart operations observe a binding model (in `MinimalOpenApiEndpointBindings`) instead of the `Request` record; read it with `context.GetHandlerArgument<T>(index)`. A request failing antiforgery validation is rejected with `400 Bad Request` also with the Request Delegate Generator, which otherwise answers it with a 500 ([dotnet/aspnetcore#58441](https://github.com/dotnet/aspnetcore/issues/58441)).

### Fixed

- `head`, `options`, and `trace` operations now compile and route to their generated handlers in YAML and JSON contracts. Previously `head` and `options` emitted unsupported mapping calls, and `trace` was ignored.
- An explicitly empty generated enum query parameter, scalar header, or query array element is rejected with HTTP 400 when the enum has no authored empty member. With the Request Delegate Generator, empty values could previously bind as missing parameters or default enum members.
- Cookie parameters bind from the authored HTTP cookie name instead of the query string. Missing required cookies and invalid scalar values return HTTP 400; handler signatures are unchanged.
- Top-level scalar JSON request bodies (enums, strings, numbers) are read from the request body. Previously Minimal APIs inferred the query string for them and ignored the body.
- String enums whose authored values map to the same C# identifier (for example `[a, A]` or `[on-hold, on_hold]`) now compile: later members get a numeric suffix (`A2`). Previously they failed with CS0102.
- Optional query, header and cookie parameters now apply supported defaults from referenced schemas when omitted. OpenAPI 3.1 `$ref` sibling defaults take precedence; OpenAPI 3.0 siblings are ignored. Invalid or unsupported referenced defaults, including defaults outside the generated constraints, report MOA034. Malformed supplied input still fails binding. Framework validation applies supported constraints to supplied query, header and cookie values, including referenced schemas.
- Pure `$ref` aliases of enum components, including chains and supported union alternatives, now use the target enum instead of an empty alias record. If a handler used the empty record, change it to the referenced enum type. Cyclic alias chains now report MOA017.
- Reflection-free JSON applications using two-phase generation can serialize typed and untyped problem responses and framework validation problems, including their error dictionaries. Problem responses honor configured JSON options and resolvers, and published schema endpoints keep their endpoint conventions and result-producing filters.
- Responses declared with `$ref: '#/components/responses/{name}'`, including chains of references, now generate the same handler result types and endpoint metadata as the same response written inline. Previously they lost their payload type, problem-details wrapper and media type.
- Generated sources no longer depend on the consuming project's implicit usings or namespace layout. They now compile in `Microsoft.NET.Sdk` class libraries, in web projects with `ImplicitUsings` disabled, and when the root namespace or a handler namespace collides with a generated namespace (for example `RootNamespace=Contracts`, or a root namespace equal to the `OpenApi` `Namespace`).
- OpenAPI documents declared in referenced class libraries are now registered by the consuming host at build time, so their endpoints, handlers, endpoint configurations and schema files are included by `AddMinimalOpenApi()` and `MapMinimalOpenApiEndpoints()`. Previously they were silently missing (404) unless a library type had been used before `AddMinimalOpenApi()`.
- OpenAPI documents declared in referenced class libraries are now copied to the build and publish output of the consuming host (and of projects referencing it), so `MapOpenApiSchemas()` serves them at their `PublishAs` path without manual `Content` items. The files are added through the SDK's standard copy-to-output items; `Generate="Contracts"` items are not copied.
- Required nullable properties in generated JSON DTOs accept explicit `null` but cannot be omitted. They remain nullable and do not use the C# `required` modifier, including when the nullability comes from a referenced schema.
- A nullable reference wrapper (`nullable: true` plus one `allOf` reference in OpenAPI 3.0, or `anyOf` with a reference and `type: 'null'` in 3.1) now uses the referenced CLR type. Update handlers that used generated wrapper records to use the referenced object, enum, mapped type or union, with the generated nullable signature. The 3.0 wrapper is a compatibility convention, not a general reinterpretation of `allOf`.
- A `$ref` to a named scalar, array or dictionary component schema (for example `GameContextId: { type: string }`) now maps to the C# type of that schema (`string`, `T[]`, `Dictionary<string, T>`) in properties, parameters, request bodies, responses, array items, dictionary values and multipart fields. Previously it referenced a type named after the component that was never generated, so the project did not compile.
- Integer validation respects exact `int32` and `int64` bounds, including fractional bounds and values beyond 2^53. `allOf` checks numeric bounds without losing authored precision. `pattern` matches anywhere in a string; length and pattern attributes are not emitted for values that bind as GUIDs, dates or enums. String and collection lengths use type-specific attributes, preserving optional collection absence. Framework error text for these constraints may change.
- **Breaking:** field-by-field multipart binding uses authored names (for example `display-name`) instead of C# spellings (such as `DisplayName`). Unsupported mapped shapes keep the CLR-name fallback described above.

### Limitations

- 1.2 supports JIT execution. Native AOT, trimming and library capability metadata are deferred to 1.3. Mapped-type factories are not included.
- Framework validation uses CLR error keys ([#172](https://github.com/Kralizek/MinimalOpenApi/issues/172)). Path value constraints, general array-item and dictionary constraints, and ASP.NET Core header-array parsing remain unchanged ([#173](https://github.com/Kralizek/MinimalOpenApi/issues/173)). See [Validation](README.md#validation).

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
