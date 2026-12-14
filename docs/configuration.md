# Project configuration

MSBuild items and metadata that control what MinimalOpenAPI generates for each OpenAPI document.

## Generated namespaces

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

`Namespace` may contain dots: `Namespace="Admin.OpenAPI"` generates `{RootNamespace}.Admin.OpenAPI.Contracts` and `{RootNamespace}.Admin.OpenAPI.Endpoints`. Class names built from the spec name drop the dots, so the document's entry point is `{RootNamespace}.Admin.OpenAPI.AdminOpenAPIMinimalOpenApi`.

## OpenAPI item metadata

| Metadata | Purpose |
|---|---|
| `Namespace` | Overrides the generated document namespace segment. |
| `ReadWriteSchemaHandling` | Controls request/response contract splitting: `Ignore`, `Auto`, or `Split`. |
| `ExcludeStatusCodesFromHandlers` | Semicolon-separated HTTP status codes omitted from generated handler results; endpoint metadata and the authored contract are unchanged. Defaults to empty. |
| `PublishAs` | Exposes the authored document at an exact HTTP path through `MapOpenApiSchemas()`. |
| `DisplayName` | Optional display name returned by the schema descriptor. |
| `DisplayVersion` | Optional display version returned by the schema descriptor. |
| `Generate` | `Contracts`, `Endpoints`, or both separated by `;` (the default). See [Splitting contracts and endpoints](class-libraries.md#splitting-contracts-and-endpoints). |

Example:

```xml
<OpenApi Include="openapi.yaml"
         Namespace="PublicApi"
         ReadWriteSchemaHandling="Auto"
         PublishAs="/openapi/schema.yaml"
         DisplayName="Public API"
         DisplayVersion="1.1.0" />
```

## Handler response ownership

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

## Handler result types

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
