using Contracts;

using MinimalOpenAPI;

namespace MinimalOpenAPI.Samples.ClassLibrary.Host;

/// <summary>
/// Entry point. Endpoints of the Catalog and Billing libraries are registered by MinimalOpenAPI
/// alone; the host only opts in to the Catalog library's validation.
/// Declared as a named class so integration tests can reference several sample hosts.
/// </summary>
public partial class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddMinimalOpenApi();

        // Validation is opt-in and per project: AddValidation() covers the endpoints mapped in this
        // project (the health document), and each library that maps endpoints registers its own.
        builder.Services.AddValidation();
        builder.Services.AddCatalogValidation();

        var app = builder.Build();

        app.MapMinimalOpenApiEndpoints();

        // Serves the authored documents (including the libraries') at their PublishAs paths.
        app.MapOpenApiSchemas();

        await app.RunAsync();
    }
}