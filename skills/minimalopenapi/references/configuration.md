# Installing and configuring a consumer application

Target `net10.0` or `net11.0` with ASP.NET Core. Use the `MinimalOpenAPI` NuGet package only; parsers and abstractions are bundled internals. For new applications select the current stable package version (1.2.0 or later for the guidance in this skill); never choose a prerelease unless asked.

Two-phase generation (framework validation, generated JSON contexts, Request Delegate Generator interception) needs the .NET SDK 10.0.400 or later, or the .NET 11 SDK; older compilers silently fall back to single-phase generation. Native unions need the .NET 11 SDK. Opt out of two-phase generation only deliberately with `<MinimalOpenApiPreCompilation>false</MinimalOpenApiPreCompilation>`.

```xml
<ItemGroup>
  <PackageReference Include="MinimalOpenAPI" Version="1.2.0" />
  <OpenApi Include="contracts/orders/openapi.yaml"
           Namespace="Orders"
           ReadWriteSchemaHandling="Auto"
           PublishAs="/openapi/orders.yaml"
           DisplayName="Orders API"
           DisplayVersion="1.0.0" />
</ItemGroup>
```

The version here illustrates the 1.2 feature set, not a policy to downgrade or freeze dependencies. Do not put parser or abstraction package references into consumer projects.

```csharp
using MinimalOpenAPI;
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddMinimalOpenApi();
builder.Services.AddValidation();       // .NET 10: once per endpoint-generating project; automatic on .NET 11
builder.Services.AddProblemDetails();   // optional: framework Problem Details enrichment (traceId, CustomizeProblemDetails)
var app = builder.Build();
app.MapMinimalOpenApiEndpoints();
var published = app.MapOpenApiSchemas(); // only needed when publishing contracts
app.Run();
```

Validation: with two-phase generation ASP.NET Core enforces the contract's constraints before the handler runs. On .NET 10 call `AddValidation()` exactly once in each project that generates endpoints (a class library exposes a registration method the host calls); MOA031–MOA033 report missing, duplicate or ineffective registrations. On .NET 11 `AddMinimalOpenApi()` registers automatically. A project that validates with its own stack sets `<MinimalOpenApiValidationRegistration>false</MinimalOpenApiValidationRegistration>`. Never add a hand-written validation layer for constraints the contract already declares.

To inspect generated code, set `EmitCompilerGeneratedFiles=true` and `CompilerGeneratedFilesOutputPath=Generated` and add `<Compile Remove="Generated/**/*.cs" />`; MinimalOpenAPI's files appear under `Generated/MinimalOpenAPI/.../MinimalOpenApi/{SpecName}/`. Never edit them.

For conventions shared by **all** generated endpoints, configure the `RouteGroupBuilder` returned by `MapMinimalOpenApiEndpoints()`; use the generated per-operation configuration base for narrower policies. See [endpoint configuration](endpoint-configuration.md). All configured OpenAPI documents share the generated route group.

`PublishAs` is opt-in; without it the authored file is copied to output but not served over HTTP. Documents declared in referenced class libraries are copied to the host's build and publish output automatically; do not add manual `Content` items for them. `MapOpenApiSchemas()` returns descriptors for viewer integrations and serves authored documents, not a generated code-first spec.

To reuse an existing type for a named component schema, add `<MinimalOpenApiType Include="SchemaName" ClrType="Namespace.Type" />` (metadata name; nested types use `+`), with `OpenApiFile` when several documents are configured. The schema then generates no type and every reference uses the existing one. The type owns its wire format: `TryParse`/`IParsable<T>` for route, query and header values (enums bind by case-sensitive member name), a System.Text.Json converter for bodies. With `Generate="Contracts"`/`"Endpoints"`, declare mappings only in the Contracts project. MOA023/MOA024 report invalid items and unresolvable types.

Problem Details: map component schemas that describe standard RFC 9457 problems to ASP.NET Core's types instead of using generated records: `<MinimalOpenApiType Include="ProblemDetails" ClrType="Microsoft.AspNetCore.Mvc.ProblemDetails" />`, and `Microsoft.AspNetCore.Http.HttpValidationProblemDetails` for a validation problem with an `errors` map. Every `application/problem+json` wrapper using the schema (referenced or inline response, directional variants) then carries the mapped type. With `builder.Services.AddProblemDetails()`, wrappers whose value is a `ProblemDetails` are written through `IProblemDetailsService` with the declared status and `application/problem+json`, so `CustomizeProblemDetails`, `traceId` and the standard `type`/`title` apply. If no writer accepts the request, the wrapper writes the payload itself. Generated records for custom problem schemas are written unchanged. Do not add trace ids or extensions by hand in handlers.

Request services and the authenticated user: handlers are scoped services resolved per request and take dependencies through their constructors. For the caller's identity, call `builder.Services.AddHttpContextAccessor()` and inject `IHttpContextAccessor` (or an application-owned `ICurrentUser` built on it); read `HttpContext.User` during `HandleAsync`, never in the constructor. `HttpContext` is `null` outside a request. Never take identity from operation parameters or bodies. MinimalOpenAPI does not configure or enforce the document's `security` section: use ASP.NET Core authentication/authorization and `RequireAuthorization()`. In handler unit tests, use `new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = principal } }` or a fake `ICurrentUser`.

For multiple documents choose distinct `Namespace` metadata if derived names collide. When configuring a `MinimalOpenApiHandler` against multiple documents, use `OpenApiFile` equal to the complete configured `OpenApi Include` path, not merely its basename. With one document `OpenApiFile` may be omitted; if supplied it is still validated.

Contracts and handlers may live in a class library referenced by a separate host. The host calls only `AddMinimalOpenApi()` / `MapMinimalOpenApiEndpoints()`; the generator running in the host registers every referenced document at build time through the generated `{RootNamespace}.{SpecName}.{SpecName}MinimalOpenApi` entry points. Do not add module-constructor or "touch a library type" workarounds. Only if the generator cannot run in the host, call `<SpecName>MinimalOpenApi.Register()` before `AddMinimalOpenApi()`. A startup warning that no endpoints were mapped means no document was registered.

A library that maps validated endpoints must target every framework its hosts run on (`<TargetFrameworks>net10.0;net11.0</TargetFrameworks>`). `net10.0` validation code fails to load on the .NET 11 runtime and makes every request return 500, without any build warning. The same applies to rolling a `net10.0` application forward to .NET 11. Wrapping the library's `AddValidation()` in `#if NET10_0` is optional; never skip it to silence the error.

Handlers and endpoint configurations may be implemented in the declaring library or in any project referencing it (for example the host) by deriving from the generated base; that project needs no `<OpenApi>` item and must not register them manually. `Generate` metadata splits a document across projects: `Generate="Contracts"` emits only DTOs, `Generate="Endpoints"` emits the bases, mapping and registration on top of the DTOs from a referenced project that generates `Contracts` for the same file; the default is both. Point every item at the same file with the same `ReadWriteSchemaHandling`.

`ReadWriteSchemaHandling`: `Ignore` is neutral, `Auto` creates directional request/response shapes when needed (default), and `Split` always creates directional graphs from body roots.

Inspect the [documentation guides](https://github.com/Kralizek/MinimalOpenApi/tree/master/docs) and [getting started](https://github.com/Kralizek/MinimalOpenApi/blob/master/docs/getting-started.md) before adopting optional conventions.
