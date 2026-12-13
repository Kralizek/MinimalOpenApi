# Contracts in class libraries

The OpenAPI document and its handlers can live in a class library that a separate host references:

```xml
<!-- Contracts.csproj -->
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <FrameworkReference Include="Microsoft.AspNetCore.App" />
    <PackageReference Include="MinimalOpenAPI" Version="..." />
    <OpenApi Include="openapi.yaml" Namespace="Petstore" />
  </ItemGroup>
</Project>
```

The host references the library and calls only `AddMinimalOpenApi()` and `MapMinimalOpenApiEndpoints()`. It does not need its own `MinimalOpenAPI` package reference, because the package flows from the library, and it may declare `<OpenApi>` documents of its own.

Each document generates a public entry point, `{RootNamespace}.{SpecName}.{SpecName}MinimalOpenApi`, and marks its assembly with it. When the generator runs in the host, it finds the entry points of every referenced library at build time and registers them before `Main` runs. Registration therefore never depends on a library type having been used first, and no assembly scanning happens at runtime.

If the generator cannot run in the host (for example when the package is referenced with `PrivateAssets="analyzers"`), call each document's entry point before `AddMinimalOpenApi()`:

```csharp
Contracts.Petstore.PetstoreMinimalOpenApi.Register();
builder.Services.AddMinimalOpenApi();
```

`MapMinimalOpenApiEndpoints()` logs a warning when no document is registered at all. See [`sample/ClassLibrary`](../sample/ClassLibrary).

A library that maps validated endpoints for .NET 11 hosts must also target `net11.0` (for example `<TargetFrameworks>net10.0;net11.0</TargetFrameworks>`). Validation code compiled for `net10.0` fails to load on the .NET 11 runtime, and every request then returns 500. See [.NET 10 builds on the .NET 11 runtime](validation.md#net-10-builds-on-the-net-11-runtime).

## Handlers in other projects

Handlers and endpoint configurations do not have to live where the document is declared. Any project that references the library may implement them: it only derives from the generated base class and needs no `<OpenApi>` item of its own.

```csharp
// In the host (or in a handlers library referenced by it)
public sealed class GetPetHandler : Contracts.Petstore.Endpoints.GetPetEndpointBase
{
    public override Task<Ok<Pet>> HandleAsync(long petId, CancellationToken cancellationToken) => ...;
}
```

The generator in that project registers the implementation in place of the library's default, which throws `NotImplementedException`. A library does not report MOA001 for handlers it leaves to others. The application reports MOA001 when no project implements one, and MOA002 / MOA003 when a handler or endpoint configuration is implemented in two projects. Test projects and other libraries stay silent.

## Splitting contracts and endpoints

The `Generate` metadata selects what an `<OpenApi>` item generates, so the same document can be shared by several projects:

| `Generate` | Generates |
|---|---|
| `Contracts` | The DTOs (`{RootNamespace}.{SpecName}.Contracts`), for example in a library shared with API clients. |
| `Endpoints` | Handler and endpoint configuration bases, endpoint mapping, DI registration, entry point and schema file. The DTOs come from the referenced project that generates `Contracts` for the same document. |
| `Contracts;Endpoints` (default) | Both. |

```xml
<!-- Shop.Contracts.csproj -->
<OpenApi Include="shop.yaml" Generate="Contracts" />

<!-- Shop.Api.csproj, which references Shop.Contracts -->
<OpenApi Include="../Shop.Contracts/shop.yaml" Generate="Endpoints" />
```

The handlers can then live in `Shop.Api` or in any project that references it, such as the host. The `Contracts` layer records a hash of the document and of `ReadWriteSchemaHandling`. A project that generates only `Endpoints` reports MOA020 when no referenced project generates its contracts, and MOA021 when they were generated from a different version of the document.
