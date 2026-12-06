# ClassLibrary sample

The OpenAPI contracts and handlers live in **class libraries**; a separate web host calls
`AddMinimalOpenApi()` and `MapMinimalOpenApiEndpoints()`, plus `AddValidation()` for its own endpoints and
`AddCatalogValidation()`, the Catalog library's own validation registration (see below).

| Project | SDK | Shows |
|---------|-----|-------|
| [`Catalog`](Catalog) | `Microsoft.NET.Sdk` + `Microsoft.AspNetCore.App` framework reference, `ImplicitUsings` disabled | A contract library whose `RootNamespace` (`Contracts`) collides with a generated namespace segment. |
| [`Billing`](Billing) | `Microsoft.NET.Sdk` + framework reference | A second contract library whose `RootNamespace` equals its document `Namespace`, with an endpoint configuration. |
| [`Inventory.Contracts`](Inventory.Contracts) | `Microsoft.NET.Sdk` + framework reference | `inventory.yaml` with `Generate="Contracts"`: only the DTOs. Its `Sku` schema is mapped to the existing [`Inventory.Sku`](Inventory.Contracts/Sku.cs) value object with `<MinimalOpenApiType>`. |
| [`Inventory.Api`](Inventory.Api) | `Microsoft.NET.Sdk` + framework reference | The same file with `Generate="Endpoints"`: handler and configuration bases, mapping and registration, built on the DTOs (and type mappings) of `Inventory.Contracts`. It implements no handler. |
| [`Host`](Host) | `Microsoft.NET.Sdk.Web` | The executable. It declares its own small document, references the libraries, and implements the inventory handler and endpoint configuration ([`Host/Inventory`](Host/Inventory)). |

The host needs no library type to map the endpoints: the generator running in the host
discovers each referenced library's generated entry point (`CatalogMinimalOpenApi`,
`BillingMinimalOpenApi`, `StockMinimalOpenApi`) at build time and registers it before `Main` runs.
It also registers the host's `GetStockHandler` and `GetStockEndpointConfiguration`, which derive from
bases generated in `Inventory.Api`, in place of that library's default handler.

Validation is per project, because ASP.NET Core's validation generator only describes endpoints
mapped in the project calling `AddValidation()`. The host calls `AddValidation()` for its own
endpoints (the `probe` query parameter of `/health`) and the `Catalog` library's
[`AddCatalogValidation()`](Catalog/CatalogValidationExtensions.cs) for the library's endpoints (the
`caption` multipart field). On .NET 11 every endpoint-generating project also gets a generated
registration, which `AddMinimalOpenApi()` runs, so `Billing` and `Inventory.Api` are validated there
too; on .NET 10 they are not. `Catalog` sets
`<MinimalOpenApiValidationRegistration>false</MinimalOpenApiValidationRegistration>` because it keeps
its own registration on both target frameworks; the setting applies to `Catalog` only and does not
change the host's or the other libraries' registrations. This also works with Native AOT; the host only sets
`<PublishAot>true</PublishAot>`, and each library that generates endpoints enables the Request
Delegate Generator for itself.

```shell
dotnet run --project sample/ClassLibrary/Host -f net10.0
curl http://localhost:5000/catalog/items/42
curl http://localhost:5000/billing/invoices/7
curl http://localhost:5000/inventory/stock/abc
curl http://localhost:5000/health
curl 'http://localhost:5000/health?probe=123456789'  # 400: longer than maxLength 8
curl http://localhost:5000/openapi/billing.yaml   # authored documents, served from the host's output
```

End-to-end coverage: `tests/MinimalOpenAPI.ClassLibrary.IntegrationTests` (project references) and
`sample/ClassLibrarySmokeTest` (packed NuGet package).

## Native AOT

To publish the host with `<PublishAot>true</PublishAot>`, each library that **maps endpoints**
(`Catalog`, `Billing`, `Inventory.Api`) must enable the Request Delegate Generator in its own project:

```xml
<EnableRequestDelegateGenerator>true</EnableRequestDelegateGenerator>
```

The Request Delegate Generator only intercepts `Map*` calls compiled in the same project, and the host's
`PublishAot` does not reach the libraries. MinimalOpenAPI never enables it for you. A native host that
references a library without it fails with error `MOA028`, naming the library and the fix. A contracts-only
library (`Inventory.Contracts`) needs nothing. [`sample/ClassLibrarySmokeTest`](../ClassLibrarySmokeTest)
publishes this layout with Native AOT in CI.
