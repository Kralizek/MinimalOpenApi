# MinimalOpenAPI — Architecture & Design

> **Audience**: human contributors and AI agents working on this repository.
> This document is the authoritative reference for how the library works, why it
> was designed the way it was, and how to extend it.

---

## 1. Intent

MinimalOpenAPI is a **contract-first** code-generation framework for ASP.NET Core
Minimal APIs.

The central idea is that the OpenAPI (YAML or JSON) file is the single source of truth.
Everything that can be derived from it — DTO records, abstract handler base
classes, DI registration, and endpoint mapping — is generated automatically at
build time by a Roslyn incremental source generator.  The developer only writes
the code that *cannot* be derived: the business logic inside each handler.

### Why contract-first?

The mainstream alternative is code-first: you write the C# endpoints and
annotate them with attributes, and a tool like Swashbuckle or NSwag generates
the OpenAPI document from the code.  Contract-first inverts that relationship:

| | Code-first | Contract-first (MinimalOpenAPI) |
|---|---|---|
| Source of truth | C# code | `openapi.yaml` / `openapi.json` |
| OpenAPI document | Generated (may drift) | Authored by hand or design tool |
| C# scaffolding | Manual | Generated |
| Client compatibility | Loose | Enforced — the contract drives the code |

Contract-first is useful when the API is designed independently (e.g. with
Stoplight or Swagger Editor), shared with clients before implementation, or
versioned separately from the server code.

---

## 2. Repository layout

```
src/
  MinimalOpenAPI/               ← NuGet package: Roslyn source generator + runtime services
  MinimalOpenAPI.Abstractions/  ← OpenAPI document model + IOpenApiParser (internal, not published)
  MinimalOpenAPI.Parser.Yaml/   ← YAML parser (internal, bundled in the package)
  MinimalOpenAPI.Parser.Json/   ← JSON parser (internal, bundled in the package)
sample/
  SmokeTest/           ← CI/package-consumption sample; validates the packed NuGet artifact
  BasicTodo/           ← recommended learning starting point; minimal contract-first Todo API
  SchemaPublishing/    ← demonstrates PublishAs, MapOpenApiSchemas(), and Swagger UI wiring
  Parameters/          ← demonstrates all parameter kinds (path, query, header, cookie, component $ref)
  SchemaShapes/        ← demonstrates DTO shapes (enums, allOf, readOnly/writeOnly, additionalProperties)
  ResponseResults/     ← demonstrates typed result, problem wrapper and file wrapper types
  GeneratedFiles/      ← demonstrates EmitCompilerGeneratedFiles to inspect generated output
tests/
  MinimalOpenAPI.Generator.Tests/   ← generator unit tests (Roslyn driver)
  MinimalOpenAPI.Runtime.Tests/     ← runtime unit tests
  MinimalOpenAPI.IntegrationTests/  ← WebApplicationFactory integration tests
  MinimalOpenAPI.EnumIntegrationTests/ ← generated enums, scalar bodies, unions and binding over HTTP (net10.0 + net11.0)
  MinimalOpenAPI.ConsumerTests/     ← direct handler unit tests from a separate assembly + handler-facing API baseline
```

> **Package names vs directory names.**  The project in `src/MinimalOpenAPI/` is
> packed as **`MinimalOpenAPI`** (the `PackageId` / assembly name matches the `.csproj`
> filename `MinimalOpenAPI.csproj`).  The directory retains its original name for
> historical clarity.  There is no separate meta-package.

---

## 3. End-to-end data flow

```
openapi.yaml / openapi.json  (one or more <OpenApi> items)
    │
    │  MSBuild target AddMinimalOpenApiFilesToAdditionalFiles
    │  promotes <OpenApi> items → AdditionalFiles with
    │  build_metadata.AdditionalFiles.MinimalOpenApiFile = true
    │  (SpecName metadata carries the PascalCase sub-namespace segment)
    │
    ▼
MinimalOpenAPI.Generator  (IIncrementalGenerator, runs inside Roslyn)
    │
    ├─ Reads AdditionalFiles tagged with MinimalOpenApiFile = true
    ├─ Peeks openapi version field; selects parser via OpenApiParserRequest(Format, Version?)
    ├─ Calls IOpenApiParser.ParseAsync → OpenApiDocument
    ├─ Scans user-project class declarations (SyntaxProvider)
    │   to discover concrete handler and configuration implementations
    │
    ├─ Emits per-operation source files (prefixed with spec name):
    │   MinimalOpenApi.<SpecName>.<OperationId>Endpoint.g.cs          (handler base)
    │   MinimalOpenApi.<SpecName>.<OperationId>EndpointConfigurationBase.g.cs (configuration base)
    │
    ├─ Emits shared source files (one set per spec):
    │   MinimalOpenApi.<SpecName>.Dtos.g.cs                 (DTO records + enums)
    │   MinimalOpenApi.<SpecName>.DependencyInjection.g.cs  (AddGeneratedEndpoints + ModuleInitializer)
    │   MinimalOpenApi.<SpecName>.EntryPoint.g.cs           (public <SpecName>MinimalOpenApi.Register() + assembly marker)
    │   MinimalOpenApi.<SpecName>.EndpointMapping.g.cs      (MapEndpoints internal helper)
    │   MinimalOpenApi.<SpecName>.MappedForms.g.cs          (regular phase: mapped multipart construction / runtime binding)
    │
    ├─ Emits once per compilation, when referenced assemblies declare documents:
    │   MinimalOpenApi.ReferencedDocuments.g.cs             (ModuleInitializer calling each referenced Register())
    │
    ▼
User project: inherit handler base, fill in business logic
    │
    ▼
Runtime startup
  builder.Services.AddMinimalOpenApi()      ← invokes generated AddGeneratedEndpoints
  app.MapMinimalOpenApiEndpoints()          ← maps all routes to handler lambdas
  app.MapOpenApiSchemas()                   ← serves spec files as GET endpoints (optional)
```

---

## 4. Package responsibilities

### 4.1 `MinimalOpenAPI`

The single published NuGet package.  The project lives in `src/MinimalOpenAPI/`
and is packed as the **`MinimalOpenAPI`** package.

The project is multi-targeted:

- `netstandard2.0` — builds the Roslyn analyzer DLL (required by the Roslyn host)
  from the compiler code only: `MinimalOpenApiGenerator.cs`, `Engine/`, `CodeGen/` and
  `Diagnostics/`. All parser and abstractions DLLs are bundled here under
  `analyzers/dotnet/cs/` alongside the generator.
- `net10.0` / `net11.0` — build the runtime DLLs (`lib/net10.0/MinimalOpenAPI.dll`,
  `lib/net11.0/MinimalOpenAPI.dll`) from `Runtime/` only: the ASP.NET Core extension
  methods (`AddMinimalOpenApi`, `MapMinimalOpenApiEndpoints`, `MapOpenApiSchemas`) and
  the types generated code calls. They contain no compiler code, do not reference Roslyn
  or the parsers, and are declared `IsAotCompatible`, so the trim, single-file and
  Native AOT analyzers check them on every build.

Both builds produce an assembly named `MinimalOpenAPI`: the compiler loads the analyzer in
its own load context, and generated files keep their
`MinimalOpenAPI/MinimalOpenAPI.Generator.MinimalOpenApiGenerator/` output path. The generator
test suites, which load the generator next to the runtime services that generated code
calls, use `tests/MinimalOpenAPI.Generator.TestAssembly`: the same compiler sources and
Roslyn floor, built for netstandard2.0 as `MinimalOpenAPI.Generator`.

A consumer only needs:

```xml
<PackageReference Include="MinimalOpenAPI" Version="*" />
```

Because `<DevelopmentDependency>true</DevelopmentDependency>` is set, NuGet
automatically adds `PrivateAssets="all"` when consumers install the package,
preventing it from leaking into their transitive dependency closure.

The package ships `buildTransitive/MinimalOpenAPI.targets` which handles the
MSBuild plumbing described in §5.

#### Runtime services (`ServiceCollectionExtensions`)

The `net10.0` DLL contains a single class, `ServiceCollectionExtensions`, with
six public methods (in namespace `MinimalOpenAPI`):

- **`RegisterGeneratedServices(Action<IServiceCollection>)`** — called once per spec by the
  source-generated `[ModuleInitializer]` (§6.4) to register a callback that
  will wire in all generated handlers before the application starts.
- **`RegisterEndpointMapping(Action<IEndpointRouteBuilder, RouteGroupBuilder>)`** —
  called once per spec by the same `[ModuleInitializer]` to register a callback that
  maps routes onto the shared `RouteGroupBuilder` created by `MapMinimalOpenApiEndpoints`.
- **`AddMinimalOpenApi(IServiceCollection)`** — called by the application in
  `Program.cs`.  Invokes all registered `RegisterGeneratedServices` callbacks.
- **`MapMinimalOpenApiEndpoints(IEndpointRouteBuilder)`** — called by
  the application in `Program.cs`.  Creates a single `RouteGroupBuilder` and invokes
  all registered `RegisterEndpointMapping` callbacks with it.  Falls back gracefully
  if no generator has run.
- **`MapOpenApiSchemas(IEndpointRouteBuilder, string? prefix, string? schemasDirectory)`** —
  maps schema endpoints from generator-registered metadata. Each schema file is
  copied internally under `openapi/schemas/<SchemaId>/<filename>.<ext>`, and only
  items with `PublishAs` are exposed over HTTP. The public path is exactly the
  configured `PublishAs` value, while descriptor name/version come from
  `DisplayName` / `DisplayVersion` metadata with runtime fallbacks.
- **`ResetForTesting()`** — clears all registered callbacks; intended for use in
  unit tests that exercise `ServiceCollectionExtensions` in isolation.

The indirection through static callback lists is what lets the *generated*
code (which lives in a different conceptual layer from the runtime) hook into
two single user-facing API calls without requiring reflection or a `using` for
the generated namespace.

### 4.2 `MinimalOpenAPI.Abstractions` (internal, not published)

Defines the object model and the parser abstraction used internally by the
generator and parsers.  Not published as a separate NuGet package; its DLL is
bundled under `analyzers/dotnet/cs/` in the `MinimalOpenAPI` package.

- `OpenApiDocument` — top-level container (title, version, operations, schemas).
- `OpenApiOperation` — one path+method combination (operationId, route, HTTP
  method, parameters, request body, responses, summary, description, tags).
- `OpenApiParameter` — a single parameter with its location (`Path`, `Query`,
  `Header`, `Cookie`), name, schema, and required flag.
- `OpenApiRequestBody` — optional request body with its selected content type and schema.
- `OpenApiResponse` — status code, description, and optional response schema.
- `OpenApiSchema` — a recursive type covering primitives, arrays (`type: array`
  with `items`), object schemas (with `properties` and `required`), `$ref`
  references, `nullable`, `format`.
- `IOpenApiParser` — `bool CanParse(OpenApiParserRequest request)` to declare which format and version range a parser handles, and `Task<OpenApiDocument> ParseAsync(string content, CancellationToken)` to perform the parse.

### 4.3 `MinimalOpenAPI.Parser.Yaml` (internal, not published)

Implements `IOpenApiParser` using **YamlDotNet**.  Supports OpenAPI 3.x YAML
files.  The parser is stateless and can be instantiated once per file.
Not published as a separate NuGet package; bundled under `analyzers/dotnet/cs/`.

### 4.4 `MinimalOpenAPI.Parser.Json` (internal, not published)

Implements `IOpenApiParser` using **System.Text.Json**.  Supports OpenAPI 3.x JSON
files.  The parser is stateless and can be instantiated once per file.
Not published as a separate NuGet package; bundled under `analyzers/dotnet/cs/`.

---

## 5. MSBuild integration

The `buildTransitive/MinimalOpenAPI.targets` file is responsible for the
compile-time plumbing.  It is imported automatically when the package is
restored (via `buildTransitive/`) and must also be imported explicitly when the
project references `MinimalOpenAPI` by project reference (development scenario).

Key targets:

| Target | Hook | Purpose |
|--------|------|---------|
| `AddMinimalOpenApiFilesToAdditionalFiles` | `BeforeTargets="GenerateMSBuildEditorConfigFileCore;CoreCompile"` | Copies `<OpenApi>` items into `<AdditionalFiles>` with `MinimalOpenApiFile=true` metadata and exposes `RootNamespace` as a compiler-visible property. |
| `AddMinimalOpenApiGeneratorDependencyAnalyzers` | `BeforeTargets="CoreCompile"` | Adds `MinimalOpenAPI.Abstractions`, `MinimalOpenAPI.Parser.Yaml`, `MinimalOpenAPI.Parser.Json`, and `YamlDotNet` as `<Analyzer>` items so Roslyn can load them into its isolated `AssemblyLoadContext` alongside the generator DLL. |
| `AddMinimalOpenApiFilesToOutput` | `BeforeTargets="AssignTargetPaths"` | Adds every `<OpenApi ... />` file that generates `Endpoints` as a `ContentWithTargetPath` item with `TargetPath="openapi/schemas/<SchemaId>/<filename>.<ext>"` and `CopyToOutputDirectory` / `CopyToPublishDirectory` = `PreserveNewest`. The SDK copies it to the build and publish output of this project **and of every project that references it**, so a host serves the documents of referenced libraries (§5.1). |

The `<CompilerVisibleItemMetadata>` and `<CompilerVisibleProperty>` declarations
make `MinimalOpenApiFile` and `RootNamespace` readable via
`AnalyzerConfigOptionsProvider` inside the generator. `MinimalOpenApiPreCompilation`, `PublishAot`,
`EnableRequestDelegateGenerator` and `DesignTimeBuild` select the orchestration and MOA027 (§6).

`OpenApi.ExcludeStatusCodesFromHandlers` is forwarded as additional-file metadata.
`MinimalOpenApiHandler` items are forwarded as empty intermediate additional
files with compiler-visible `OpenApiFile`, `Include`, `IncludeStatusCodes` and
`ExcludeStatusCodes` metadata. `Include` is the operationId. `OpenApiFile` matches
the configured `<OpenApi Include="...">` item identity/path, not just its basename.
It may be omitted for one document, but is required when multiple documents are
configured. The generator validates the selected document, operation and status
codes, then filters only handler return types and problem-result wrappers. Endpoint
metadata still uses the complete response list.

The configuration layers are distinct: `<OpenApi>` controls document-level
generation settings, `<MinimalOpenApiHandler>` controls per-operation handler
generation, and `EndpointConfigurationBase` controls runtime endpoint behavior.
This separation models response ownership: endpoint/OpenAPI metadata retains the
complete observable HTTP contract, while handler filtering narrows only the
responses the concrete handler is responsible for returning. Because
`MinimalOpenApiHandler` is an MSBuild item, semicolon-separated `Include` values
expand into multiple handler items; the same `OpenApiFile`, `IncludeStatusCodes`,
and `ExcludeStatusCodes` metadata is therefore applied to each expanded operation.

### 5.1 Documents declared in referenced projects

Because the files are ordinary copy-to-output items, the .NET SDK's transitive
`GetCopyToOutputDirectoryItems` / `GetCopyToPublishDirectoryItems` carry them from a class library
into the output and publish directories of the host (and of test projects referencing the host).
The generated `RegisterSchemaFile` call already points to the same `openapi/schemas/<SchemaId>/...`
path relative to `AppContext.BaseDirectory`, so `MapOpenApiSchemas()` in the host serves the
library's authored document without any `Content` item in the host. The schema id is a hash of the
file's full path, so documents with the same file name in different projects stay distinct, and
two `<OpenApi>` items for the same file (for example a `Contracts` and an `Endpoints` project) map
to the same path. Only items that generate `Endpoints` are copied: a `Contracts`-only item registers
no schema file.

### 5.2 Contract-package pattern (gRPC-style)

An OpenAPI spec can be shipped inside a separate "contracts" NuGet package and
consumed transparently — the same pattern used by gRPC `.proto` files.

**In the contracts package** (`build/MyContracts.targets` or
`buildTransitive/MyContracts.targets`):

```xml
<ItemGroup>
  <!-- Path resolves relative to this targets file inside the NuGet cache. -->
  <OpenApi Include="$(MSBuildThisFileDirectory)../content/api.yaml"
           PublishAs="/openapi/schema.yaml"
           DisplayName="Contracts API" />
</ItemGroup>
```

**In the consuming project** — no `<OpenApi>` declaration needed at all; the
package contributes the item automatically on restore.  If the consuming project
wants to opt into publishing without modifying the contracts package, it can
update the metadata inside a target so the update runs after all static items
from NuGet packages have been evaluated:

```xml
<Target Name="PublishAllOpenApiSpecsAtExplicitPaths"
        BeforeTargets="AddMinimalOpenApiFilesToAdditionalFiles">
  <ItemGroup>
    <OpenApi Update="@(OpenApi)"
             PublishAs="/openapi/contracts/schema.yaml"
             DisplayName="Contracts API" />
  </ItemGroup>
</Target>
```

The `AddMinimalOpenApiFilesToAdditionalFiles` and `AddMinimalOpenApiFilesToOutput`
targets process all `<OpenApi ... />` items regardless of origin
(project file, contracts package, or any other imported `.targets` file).  File
content is preserved byte-for-byte; YAML stays YAML, JSON stays JSON.

**Serving the spec via HTTP** — call `MapOpenApiSchemas()` in `Program.cs`. It
maps endpoints for registered schemas that declare `PublishAs`:

```csharp
using MinimalOpenAPI;

app.MapMinimalOpenApiEndpoints();
app.MapOpenApiSchemas();  // serves GET /openapi/schema.yaml (or your PublishAs path)
```

The method returns descriptors that can be used for Swagger UI wiring:

```csharp
var schemas = app.MapOpenApiSchemas();
foreach (var schema in schemas.Schemas)
{
    options.SwaggerEndpoint(schema.PublicPath, schema.Name);
}
```

---

## 6. Source generator internals (`MinimalOpenAPI.Generator`)

The generator is an `IIncrementalGenerator`.  Its `Initialize` method sets up a
pipeline of incremental steps that Roslyn can cache and invalidate individually.

`MinimalOpenApiGenerator` only orchestrates. The work is done by a generation engine
(`src/MinimalOpenAPI/Engine/`) that returns sources and diagnostics through a `GenerationOutput`
instead of writing to a Roslyn production context:

- `OpenApiDocumentReader` selects a parser and parses a document, and derives its spec name and hashes.
- `DocumentGenerationEngine` is the **contract-driven** part. It validates item metadata
  (`<MinimalOpenApiHandler>`, `<MinimalOpenApiType>`, `Generate`, `ReadWriteSchemaHandling`), analyzes a
  document into a `DocumentPlan` and emits the contracts marker, DTOs, handler and endpoint configuration
  bases, and endpoint mapping.
- `HandlerRegistration` is the **compilation-dependent** part. It matches discovered implementations
  against the operations (MOA001–MOA003) and emits DI registration and the document's entry point.

The split follows the phase boundary of the Native AOT design in issue #128: contract-driven output that
other generators (the Request Delegate Generator, System.Text.Json) must see, and output that depends on
the consumer's code.

#### Orchestrations

`Initialize` selects one of two orchestrations over the same engine, from the compiler that actually loads
the generator. The generator is compiled against Roslyn 4.11, so one analyzer assembly serves every host.

| | Single-phase | Two-phase |
|---|---|---|
| Selected when | The compiler has no `RegisterPreCompilationSourceOutput` (before Roslyn 5.9), or `MinimalOpenApiPreCompilation=false` | The compiler has it (Roslyn 5.9 or later) |
| Contract sources (`GeneratedSourceKind.Contract`) | Regular `RegisterSourceOutput` | `RegisterPreCompilationSourceOutput`: part of the compilation other generators see |
| Registration sources (`GeneratedSourceKind.Registration`: DI, entry point, mapped-form construction) and every diagnostic | Regular `RegisterSourceOutput` | Regular `RegisterSourceOutput` |
| Referenced contracts, `<MinimalOpenApiType>` facts, JSON union support for contract sources | `CompilationProvider` | `MetadataReferencesProvider` (`ReferenceMetadataReader`) |

- `PreCompilationSupport` is the only code that touches the experimental API (RSEXPERIMENTAL007,
  dotnet/roslyn#83089). It binds the method by reflection and adapts the callback with an expression tree.
  A missing or reshaped API counts as unavailable, so the generator falls back instead of failing to load.
- The pre-compilation output may only depend on additional files, analyzer config options, parse options and
  metadata references, and cannot report diagnostics. It runs the engine without registration. The regular
  output runs the engine again from compilation-derived facts and applies only the diagnostics and
  registration sources. For valid input both runs make the same decisions, so the sources are the same as in
  the single-phase orchestration.
- `ReferenceMetadataReader` reads `MinimalOpenApiContracts` markers and resolves `ClrType` names from a
  `PortableExecutableReference` (System.Reflection.Metadata over `GetMetadata()`, no file I/O) or a
  `CompilationReference` (the referenced compilation's symbols, as IDEs pass project references). A
  `ClrType` not found in any reference is assumed to be declared in the consumer's project: its name comes
  from the declaration, and the regular phase validates it (MOA024/MOA025). An invalid mapping still fails
  the build, but compiler errors for the missing type can accompany the diagnostic.
- In the two-phase orchestration the regular phase's compilation contains the generator's own contract
  sources. `ClrTypeMappingResolver` ignores types declared only there, so a mapping to a type the generator
  produces for the same project still reports MOA024, and handler discovery finds generated bases of the
  same assembly by name, as before.
- Incrementality: the pre-compilation output depends on no syntax, so editing consumer code does not rerun
  it. A rebuilt referenced assembly reruns the metadata reads; unchanged facts keep the output cached.
- JSON contexts: in the two-phase orchestration, when System.Text.Json is referenced, each document that
  generates endpoints gets `{SpecName}MinimalOpenApiJsonContext_{hash}` (`JsonContextGenerator`, a contract
  source) listing the payload types the endpoint mapping names (`EndpointMappingGenerator.GetJsonPayloadTypes`:
  JSON request bodies, response bodies including problems, and `HttpValidationProblemDetails` for every
  operation). Framework validation is a host choice, not a multipart-only feature; omitting its payload
  metadata can lose the error dictionary through a base `ProblemDetails` contract, or fail serialization
  with reflection disabled. The System.Text.Json generator names its files after the context's simple name and fails for every
  context of the compilation on a duplicate, so the name carries eight hex digits of the SHA-256 of
  `{RootNamespace}.{SpecName}`. Each entry has an explicit `TypeInfoPropertyName` derived from the full type
  name (SYSLIB1031 otherwise), except bare `System`/`System.Text.Json` types, which keep their simple name
  because the System.Text.Json generator derives the name of their built-in converter from it. Nullable
  reference payloads are named without the annotation, nullable value types keep it.
- JSON registration: the DI registration (a registration source) calls
  `ServiceCollectionExtensions.AddGeneratedJsonTypeInfoResolver`. It registers an `IConfigureOptions<JsonOptions>`
  at the start of the service collection, so it runs before every application configuration of the options
  whatever the call order, and inserts the context once before `DefaultJsonTypeInfoResolver`; resolvers the
  application prepends or wraps afterwards include it. A post-configuration appends the context when the
  application replaced the chain during ordinary configuration. Later application `PostConfigure<JsonOptions>`
  callbacks may replace or clear the chain again; MOA does not force its callback to run last. Additive
  configuration is supported, while destructive configuration must preserve or supply equivalent payload
  metadata. See the README's JSON configuration boundary. The single-phase orchestration emits neither, because the System.Text.Json
  generator could not see the context.
- Problem wrappers obtain a typed `JsonTypeInfo<TPayload>` from the configured HTTP JSON options and use
  the metadata-taking `WriteAsJsonAsync` overload. Schema publishing maps a `Delegate` handler that returns its
  file result (`MapGet(path, () => TypedResults.PhysicalFile(...))`). The runtime assembly's net10.0/net11.0
  targets build with the Request Delegate Generator (`EnableRequestDelegateGenerator=true` in
  `src/MinimalOpenAPI/MinimalOpenAPI.csproj`), which intercepts that call when the runtime assembly compiles, so the
  shipped binary contains a generated request delegate and applications need no RequestDelegateFactory compilation:
  this is a build-time dependency of the runtime assembly, not of consumers. Because the handler returns its
  result, endpoint filters registered through the descriptor's `RouteHandlerBuilder` can await `next` and inspect
  or replace the result (a `RequestDelegate` endpoint's filters would only see `EmptyHttpResult` after the file was
  written). ApiExplorer still describes the endpoint from the handler's `MethodInfo`. Neither path requires
  reflection-based endpoint or JSON generation.
- MOA027 is reported when the single-phase orchestration runs in a project that publishes with `PublishAot` or
  `PublishTrimmed` (an error: that deployment cannot run the generated endpoints) or that sets
  `EnableRequestDelegateGenerator=true` under JIT (a warning: the endpoints still run, built with reflection).
  MOA030 (error) is reported when a project publishes with `PublishAot` or `PublishTrimmed` but sets
  `EnableRequestDelegateGenerator=false` and generates endpoints. Ordinary JIT builds report neither, and neither
  is reported in design-time builds (`DesignTimeBuild=true`), where an IDE can host an older compiler than the
  command-line build.
- MinimalOpenAPI never enables the Request Delegate Generator. The SDK enables it (and its interceptor
  namespace) in a project that sets `PublishAot` or `PublishTrimmed`; a class library that maps endpoints for a
  native host sets `EnableRequestDelegateGenerator=true` itself, because interception happens in the compilation
  that contains the `Map*` calls and a host's `PublishAot` does not reach its references.

### 6.1 Collecting OpenAPI files

```csharp
context.AdditionalTextsProvider
    .Combine(context.AnalyzerConfigOptionsProvider)
    .Where(/* MinimalOpenApiFile == "true" */)
    .Select(/* read content + path */)
```

Only additional files explicitly tagged with `MinimalOpenApiFile=true` are
considered.  This avoids accidentally picking up other `AdditionalFiles` items.

### 6.2 Selecting a parser

`SelectParser(string path, string content)` builds an `OpenApiParserRequest` by
detecting the format and peeking the version, then iterates `_parsers` to find
the first parser whose `CanParse` returns `true`:

**Format detection** — from the file extension:

| Extension | `OpenApiFormat` |
|-----------|-----------------|
| `.yaml` / `.yml` | `Yaml` |
| `.json` | `Json` |
| anything else | `Unknown` |

**Version peek** — a lightweight regex scans the raw content for the top-level
`openapi` field (no full parse).  The result is a `Version?` (`null` when the
field is absent or unparseable).

Both values are bundled into an `OpenApiParserRequest(Format, Version?)` and
passed to each parser's `CanParse`.  The current parsers only check the format:

```csharp
// YamlOpenApiParser
public bool CanParse(OpenApiParserRequest request) => request.Format == OpenApiFormat.Yaml;

// JsonOpenApiParser
public bool CanParse(OpenApiParserRequest request) => request.Format == OpenApiFormat.Json;
```

A future version-targeted parser can additionally filter on the version:

```csharp
// Hypothetical parser for a future breaking-change version
public bool CanParse(OpenApiParserRequest request) =>
    request.Format == OpenApiFormat.Yaml && request.Version?.Major == 4;
```

If no parser returns `true`, `SelectParser` returns `null` and the generator
emits diagnostic **MOA005**.

### 6.3 Discovering user implementations

The generator scans every `ClassDeclarationSyntax` in the user's project to
find concrete (non-abstract) classes that inherit from a generated base class.
For each operation it looks for:

- A class whose base-type chain includes `<OperationId>Endpoint` → the handler
  implementation.
- A class whose base-type chain includes `<OperationId>EndpointConfigurationBase` →
  the optional configuration implementation.

Exactly one handler must exist (zero → **MOA001** warning; two or more →
**MOA002** error).  Zero or one configuration is allowed (two or more → **MOA003**
error).

A class library (`OutputType=Library`, read through the `OutputType` compiler-visible
property) does not report MOA001 for its own documents. Every document lists on its assembly
attribute the handler bases it leaves unimplemented and the configuration bases it implements
(`[assembly: MinimalOpenApiDocument(typeof(...), UnimplementedHandlers = ..., ImplementedConfigurations = ...)]`).

#### Implementations in referencing projects

Generated handler and configuration bases carry `[MinimalOpenApiHandlerBase]` /
`[MinimalOpenApiEndpointConfigurationBase]`. The class-discovery transform sorts each concrete
class's base chain: bases of this project's own documents are not in the compilation the generator
sees (they are error types, or types of this assembly) and are matched by name as above; bases that
are real symbols from another assembly and carry a marker are *referenced bases*.

For referenced bases, `ImplementationsGenerator` emits `MinimalOpenApi.Implementations.g.cs`:

- a public `{RootNamespace}.MinimalOpenApiImplementations` entry point whose idempotent
  `Register()` first calls every referenced document's `Register()` and then registers a
  `RegisterGeneratedServices` callback that replaces the document's registration
  (`RemoveAll<Base>` + `AddScoped<Base, Impl>` / `AddSingleton<ConfigBase, Impl>`); the document
  registers its fallback handler with `TryAddScoped`, so the order never matters;
- a module initializer calling it, and
  `[assembly: MinimalOpenApiImplementations(typeof(...), Handlers = ..., Configurations = ...)]`, so
  projects referencing this one call the entry point from their `MinimalOpenApiReferencedDocuments`
  initializer (after the document entry points) and know which bases it implements.

Endpoint mapping always resolves `{Operation}EndpointConfigurationBase` from DI at startup, so a
configuration implemented anywhere is applied.

The same output checks implementations across assemblies. For every base it counts this project's
classes, the referenced assemblies listing it in `MinimalOpenApiImplementations`, and the declaring
assembly when that assembly implements it itself. More than one → MOA002 (handlers) / MOA003
(configurations), reported by every project that contributes one and by the application. None
for a base the declaring assembly lists as unimplemented → MOA001, reported only by an
application (`OutputType` `Exe`/`WinExe`, `IsTestProject` not `true`), naming the declaring
library. Other libraries and test projects stay silent.

#### Generation layers

The `Generate` item metadata (`MinimalOpenApiGenerate`; `;` is forwarded as `|`) selects
`Contracts`, `Endpoints` or both (the default). Invalid values → MOA022.

- `Contracts` emits the DTOs and `[assembly: MinimalOpenApiContracts(specName, contractsNamespace, documentHash)]`.
  The hash covers the document content (line endings normalised) and the effective
  `ReadWriteSchemaHandling`, the inputs that shape the contract types.
- `Endpoints` emits everything else. Without `Contracts` it uses the contracts namespace of the
  referenced `MinimalOpenApiContracts` attribute with the same hash (the spec name breaks ties).
  None or several → MOA020; none with that hash but one with the same spec name → MOA021. The
  handler bases and endpoint mapping take the contracts namespace as a parameter, so the generated
  code refers to the referenced DTOs.

### 6.4 Generated files

For a spec with `n` operations the generator emits `2n + 3` source files:

**Per-operation (emitted for every operation):**

| File | Purpose |
|------|---------|
| `MinimalOpenApi.<Id>Endpoint.g.cs` | Abstract handler base class with a `virtual HandleAsync(…)` method typed to the operation's parameters and `Results<T…>` return type. |
| `MinimalOpenApi.<Id>EndpointConfigurationBase.g.cs` | Abstract configuration base class with an abstract `Configure(RouteHandlerBuilder)` method. |

**Shared (one per document):**

| File | Purpose |
|------|---------|
| `MinimalOpenApi.Dtos.g.cs` | One `sealed record` per `components/schemas` object. Properties are typed using `TypeMapper.MapSchema`. Required properties get non-nullable types with default values; optional properties get nullable types. |
| `MinimalOpenApi.DependencyInjection.g.cs` | `AddGeneratedEndpoints(IServiceCollection)` extension method that registers each handler (as `services.AddScoped<Base, Impl>()`) and each configuration (as `services.AddSingleton<Base, Impl>()`). Also contains `MinimalOpenApiModuleInitializer` which uses `[ModuleInitializer]` to call both `ServiceCollectionExtensions.RegisterGeneratedServices` AND `ServiceCollectionExtensions.RegisterEndpointMapping` the moment the assembly is loaded. |
| `MinimalOpenApi.EndpointMapping.g.cs` | **Internal** `MinimalOpenApiGeneratedEndpointRouteBuilderExtensions` class with an `internal static MapEndpoints(IEndpointRouteBuilder, string?)` method. Each route is mapped using `group.MapGet/Post/Put/…` with a static lambda that resolves the handler from DI, calls `handler.HandleAsync(…)`, and applies `.WithName`, `.WithSummary`, `.WithDescription`, `.WithTags`, and `.Produces<T>` metadata from the OpenAPI spec. The public entry point is the runtime's `MapMinimalOpenApiEndpoints`; this class is an internal implementation detail registered via the callback in §4.2. |
| `MinimalOpenApi.MappedForms.g.cs` | Only for multipart forms with fields of mapped components (registration kind, regular phase). Implements the `partial` methods of `MinimalOpenApiGeneratedEndpointRouteBuilderExtensions` that construct the mapped CLR types field by field, or map the operation with the framework's complex form mapper when they cannot be constructed (see "Multipart" in §7, MOA029). |

All generated types carry `[ExcludeFromCodeCoverage]` and `[GeneratedCode]`
attributes to prevent them from appearing in coverage reports.

### 6.5 Handler base class pattern

```csharp
// generated
public class GetTodoEndpointBase
{
    public virtual Task<Results<Ok<Todo>, NotFound>> HandleAsync(
        Guid id,
        CancellationToken cancellationToken)
        => throw new NotImplementedException(…);
}

// user-written
public sealed class GetTodoEndpoint : GetTodoEndpointBase
{
    public override Task<Results<Ok<Todo>, NotFound>> HandleAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        // business logic here
    }
}
```

The handler is a plain class registered with `AddScoped`.  ASP.NET Core's
minimal-API parameter binding injects it directly into the lambda, so no
middleware or action filter machinery is involved.

### 6.6 Endpoint configuration pattern (optional)

For every operation, the generator also emits a configuration base:

```csharp
// generated
public abstract class GetTodoEndpointConfigurationBase
{
    public abstract void Configure(RouteHandlerBuilder endpoint);
}

// optional user-written
public sealed class GetTodoEndpointConfiguration : GetTodoEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint)
        => endpoint.RequireAuthorization();
}
```

If a concrete configuration is found, it is registered as a singleton and called
during `MapMinimalOpenApiEndpoints` after all contract-derived metadata has been
applied. This makes application configuration the final endpoint configuration layer.
If none exists, the configuration lookup is simply skipped.

---

## 7. Type mapping (`TypeMapper`)

`TypeMapper` converts OpenAPI concepts to C# identifiers and types.

| OpenAPI type + format | C# type |
|-----------------------|---------|
| `string` | `string` |
| `string` + `uuid` | `global::System.Guid` |
| `string` + `date-time` | `global::System.DateTimeOffset` |
| `string` + `date` | `global::System.DateOnly` |
| `integer` | `int` |
| `integer` + `int64` | `long` |
| `number` | `double` |
| `number` + `float` | `float` |
| `boolean` | `bool` |
| `array` | `<itemType>[]` |
| schema with `enum` values | C# `enum` read and written with its generated codec (see below) |
| `$ref` | the referenced schema name, fully qualified with the contracts namespace |
| `object` + `additionalProperties: { primitive/array schema }` | `global::System.Collections.Generic.Dictionary<string, T>` where `T` is the mapped value type |
| `object` + `additionalProperties: { inline object schema }` | `global::System.Collections.Generic.Dictionary<string, TValue>` where `TValue` is a generated record (see below) |
| `object` + `additionalProperties: true` + `properties: …` | record with named properties + `[JsonExtensionData] Dictionary<string, JsonElement>? Extensions` |

**`enum` schemas**

A schema with an `enum` list generates a C# `enum`.  Top-level component schemas
produce a named enum in the `Contracts` namespace.  Inline enum schemas on object
properties produce a derived enum named `{ContainingSchema}{PascalCase(PropertyName)}`
(e.g. `Product.category` → `ProductCategory`).  Inline enum *parameters* and inline enum fields of
operation-local schemas remain `string`.  The wire format is described in
[Generated enums](enums.md); how it is generated is below.

`[ExcludeFromCodeCoverage]` is intentionally not placed on `enum` declarations
because C# only allows that attribute on `class`, `struct`, `constructor`,
`method`, `property`, `indexer`, and `event` declarations.  Only
`[GeneratedCode]` is emitted before enum declarations.

**`additionalProperties` with an inline object value type**

When `additionalProperties` is itself an inline object schema the generator emits a
dedicated named record for the value type:

- **Component schemas** — the value record is emitted as a top-level type in the
  `Contracts` namespace and named `{SchemaName}{PropertyName}Value`.
  For example, `additionalProperties` on `Todo.metadata` produces a
  `TodoMetadataValue` record and types the property as
  `Dictionary<string, TodoMetadataValue>`.

- **Inline request / response schemas** — the value record is emitted as a
  sibling nested type inside the handler base class and named
  `{InlineTypeName}{PropertyName}Value`.
  For example, a `labels` dict property on an inline `Request` schema produces a
  `RequestLabelsValue` nested record and types the property as
  `Dictionary<string, RequestLabelsValue>`.

Value records are always emitted *before* the record that references them so that
the generated file is a valid single-pass compilation unit.

**Nullability**: a type is made nullable (`?`) when the OpenAPI schema has
`nullable: true` (or an OpenAPI 3.1 `"null"` type) or when the property is not listed in
the parent schema's `required` array. For a `$ref` property, the referenced component's
nullability counts too, following chains of references, so a required property that
references a `nullable: true` component is nullable and not `required` in C#. Nullable
properties are never emitted with the C# `required` modifier.

**Existing CLR types (`<MinimalOpenApiType>`)**: an item maps a named component schema of one
document to an existing CLR type, given by its metadata name:

```xml
<MinimalOpenApiType Include="GameContextId" ClrType="ArtisanLogbook.History.GameContext" />
```

Items are forwarded like `<MinimalOpenApiHandler>` items, as empty intermediate additional files
with compiler-visible `Include`, `OpenApiFile` and `ClrType` metadata, and are bound to documents
the same way (`OpenApiFile` matches the `<OpenApi>` item path; optional with a single document).
`ClrTypeMappingResolver` resolves `ClrType` against the compilation and its references with
`GetTypesByMetadataName`, keeping accessible types and preferring one declared in the project; the
result is an equatable pipeline value, so it is recomputed but not regenerated on unrelated edits.
`SchemaDirectionalityAnalysis` carries the mappings of its document and `SchemaReferenceResolver`
returns them before anything else, so a `$ref` to a mapped component is the mapped type in every
scope and everywhere schemas are mapped, with usage-site nullability (`Nullable<T>` for value
types). Mapped components generate no DTO or enum. MinimalOpenAPI does not check that the type
matches the schema: ASP.NET Core binds it through its own `TryParse`/`IParsable<T>`, System.Text.Json
serializes it through its converters, and no schema-derived validation is emitted for it. Path
parameters of a mapped type get no route constraint. Invalid items → MOA023, unresolvable types →
MOA024.

A mapped component is opaque to the rest of the generator:

- **Directionality**: the readOnly/writeOnly analysis and the request/response scope traversal run
  over the components with the mapped ones removed. A mapped component has no `Request`/`Response`
  variants, its readOnly/writeOnly properties do not make the schemas referencing it directional,
  and the traversal does not look into it. Directional generation of unmapped schemas is otherwise
  unchanged.
- **`allOf`**: flattening still inlines the properties of a mapped component into an unmapped
  composed schema (it does not inherit from the CLR type); a mapped composed schema generates nothing.
- **Inline descendants**: the inline nested objects and enums of a mapped component are not generated.
- **Multipart**: a form field referencing a mapped object is bound as the mapped type instead of a
  nested form record built from the component's properties, and an array of a mapped type is not an
  unsupported shape (MOA011). The required-field check only checks that the field is present.
- **Generation layers**: mappings belong to the `Contracts` layer. Its `MinimalOpenApiContracts`
  attribute lists them (`MappedSchemas` / `MappedTypes`), and a project generating only `Endpoints`
  for the document uses them instead of its own; `<MinimalOpenApiType>` items for an
  `Endpoints`-only document → MOA023. The document hash is unchanged, because the mappings travel
  with the contracts.

**Named scalar, array and dictionary components**: only enum and object-like component
schemas generate C# types. A component that is a scalar (`GameContextId: { type: string }`),
an array (`TagList: { type: array, ... }`) or a pure dictionary generates none, and a `$ref` to
it maps to the C# type of the component's own schema (`string`, `string[]`,
`Dictionary<string, T>`), in the same request/response scope, wherever schemas are mapped:
properties, parameters, request bodies, typed results, array items, dictionary values and
multipart fields. A component that only references another component follows the reference.
`DtoGenerator.GeneratesType` decides which components generate a type, and
`SchemaReferenceResolver` (handed out per scope by `SchemaDirectionalityAnalysis`) gives
`MapSchema` either the generated type name or the aliased schema. An alias that contains
itself (for example an array of itself) maps its recursive part to `JsonElement`.

**Route constraints**: path parameters are given inline ASP.NET Core type
constraints (e.g. `{id:guid}`, `{page:int}`) to ensure proper route matching
and automatic 400 responses for invalid values.

**Return type**: `BuildReturnType` collects effective handler responses (all declared
responses by default), maps each to its result type, and deduplicates by CLR type
while retaining the first occurrence in OpenAPI declaration order. One type is
returned directly; two to six use a flat ASP.NET Core `Results<T1, …>` union.
Seven or more use recursive tail nesting: the outer `Results<>` holds the first
five alternatives and a sixth `Results<>` for the remaining alternatives.
Thus adding a seventh effective type changes the handler signature from
`Results<A, B, C, D, E, F>` to `Results<A, B, C, D, E, Results<F, G>>`.
Returning a tail alternative may require first converting it explicitly to
the inner `Results<>`, then returning that union as the outer result. Filtering
infrastructure-produced responses can reduce the effective handler union without
altering the declared endpoint response metadata; handler-produced responses
must remain in the union.

**Response media types**: each response selects one media type: `application/json`
first, then `application/problem+json`, then the first binary/file media type in
document order. Binary/file media types are `application/octet-stream`,
`application/pdf`, `image/*`, `audio/*` and `video/*`, plus any other non-JSON,
non-multipart media type whose schema is `type: string, format: binary`.
`application/problem+json` responses generate a nested `<Status>Problem` wrapper;
binary/file responses generate a nested `<Status>File` wrapper (for example `OkFile`,
`CreatedFile`, `Status206File`). A file wrapper implements `IResult`,
`IStatusCodeHttpResult`, `IContentTypeHttpResult` and `IFileHttpResult`, accepts a
`Stream` or `byte[]` plus an optional download name, `Last-Modified`, `ETag` and range
processing flag, sets the declared status code and delegates to the built-in
ASP.NET Core stream or file-content result. A concrete media type is fixed by the
wrapper; a wildcard media type (`image/*`, `*/*`) requires a concrete `contentType`
argument that the wrapper validates against the declared pattern. Endpoint metadata
records the media type of concrete file responses only, because ASP.NET Core
response metadata rejects wildcard content types. A response whose declared media
types are all unsupported is generated without a body and reports MOA018.

**Naming conventions**:

- `NormalizeSchemaTypeName` — converts an OpenAPI component schema name to a valid C#
  PascalCase identifier.  All characters that are not ASCII letters or digits are treated
  as word separators; each segment's first letter is uppercased; names that begin with a
  digit are prefixed with `Value`; the empty result returns `null` (→ MOA013).
  Examples: `Billing.InvoiceStatus` → `BillingInvoiceStatus`, `123-invoice` → `Value123Invoice`,
  `class` → `Class`.
- `SchemaNameMap` — a pre-computed, document-level mapping from original OpenAPI schema names to
  normalised C# type names, built once per document before any code emission.  Used by every
  generator path so that name normalisation is never duplicated.  Also collects collision groups
  (two different OpenAPI names normalising to the same C# name → MOA012) and unnormalisable
  names (no identifier characters at all → MOA013).
- `ToPascalCase` — handles snake_case, kebab-case, camelCase, and PascalCase inputs.
  Used for handler class names, DTO property names, nested record names, and enum member names.
- `ToCamelCase` — first letter lowercased.  Used for C# parameter names in
  lambdas and `HandleAsync` signatures.
- `HandlerClassName(operationId)` → `<PascalCase(operationId)>EndpointBase`
- `EndpointConfigurationBaseClassName(operationId)` → `<PascalCase(operationId)>EndpointConfigurationBase`

---

### Schema unions

The JSON and YAML parsers preserve the composition keyword, alternative order and references. `SchemaUnionAnalysis` validates CLR representability and assigns names to inline unions by their component or operation and schema position. The DTO emitter, handler emitter and endpoint mapper resolve the same definitions in each direction. Typical inline names use a `Union` suffix; inline object alternatives are emitted as `Case1`, `Case2`, etc. The `allOf` flattener preserves union schema identity for name resolution and rejects conflicting definitions involving a union rather than dropping the union shape.

The DTO emitter uses System.Text.Json 11 union metadata and either default scalar selection, the structural classifier or an authored-discriminator classifier; unions with a generated enum case use a generated classifier (below). The classifier selects a CLR case; it is not a JSON Schema evaluator. HTTP status unions still use ASP.NET Core `Results<>`. The emitter supplies compiler marker polyfills once per consumer compilation when emitting union types for .NET 10; it does not add a runtime JSON package dependency to ordinary consumers.

### Generated enums and their codecs

The wire format of generated enums ([Generated enums](enums.md)) has one source of truth: a codec the
generator emits for each enum, from its authored values.

**Model.** `EnumCodecModel` resolves, at generation time, the members (one per distinct authored value;
an identifier already taken by an earlier member gets the smallest free numeric suffix, so enums that
compiled before keep their members), the exact spellings in precedence order (authored values, then
C# names no authored value spells), the C# names shadowed by another member's authored value, and the
case-insensitive groups of the ASCII spellings, each identifying one member or none (ambiguous). It also
decides whether text with surrounding white space is retried (not when an authored value has such
white space).

**Codec.** `EnumCodecEmitter` writes one `public sealed class {Enum}Codec : IEnumCodec<{Enum}>` per enum
into a per-document `public static class MinimalOpenApiEnumCodecs` in the contracts namespace (MOA014 if
a schema has that name), hidden with `[EditorBrowsable(Never)]`. Parsing is switches over
`ReadOnlySpan<char>` and ordinal comparisons; formatting is a switch to string and to UTF-8 (`"…"u8`)
literals. No reflection, lookup tables, `Enum.TryParse` or `Enum.ToString` are used. Method sizes are
bounded so the JIT optimizes every method (a switch over hundreds of spellings is compiled with
"MinOpts"): above 64 exact spellings parsing switches by text length first, a length with more than 64
spellings is split into ordinally sorted parts selected by binary search, and formatting is split by
value range above 256 members. Case-insensitive matching:

- a length whose spellings are all ASCII uses the generation-time groups: up to 8 candidates are
  compared one by one with `OrdinalIgnoreCase`, more are matched by upper-casing the text into a stack
  buffer and switching. `OrdinalIgnoreCase` never equates a non-ASCII character with an ASCII one (a
  test checks this on every supported runtime), so text with non-ASCII characters is rejected there;
- a length with any non-ASCII spelling compares every spelling at run time and accepts the text only
  when the matches belong to one member, so the result follows the runtime's casing tables rather than
  those of the compiler host (which may be .NET Framework in Visual Studio).

**Runtime.** `MinimalOpenAPI.Enums` (in the runtime assembly) holds the reusable, reflection-free pieces
the generated code uses through the codec's static abstract members: `CodecEnumJsonConverter<TEnum,
TCodec>` (the enum's `[JsonConverter]`; reads strings and property names, rejects numbers, writes UTF-8
so the writer's encoder escapes it, throws for undefined values), `EnumParameter<TEnum, TCodec>` and
`OptionalEnumParameter<TEnum, TCodec>` (`IParsable<T>` binding adapters) and `EnumCodec` helpers.
Every member also carries `[JsonStringEnumMemberName]` for application-registered
`JsonStringEnumConverter`s, except values with surrounding white space, which that converter rejects.

**Unions.** A union with a generated enum case (other than a discriminator union) gets a
`{Union}JsonClassifier`. With several object cases it builds `JsonUnionTypeStructuralClassifier` over a
copy of the options with `JsonStringEnumConverter<TEnum>(null, allowIntegerValues: false)` inserted for
the enum, so the native classifier sees a strings-only case; the copy only classifies. Otherwise it is a
token-kind switch. Discriminator classifiers match the exact mapping keys, then (for generated enum
discriminator properties, recorded as `UnionDiscriminatorMapping.EnumMember`) the discriminator enums'
codecs, rejecting a spelling of several cases. Each classifier calls `EnumCodec.UsesCodecConverter`
(type metadata, trim/AOT safe) and, when the application replaced the enum's converter, classifies as
System.Text.Json does for it.

**Binding.** `EnumBindingEmitter` plans, per operation, the inputs whose C# type is a generated enum or an
array of one: path parameters bind the adapter, which converts implicitly to the enum (lifted for nullable
adapters; arrays are projected with `EnumParameter.Unwrap`); the `[AsParameters]` record is bound
through a binding model in `MinimalOpenApiEndpointBindings.{Operation}EndpointBinding` (see Validation below),
that mirrors names, binding attributes, defaults, validation attributes and `required` members and
implements `IHandlerArgument<T>` to project to the handler's record. Operations without enum inputs or
multipart bodies are mapped as before. Endpoint filters and `IParameterBindingMetadata` observe the
binding types; `GetHandlerArgument<T>` returns the handler's view.

**Multipart.** `MultipartFormBinding` normally binds a `multipart/form-data` body field by field, so that
ASP.NET Core (the runtime binder or the Request Delegate Generator) performs every conversion and the
generator never needs its reflection-based complex form mapper (RDG003). The mapping binds an
`[AsParameters]` binding model, `MinimalOpenApiEndpointBindings.{Operation}EndpointBinding.Request`, with one
nullable `[FromForm(Name = "<authored dotted name>")]` property per scalar, enum, array and file leaf (nested
objects flattened), each with the leaf's validation attributes, plus the `IFormCollection`. The form is read directly only where the framework cannot
bind consistently: string arrays (.NET 10's runtime binder fails on `string[]` form fields), file lists
(a named `IFormFileCollection` binds every file, `IReadOnlyList<IFormFile>` is RDG003) and field
presence (an absent array binds as empty; nested objects have no binding of their own). Enum fields bind
`OptionalEnumParameter` adapters (nullable, so a missing field stays optional) and enum arrays
`EnumParameter` arrays. The model implements `IHandlerArgument<Request>` and reconstructs the handler's
unchanged `Request` record, including nested records only when the form contains their fields.

**Mapped components in forms.** A field referencing a component mapped through `<MinimalOpenApiType>`
is a `MappedNode` when its schema can be bound field by field: an object whose properties are scalars,
enums, strings, files, arrays of those or other such mapped components, or a primitive collection.
The early (contract) phase cannot inspect the consumer's CLR type: with pre-compilation output it is
not even bound yet. So the binding model gets the node's leaves as `[FromForm]` properties and, per
node, a cached `internal T ConstructX()` method that calls an `internal static partial` method of the
`partial` `MinimalOpenApiGeneratedEndpointRouteBuilderExtensions` class. The regular phase (with
registration) inspects each mapped type (`ClrConstructionShape`: accessible constructors, members and
how they can be written, `Add` methods, array element) from the type mappings of the project and of
referenced Contracts layers, and `MappedFormConstruction` plans the construction: the parameterless
constructor or the single constructor whose parameters all match fields by name; required and
`init`-only members in the initializer; settable optional members assigned only when present, so
initializers keep their values; collections through `Add` or as arrays. Top-level nodes are public
get-only properties of the binding model, so `AddValidation()` validates the consumer type's own
attributes under its CLR name.

A mapped type implementing `IMinimalOpenApiFactory<TSelf, TInput>` (with `TSelf` the type itself) is
created by its factory instead. `GenerateFactoryInputs` emits `{Schema}FactoryInput` (registration kind,
Contracts namespace, in the project that declares the mapping; an Endpoints layer uses its Contracts
layer's input) from the inline object schema, when the type implements the interface with the input of
this document's Contracts namespace (an input of another namespace is a mismatch, not a collision); a
name taken by a generated schema type is `MOA014` and a fallback. A schema with an inline `oneOf`/`anyOf`
property generates no input (the union has no type of its own there) and the form falls back. The construction method calls a private generic `CreateWithFactory<TSelf, TInput>` helper, so
explicit static implementations work. Of several implementations of the interface, the one whose input is
the generated record (exactly) or the item array (the exact array type first, then an interface it
implements) is used; none or several is a fallback. A primitive collection's factory receives the item
array.

A mapped node is never constructed without the properties its schema requires: each node's presence
check also calls an `internal static partial bool CanConstruct…` method (regular phase; `false` for a
fallback form), used by the validated
property, by nested nodes and by `IHandlerArgument<Request>.ToHandlerArgument()`, so an application
filter reading the argument before MinimalOpenAPI's filter does not trigger construction. The guard is
the presence of the required properties and the wire checks of the required-field filter, reused rather
than duplicated as validation: no empty value of a leaf that does not accept one, a single value of a
single-valued leaf, and, recursively, no present nested node (optional or not) that cannot be
constructed itself; an absent optional node is valid. So the construction, or a factory, never sees a
value the filter rejects. The
required-field filter itself (early phase) reports, when the form contains a node, its missing
required properties by authored path, recursing into nested nodes, as for generated records. A
node's binding-model names (validated property, `Construct…` method, cache field and its state) are
reserved together, so authored field names cannot collide with them.

The conventional plan only emits calls it can write exactly: constructors with by-reference
parameters, `Add` methods that are generic or take the item by reference, collections with `required`
members (unless the parameterless constructor is `[SetsRequiredMembers]`), and optional fields of C#
`required` members (assigning them would discard their initializer) fall back; keyword member names are
escaped, and constructor defaults are emitted as suffixed literals or framework constants (`double.NaN`,
`decimal.MaxValue` as `...M`). Discovery records the members that `value.Name` and `value.Add(item)`
bind to: a base member hidden by a derived member of another kind (a method, a static member, a nested
type; a non-method `Add`) is not used, so the plan falls back instead of emitting code that does not
compile. An absent optional nested node assigned to a non-nullable member is typed (`(T?)null`), so a
mapped struct compiles. A mapped array of files is not a node (complex binding).

When the plan fails (the reason is recorded in a comment of `*.MappedForms.g.cs`), or the form contains
a shape that cannot be bound field by field (arrays of objects, dictionaries, `allOf`), the form is
bound by the framework's complex form mapper through a second, `Runtime`-prefixed binding model with
the previous behaviour (CLR member names, a required mapped field present when the mapper created it).
The endpoint mapping calls `UseRuntimeBinding{Operation}()` and, if it is true,
`MapWithRuntimeBinding{Operation}(group)`, both implemented in the regular phase. The Request Delegate
Generator therefore never sees the complex `[FromForm]` parameter (no `RDG003`). Neither does the
validation generator, so that is done only when the Request Delegate Generator runs in the compilation
(`EnableRequestDelegateGenerator`, `PublishAot`, or MinimalOpenAPI's library integration): otherwise
(`Orchestration.MapsRuntimeFormsEarly`) the complex mapping is emitted inline in the early phase
(`UseRuntimeBinding{Operation}() ? group.MapX(complex) : group.MapX(field by field)`), where
`AddValidation()` sees and validates it as before work package D, and `MapWithRuntimeBinding…` is not
declared; a project that sets
`PublishAot` or `PublishTrimmed` fails with MOA029 (an error) instead, and a class library appends the operations
to its `NativeAotLimitation` (MOA028 in the application). A two-phase JIT build in which the Request
Delegate Generator runs (`Orchestration.HidesRuntimeFormsFromValidation`) reports MOA029 as a warning, with a separate
message: the operation runs, but `AddValidation()` does not validate it. The required-field filter checks the
binding model that is actually used. Complex objects inside `[AsParameters]` can crash
`RequestDelegateFactory`, which is why the runtime model is a single `[FromForm]` parameter.

A member type the compilation does not contain yet (a generated enum, without pre-compilation output)
is compared by simple name; a wrong match fails to compile rather than binding silently.

Leaves are keyed by their dotted wire path, because a nested record can be shared by several fields
(the inline object of a component referenced under two names), and each occurrence binds its own values.

The required-field check rejects missing required fields (validation
problem, keys are the authored dotted names), empty values of fields that cannot be empty (the Request
Delegate Generator binds an empty value of a nullable parameter as `null` without parsing it; the runtime
binder rejects it) and repeated values of single-valued fields that are not strings (the framework joins
them with commas before parsing, so `1` and `2` would bind a `double` as `12`). It is always an endpoint
filter, whether or not the application calls `AddValidation()`: it runs after parameter binding (a form
that cannot be read or parsed is rejected by the binder first) and after route-group filters added by the
application; filters added in an operation's `Configure` run after it, as they are added later. This
matches a handwritten endpoint whose own filter is added at mapping time. ASP.NET Core inserts its validation filter ahead of all endpoint
filters, so with `AddValidation()` validation errors may be reported before missing required fields;
exact precedence is not part of the contract, only that the request is rejected with a validation
problem before the handler runs. The handler is invoked with `ToHandlerArgument()`. Each multipart
endpoint also gets a `Finally` convention, wrapping the built request delegate, that answers a failed
antiforgery validation with `400 Bad Request` (or a `BadHttpRequestException` with `ThrowOnBadRequest`),
because the Request Delegate Generator answers it with a 500 (dotnet/aspnetcore#58441). The convention
wraps whichever delegate was built, so the mapping is still intercepted by the generator.

**Validation.** ASP.NET Core's validation generator (`AddValidation()`) validates the types it finds in the
parameters of endpoints mapped in its compilation, which, with two-phase generation, includes the generated
mapping. It validates the binding models, not the handler's records, so they carry the generated data
annotations. They are public and `[EditorBrowsable(Never)]`, in a public static container
`{Namespace}.Endpoints.MinimalOpenApiEndpointBindings` next to the internal mapping class: the .NET 10
validation generator skips internal `[AsParameters]` types that the .NET 11 one validates, and generated
accessibility must not depend on the SDK, target framework or generation path. They implement
`IHandlerArgument<T>` explicitly and are never reachable from handler signatures. Constrained multipart
arrays are validated through get-only, presence-aware projections, which `[AsParameters]` ignores and
the validation generator validates. Numeric and enum arrays bind through separate, unannotated storage
properties; their projected values are null when absent. String arrays are read from the form, and an
absent file list is null for validation (handlers still receive the existing empty file list). This keeps
`minItems` from making optional fields required. Binding failures are answered first (with the runtime
binder, a failed enum binding still runs the filters before its 400), then the validation filter, then
application filters and the required-field filter (see above), as for a handwritten endpoint.
Endpoints mapped in another
project, such as a class library, are not seen by the host's validation generator, so the host's
`AddValidation()` alone does not validate them. Single-phase generation is not validated either way.

**Validation registration.** The registration is framework-specific. On .NET 11 and later, the
pre-compilation output of every compilation that generates endpoints contains one
`MinimalOpenApi/ValidationRegistration.g.cs`, guarded by `#if NET11_0_OR_GREATER`: an internal class whose
`[ModuleInitializer]` registers `services => services.AddValidation()` through `RegisterGeneratedServices`, so
`AddMinimalOpenApi()` runs it. Because the call is emitted before compilation, ASP.NET Core's validation
generator sees and intercepts it with that assembly's own resolver; a call inside the precompiled MinimalOpenAPI
runtime would not be equivalent. It is emitted once per compilation, not per document, and the module initializer
runs once per assembly; a referenced library's initializer runs when the host's generated code registers that
library's documents. Explicit consumer calls stay harmless (several call sites per project are supported by the
.NET 11 validation generator). On .NET 10 the block compiles to nothing: a second call site fails the .NET 10
validation generator with CS8785, so registration stays explicit, one `AddValidation()` per endpoint-mapping
project (in a library, an extension method the host calls, for example `AddCatalogValidation()`).

`MinimalOpenApiValidationRegistration` (a `CompilerVisibleProperty`, read into `Orchestration.ValidationRegistration`)
set to `false` omits the registration source in that compilation; any other value or none keeps it. Nothing else
changes: validation attributes and the `RequestValidationScanner` diagnostics are the same, and an explicit
`AddValidation()` call in the project is intercepted as usual. Because the registration is per compilation, the
property is assembly-local: a host that sets it still runs the module initializers of referenced libraries that
did not, and each library opts out in its own project.

The regular phase finds `AddValidation()` call sites semantically (invocations binding to
`ValidationServiceCollectionExtensions.AddValidation` in the project's own sources) and, with
`RequestValidationScanner`, whether the endpoint-generating documents have request inputs carrying generated
validation attributes (JSON and multipart bodies with the schemas they reach, query and header parameters; not
path parameters, read-only properties, response-only schemas or array items). On .NET 10 it reports MOA031 when
there are such inputs but no call site, and MOA032 for several call sites; with single-phase generation it reports
MOA033 when the project calls `AddValidation()` but the generated endpoints, invisible to the validation generator,
have such inputs. A detected call site does not prove that the application runs it.

For every `integer` schema, both parsers retain `MinimumLiteral` and `MaximumLiteral` alongside the existing
`double?` model properties. Schema cloning preserves these literals, and `allOf` conflict checks compare
their exact integral bounds rather than rounded doubles alone. One calculation serves both integral CLR
representations: generation rounds lower bounds up and upper bounds down using decimal digits/exponents and
bounded `BigInteger` arithmetic, then intersects the result with the range of the generated CLR type (`int`
for `int32` or no format, `long` for `int64`). An `int64` range emits the runtime `Int64RangeAttribute`, whose
validation compares boxed `long` values directly, so ASP.NET Core's generated validation remains trim/AOT-safe
at 2^53 and the signed 64-bit limits. A non-empty `int` range emits the built-in, trimming-safe
`Range(int, int)`; fractional bounds are no longer truncated toward zero (`minimum: 1.5` rejects `1`). An empty
intersection, for either type, emits `Int64RangeAttribute(long.MaxValue, long.MinValue)`, which rejects every
supplied `int` or `long` but accepts null, preserving optionality.
Existing `Minimum`/`Maximum` accessors remain unchanged for parser consumers; custom parsers should also
populate the literal properties to preserve authored precision.

String length annotations use `StringLength`, including one-sided constraints. Collection counts use
the editor-hidden runtime `CollectionLengthAttribute`, which reads `ICollection.Count` for generated
arrays and `IReadOnlyCollection<IFormFile>.Count` for multipart file lists. It is intentionally not a
reflective validator of arbitrary consumer-owned Count properties. Mapped values remain opaque.
The framework still owns validation, ordering and problem responses; only the emitted attributes change.
No trimming/AOT diagnostic is suppressed, and presence-aware optional collection projections are unchanged.

JSON request bodies are bound with an explicit `[FromBody]`, so scalar bodies (enums, strings, numbers)
are read from the body and not inferred from the route or query string.

## 8. Diagnostics

| Code | Severity | Trigger |
|------|----------|---------|
| **MOA001** | Warning | No concrete class inheriting from a generated handler base was found in the project.  The app will compile but `HandleAsync` will throw `NotImplementedException` at runtime. A class library defers it to the application that references it, which also counts implementations in other projects (§6.3). |
| **MOA002** | Error | Two or more classes inherit from the same generated handler base, in this project or across referenced projects (§6.3).  Exactly one implementation is required. |
| **MOA003** | Error | Two or more classes inherit from the same generated configuration base, in this project or across referenced projects.  At most one is allowed. |
| **MOA004** | Error | The OpenAPI file could not be parsed (YAML syntax error, etc.). |
| **MOA005** | Error | The `<OpenApi>` item has a file extension the generator does not recognise (only `.yaml`, `.yml`, and `.json` are supported). |
| **MOA006** | Warning | The `openapi` version field is absent or contains a value the generator cannot parse as a `System.Version`.  The spec is still processed; generation continues. |
| **MOA007** | Warning | Two `allOf` branches define incompatible types for the same property.  The property falls back to `JsonElement`. |
| **MOA008** | Error | A parameter `$ref` in an operation could not be resolved. |
| **MOA009** | Error | Two or more OpenAPI files resolve to the same spec name. |
| **MOA010** | Error | The `ReadWriteSchemaHandling` item metadata contains an unsupported value. |
| **MOA011** | Error | A `multipart/form-data` property has a shape that cannot be bound via ASP.NET Core form binding. |
| **MOA012** | Error | Two or more schema names normalise to the same generated C# type name.  Rename one of the conflicting schemas in the spec.  Code generation is aborted for this document when a collision is detected. |
| **MOA013** | Error | A schema name consists entirely of separator characters (e.g. `...`) and cannot be normalised to any valid C# identifier.  Rename the schema. |
| **MOA014** | Error | A generated request/response variant or inline-derived object or enum name conflicts with another generated contract symbol. Rename one of the schemas or properties so every generated C# type name is unique. |
| **MOA015** | Error | Handler response configuration names an unknown contract, missing operation, undeclared response, or malformed HTTP status code. |
| **MOA016** | Error | Two or more operations in one OpenAPI document share an `operationId`; generation is aborted for that document. |
| **MOA017** | Error | A schema `$ref` is unresolved or unsupported. MinimalOpenAPI currently supports only local `#/components/schemas/{name}` references; generation is aborted for that document. |
| **MOA018** | Warning | A response declares content, but none of its media types is supported (for example `text/plain`, `text/csv` without a binary schema, or `application/xml`). The generated handler result and endpoint metadata describe the response without a body. |
| **MOA019** | Error | A response `$ref` is unresolved or unsupported. Local `#/components/responses/{name}` references, including chains of them, are resolved by the parsers and generate the same code as the inline response; external, missing and cyclic references abort generation for that document. |
| **MOA020** | Error | A document generates only `Endpoints`, but no referenced assembly (or more than one) generates its `Contracts`. |
| **MOA021** | Error | The referenced `Contracts` of the document were generated from a different version of the document or with a different `ReadWriteSchemaHandling`. |
| **MOA022** | Error | The `Generate` metadata of an `<OpenApi>` item is not `Contracts`, `Endpoints`, or both. |
| **MOA023** | Error | A `<MinimalOpenApiType>` item is invalid: missing `Include` or `ClrType`, an `OpenApiFile` that matches no `<OpenApi>` item, no `OpenApiFile` while several documents are configured, an `Include` that is not a component schema of the document, or the same schema mapped more than once. Invalid and duplicate items map nothing. |
| **MOA024** | Error | The `ClrType` of a `<MinimalOpenApiType>` item cannot be resolved: not found, not accessible from the project, declared in several referenced assemblies, or generic. The schema keeps its generated type. |
| **MOA025** | Error | A schema union cannot be safely represented or bound. The diagnostic names the schema or operation path and explains the unsupported shape; generation is aborted for that document. |
| **MOA026** | Error | A document would generate schema unions, but the consumer compilation does not reference the System.Text.Json union API. Generation is aborted for that document. |
| **MOA027** | Error / Warning | The generator runs the single-phase orchestration (the compiler has no pre-compilation source output, or `MinimalOpenApiPreCompilation=false`), so other source generators cannot see the generated endpoints and contracts (§6, Orchestrations). An error when the project publishes with `PublishAot` or `PublishTrimmed`; a warning when a JIT project sets `EnableRequestDelegateGenerator=true`. Not reported for other JIT builds or in design-time builds. |
| **MOA028** | Error | The project sets `PublishAot` or `PublishTrimmed` and references a class library whose generated endpoints are not intercepted by the Request Delegate Generator: the library was generated in a single phase or did not set `EnableRequestDelegateGenerator=true`. The reason is recorded in the library's `MinimalOpenApiDocumentAttribute.NativeAotLimitation`; a library without a limitation records `NativeAotCompatible = true`. A document with neither was compiled by an earlier release, so its compatibility is unknown and it is reported too, with rebuild guidance. Not reported in design-time builds. |
| **MOA029** | Error / Warning | An error when the project sets `PublishAot` or `PublishTrimmed` and a multipart operation is bound by the framework's reflection-based complex form mapper: a mapped component cannot be constructed from its schema (the message names the reason), or the form contains an array of objects, a dictionary or an `allOf` composition. A warning, with a separate message, in a two-phase JIT build in which the Request Delegate Generator runs (`EnableRequestDelegateGenerator=true`, also in a class library): the operation runs, but `AddValidation()` does not validate it. Not reported in design-time builds, or in JIT builds without the Request Delegate Generator, where the operation is validated. |
| **MOA030** | Error | The project publishes with `PublishAot` or `PublishTrimmed`, generates endpoints, and sets `EnableRequestDelegateGenerator=false`, so the Request Delegate Generator does not build them. Remove the setting (the SDK enables the generator for native publishing) or set it to `true`. Not reported in design-time builds or for documents that generate only contracts. |
| **MOA031** | Warning | .NET 10: the endpoint-generating documents have request inputs with generated validation attributes, but the project's sources contain no `AddValidation()` call site, so they are not validated. Suppressible. Not reported on .NET 11 (registration is generated), with single-phase generation or in design-time builds. |
| **MOA032** | Warning | .NET 10: the project's sources contain several `AddValidation()` call sites, which fails ASP.NET Core's validation generator (CS8785), so none of the project's endpoints are validated. Suppressible. |
| **MOA033** | Warning | Single-phase generation in a project that calls `AddValidation()` and generates endpoints with validated request inputs: the validation generator cannot see them, so they are not validated. Not reported in design-time builds. |

---

## 9. Runtime startup hook (ModuleInitializer)

Every document generates a public entry point, `{RootNamespace}.{SpecName}.{SpecName}MinimalOpenApi`,
whose idempotent `Register()` calls three methods on `ServiceCollectionExtensions`:

1. `RegisterGeneratedServices` — stores the DI registration callback.
2. `RegisterEndpointMapping` — stores the endpoint mapping callback.
3. `RegisterSchemaFile` — stores the copied schema file's path and metadata.

The assembly also carries `[assembly: MinimalOpenApiDocument(typeof(...MinimalOpenApi))]`, whose
`UnimplementedHandlers` / `ImplementedConfigurations` properties feed the cross-assembly checks (§6.3).
Projects implementing bases of referenced documents get a `MinimalOpenApiImplementations` entry point
and attribute as well (§6.3); `MinimalOpenApiReferencedDocuments` calls the referenced document entry
points first and the referenced implementation entry points next.

`Register()` is called from two generated `[ModuleInitializer]`s:

- **`MinimalOpenApiModuleInitializer`**, in the declaring assembly. The CLR runs it when the
  assembly's module is first accessed. For an application that is before `Main`; for a class
  library it may be *after* the host has already called `AddMinimalOpenApi()`.
- **`MinimalOpenApiReferencedDocuments`**, in every project that references assemblies carrying
  `MinimalOpenApiDocument` attributes. The generator reads those attributes from the compilation's
  metadata references (only assemblies that reference the MinimalOpenAPI runtime are inspected) and
  emits direct calls to each referenced entry point. A host's initializer runs before `Main` (and
  before `WebApplicationFactory<Program>` uses `Program`), and each direct call loads the library, so
  library documents are registered deterministically.

Discovery happens at compile time; nothing scans assemblies at runtime, which keeps the mechanism
trim/AOT-safe. Because `Register()` is idempotent, a document reached through several paths (its own
initializer, a library that references it, and the host) is registered once. When the generator
cannot run in a host, the host can call `{SpecName}MinimalOpenApi.Register()` itself before
`AddMinimalOpenApi()`. `MapMinimalOpenApiEndpoints()` logs a warning when no document is registered
at all.

This lets the user call only:

```csharp
builder.Services.AddMinimalOpenApi();
// …
app.MapMinimalOpenApiEndpoints();
```

without needing to reference any generated type directly and without needing a
`using {RootNamespace}.Generated;` import.  The generated code stores callbacks,
and the runtime methods invoke them.  The public `MapMinimalOpenApiEndpoints` is
defined in the `MinimalOpenAPI` namespace (inside `lib/net10.0/MinimalOpenAPI.dll`),
just like `AddMinimalOpenApi`.

---

## 10. Adding a new parser

New parsers are added directly to this repository — they are not an external
extensibility point.  Because parser DLLs are bundled inside `analyzers/dotnet/cs/`
in the package, a third-party parser cannot be injected without repackaging.

### 10.1 New format (e.g. TOML)

To support a new OpenAPI file format:

1. Create a new project (e.g. `MinimalOpenAPI.Parser.Toml`) inside `src/`.
2. Reference `MinimalOpenAPI.Abstractions` and implement both methods of `IOpenApiParser`:
   - `CanParse(OpenApiParserRequest request)` — return `true` for `request.Format == OpenApiFormat.Toml`
     (after also adding `Toml` to the `OpenApiFormat` enum and the `DetectFormat` switch).
   - `ParseAsync(content)` — parse and return an `OpenApiDocument`.
3. Add the new parser instance to `_parsers` in `MinimalOpenApiGenerator`.
4. Add the new DLL as an `<Analyzer>` in `MinimalOpenAPI.targets` so Roslyn can load it.
5. Add the new `ProjectReference` (with `PrivateAssets="all"`) to `MinimalOpenAPI.csproj`.
6. Set `<IsPackable>false</IsPackable>` in the new project — it is bundled, not published separately.

### 10.2 Version-specific parser (e.g. OpenAPI 4.0)

When a new major version introduces breaking structural changes that cannot be
handled by adding branches to an existing parser:

1. Implement `IOpenApiParser` (in a new project or in an existing one):
   - `CanParse(OpenApiParserRequest request)` — check format **and** version:
     ```csharp
     return request.Format == OpenApiFormat.Yaml && request.Version?.Major == 4;
     ```
     Because the call site has already peeked the version from the raw content, this
     check is a simple, declarative expression — no string scanning inside the parser.
   - `ParseAsync(content)` — implement parsing for the new version's structure.
2. Prepend the new parser to `_parsers` in `MinimalOpenApiGenerator` so it wins
   selection for its target version before the existing catch-all parsers are tried.
   Existing parsers are unmodified.
3. Add the new DLL as an `<Analyzer>` in `MinimalOpenAPI.targets`.

The "can/do" selection model keeps each parser focused on a single version range
and avoids version-branching inside its parsing logic.

---

## 11. Testing strategy

| Test project | What it tests |
|---|---|
| `MinimalOpenAPI.Generator.Tests` | Roslyn driver tests: known `openapi.yaml` and `openapi.json` fixtures are fed to the generator via `CSharpGeneratorDriver`; the emitted source is checked for expected class names, method signatures, and DI registrations. |
| `MinimalOpenAPI.Runtime.Tests` | Unit tests for `ServiceCollectionExtensions` (registration callback wiring). |
| `MinimalOpenAPI.IntegrationTests` | `WebApplicationFactory` tests that boot the sample Todo API end-to-end and make HTTP requests, verifying status codes and JSON payloads. |
| `MinimalOpenAPI.ConsumerTests` | Consumer-side unit tests on `net10.0` and `net11.0`: the samples' handlers are tested from a separate assembly through ordinary project references, without a host, using only public generated types (request and `Parameters` records, multipart files, enums, unions, typed results, problem and file wrappers, handler-base test doubles). Also the handler-facing API baseline: `HandlerFacingApi` describes, from metadata, every generated type reachable from the handler and configuration bases, and the listing must equal `ApiBaseline/handler-facing-api.txt` on every target framework. The same baseline applies to any future generator pipeline; infrastructure (codecs, classifiers, entry points, runtime binding adapters) is excluded and must not be reachable from handler signatures. |
| `MinimalOpenAPI.EnumIntegrationTests` | Generated enums end to end on `net10.0` and `net11.0` with System.Text.Json 11: JSON in every location, schema unions, route/query/header/cookie/form binding, error handling, endpoint filters and metadata, and scalar JSON request bodies. |
| `MinimalOpenAPI.ValidationTests` / `.Rdg` (+ `.Library`) | `AddValidation()` on `net10.0` and `net11.0`, with the runtime binder and (in `.Rdg`) the Request Delegate Generator: invalid JSON bodies, parameter groups, operations with generated enum inputs and multipart fields are rejected before the handler, like equivalent handwritten endpoints, and are accepted without `AddValidation()`; path parameters are not validated, and endpoints mapped in a class library (generated or handwritten) are not validated by the host's `AddValidation()` alone, but are when the library registers its own `AddValidation()` (`ValidationTests.Library`, and `ClassLibrary.IntegrationTests` for the Catalog sample). With `-p:MinimalOpenApiPreCompilation=false` the generated endpoints are expected not to be validated. |
| `MinimalOpenAPI.NativeAotSmoke` | Isolated packed-package consumer, deliberately outside the solution's project-reference tests. Reuses the package smoke handlers and adds typed/untyped problems and a constrained JSON-only document. `scripts/smoke-test-native.sh` publishes and executes a native binary, checks six RDG interceptions, and checks HTTP status, payloads, validation error details and schema bytes, with validation enabled and disabled. This focused regression gate is not the complete Native AOT certification matrix; see [the phase 5 checkpoint](native-aot-phase5.md). |
| `MinimalOpenAPI.FormBindingTests` / `.Rdg` | Multipart binding on `net10.0` and `net11.0`, with the runtime binder and (in `.Rdg`) the Request Delegate Generator: accepted and rejected forms (required, optional, empty, repeated and malformed fields, nested objects, files, file lists, enums, arrays), that rejected requests never reach the handler, antiforgery enforcement compared with a handwritten endpoint, and that the generator intercepts the generated mappings under two-phase generation. Build with `-p:MinimalOpenApiPreCompilation=false` to run them against single-phase generation. |

The CI pipeline (`ci.yml`) builds with `--warnaserror` so no warning can be
silently introduced.

---

## 12. Key design decisions and trade-offs

**Generator targets `netstandard2.0`**: Required by the Roslyn analyzer host,
which imposes this TFM for all analyzers.  The rest of the stack targets
`net10.0`.

**`static` lambda in `MapXxx`**: The generated `group.MapGet(…, static (…) => …)`
uses a `static` lambda to avoid accidental closure captures.  The handler is
injected as a regular lambda parameter (ASP.NET Core's minimal-API DI binding).

**Handler as plain class, not interface**: Using a base class with a `virtual`
method allows the generator to provide a descriptive `NotImplementedException`
message (including the concrete type name and operation ID) when the developer
forgets to override `HandleAsync`.  An interface would throw a less helpful
`InvalidOperationException` from the DI container.

**`[ModuleInitializer]` for both DI wiring and endpoint mapping**: The
alternative would be requiring the developer to call
`services.AddGeneratedEndpoints()` and the generated `MapMinimalOpenApiEndpoints`
explicitly, leaking generated type names (and their namespaces) into user code.
The module initializer + callback pattern keeps the public API surface to two
calls — `AddMinimalOpenApi()` and `MapMinimalOpenApiEndpoints()` — both in the
`MinimalOpenAPI` namespace, with no `using {RootNamespace}.Generated;` required.
Generating same-named methods in the host instead would make every call ambiguous with the
runtime's, so referenced documents are wired in behind those methods by the consuming project's
generated module initializer (§9) rather than through new public methods.

**Configuration as singleton, handler as scoped**: Handlers may hold scoped
dependencies (e.g. `DbContext`).  Configurations configure route metadata at
startup and are stateless, so singleton lifetime is appropriate.

**Schema-first DTO emission with scoped variants when needed**: `components/schemas`
are emitted as `sealed record` types in `MinimalOpenApi.Dtos.g.cs`. Depending on
`ReadWriteSchemaHandling` and reachable `readOnly` / `writeOnly` usage, the generator
may emit neutral (`Foo`) and/or scoped (`FooRequest`, `FooResponse`) record variants.
Using records gives value-based equality for free, which is useful in tests.
