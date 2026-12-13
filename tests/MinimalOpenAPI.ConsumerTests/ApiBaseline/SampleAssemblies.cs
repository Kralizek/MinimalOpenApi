using System.Reflection;

namespace MinimalOpenAPI.ConsumerTests.ApiBaseline;

/// <summary>The sample assemblies whose generated handler-facing API is part of the baseline.</summary>
internal static class SampleAssemblies
{
    public static IReadOnlyList<Assembly> All { get; } =
    [
        typeof(global::MinimalOpenAPI.Samples.AuthenticatedUser.GetMeHandler).Assembly,
        typeof(global::MinimalOpenAPI.Samples.BasicTodo.CreateTodoHandler).Assembly,
        typeof(global::MinimalOpenAPI.Samples.MultipartNested.UploadDocumentHandler).Assembly,
        typeof(global::MinimalOpenAPI.Samples.Parameters.ListTenantItemsHandler).Assembly,
        typeof(global::MinimalOpenAPI.Samples.ResponseResults.CreateOrderHandler).Assembly,
        typeof(global::MinimalOpenAPI.Samples.SchemaShapes.CreateProductHandler).Assembly,
        typeof(global::MinimalOpenAPI.Samples.TypeReuse.CreateCharacterHandler).Assembly,
        typeof(global::MinimalOpenAPI.Samples.UnionsAndEnums.RegisterPetHandler).Assembly,
        // The ClassLibrary sample: two contract libraries, a document split into a Contracts and an
        // Endpoints library, and a host with its own document.
        typeof(global::Billing.Handlers.GetInvoiceHandler).Assembly,
        typeof(global::Contracts.Catalog.Endpoints.GetCatalogItemEndpointBase).Assembly,
        typeof(global::Inventory.Stock.Contracts.StockLevel).Assembly,
        typeof(global::Inventory.Api.Stock.Endpoints.GetStockEndpointBase).Assembly,
        typeof(global::MinimalOpenAPI.Samples.ClassLibrary.Host.GetHealthHandler).Assembly,
    ];
}