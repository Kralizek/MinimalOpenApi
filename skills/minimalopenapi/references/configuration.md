# Installing and configuring a consumer application

Target .NET 10 with ASP.NET Core. Use the `MinimalOpenAPI` NuGet package only; parsers and abstractions are bundled internals. Select a current stable package version for new applications rather than copying a historical documentation version.

```xml
<ItemGroup>
  <PackageReference Include="MinimalOpenAPI" Version="1.1.0" />
  <OpenApi Include="contracts/orders/openapi.yaml"
           Namespace="Orders"
           ReadWriteSchemaHandling="Auto"
           PublishAs="/openapi/orders.yaml"
           DisplayName="Orders API"
           DisplayVersion="1.0.0" />
</ItemGroup>
```

The version here illustrates the 1.1 feature set, not a policy to downgrade or freeze dependencies. Do not put parser or abstraction package references into consumer projects.

```csharp
using MinimalOpenAPI;
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddMinimalOpenApi();
var app = builder.Build();
app.MapMinimalOpenApiEndpoints();
var published = app.MapOpenApiSchemas(); // only needed when publishing contracts
app.Run();
```

For conventions shared by **all** generated endpoints, configure the `RouteGroupBuilder` returned by `MapMinimalOpenApiEndpoints()`; use the generated per-operation configuration base for narrower policies. See [endpoint configuration](endpoint-configuration.md). All configured OpenAPI documents share the generated route group.

`PublishAs` is opt-in; without it the authored file is copied to output but not served over HTTP. Documents declared in referenced class libraries are copied to the host's build and publish output automatically; do not add manual `Content` items for them. `MapOpenApiSchemas()` returns descriptors for viewer integrations and serves authored documents, not a generated code-first spec.

To reuse an existing type for a named component schema, add `<MinimalOpenApiType Include="SchemaName" ClrType="Namespace.Type" />` (metadata name; nested types use `+`), with `OpenApiFile` when several documents are configured. The schema then generates no type and every reference uses the existing one. The type owns its wire format: `TryParse`/`IParsable<T>` for route, query and header values (enums bind by case-sensitive member name), a System.Text.Json converter for bodies. With `Generate="Contracts"`/`"Endpoints"`, declare mappings only in the Contracts project. MOA023/MOA024 report invalid items and unresolvable types.

For multiple documents choose distinct `Namespace` metadata if derived names collide. When configuring a `MinimalOpenApiHandler` against multiple documents, use `OpenApiFile` equal to the complete configured `OpenApi Include` path, not merely its basename. With one document `OpenApiFile` may be omitted; if supplied it is still validated.

Contracts and handlers may live in a class library referenced by a separate host. To register the library's endpoints, the host calls only `AddMinimalOpenApi()` / `MapMinimalOpenApiEndpoints()` (validation is per project: see feature-support); the generator running in the host registers every referenced document at build time through the generated `{RootNamespace}.{SpecName}.{SpecName}MinimalOpenApi` entry points. Do not add module-constructor or "touch a library type" workarounds. Only if the generator cannot run in the host, call `<SpecName>MinimalOpenApi.Register()` before `AddMinimalOpenApi()`. A startup warning that no endpoints were mapped means no document was registered.

Handlers and endpoint configurations may be implemented in the declaring library or in any project referencing it (for example the host) by deriving from the generated base; that project needs no `<OpenApi>` item and must not register them manually. `Generate` metadata splits a document across projects: `Generate="Contracts"` emits only DTOs, `Generate="Endpoints"` emits the bases, mapping and registration on top of the DTOs from a referenced project that generates `Contracts` for the same file; the default is both. Point every item at the same file with the same `ReadWriteSchemaHandling`.

`ReadWriteSchemaHandling`: `Ignore` is neutral, `Auto` creates directional request/response shapes when needed (default), and `Split` always creates directional graphs from body roots.

Inspect [main documentation](https://github.com/Kralizek/MinimalOpenApi/blob/master/README.md) and [getting started](https://github.com/Kralizek/MinimalOpenApi/blob/master/docs/getting-started.md) before adopting optional conventions.
