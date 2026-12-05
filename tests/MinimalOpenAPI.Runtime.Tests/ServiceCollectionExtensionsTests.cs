using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using MinimalOpenAPI;

namespace MinimalOpenAPI.Runtime.Tests;

[TestFixture]
public class ServiceCollectionExtensionsTests
{
    [TearDown]
    public void TearDown() => ServiceCollectionExtensions.ResetForTesting();

    [Test]
    public void AddMinimalOpenApi_ReturnsServiceCollection()
    {
        var services = new ServiceCollection();
        var result = services.AddMinimalOpenApi();
        Assert.That(result, Is.SameAs(services));
    }

    [Test]
    public void AddMinimalOpenApi_MultipleRegistrations_AllAreInvoked()
    {
        var services = new ServiceCollection();
        var count = 0;
        ServiceCollectionExtensions.RegisterGeneratedServices(_ => count++);
        ServiceCollectionExtensions.RegisterGeneratedServices(_ => count++);

        services.AddMinimalOpenApi();

        Assert.That(count, Is.EqualTo(2));
    }

    [Test]
    public void MapMinimalOpenApiEndpoints_WhenCallbackRegistered_InvokesCallback()
    {
        var app = WebApplication.CreateBuilder().Build();
        var invoked = false;
        ServiceCollectionExtensions.RegisterEndpointMapping((builder, group) => invoked = true);

        var group = app.MapMinimalOpenApiEndpoints();

        Assert.That(invoked, Is.True);
        Assert.That(group, Is.Not.Null);
    }

    [Test]
    public void MapMinimalOpenApiEndpoints_WhenNothingRegistered_LogsWarning()
    {
        var logger = new CollectingLoggerProvider();
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders().AddProvider(logger);
        var app = builder.Build();

        app.MapMinimalOpenApiEndpoints();

        Assert.That(logger.Entries, Has.Exactly(1).Matches<(string Category, LogLevel Level, string Message)>(e =>
            e.Category == "MinimalOpenAPI"
            && e.Level == LogLevel.Warning
            && e.Message.Contains("mapped no endpoints", StringComparison.Ordinal)));
    }

    [Test]
    public void MapMinimalOpenApiEndpoints_WhenCallbackRegistered_DoesNotWarn()
    {
        var logger = new CollectingLoggerProvider();
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders().AddProvider(logger);
        var app = builder.Build();
        ServiceCollectionExtensions.RegisterEndpointMapping((_, _) => { });

        app.MapMinimalOpenApiEndpoints();

        Assert.That(logger.Entries.Where(e => e.Category == "MinimalOpenAPI"), Is.Empty);
    }

    private sealed class CollectingLoggerProvider : ILoggerProvider
    {
        public List<(string Category, LogLevel Level, string Message)> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName) => new CollectingLogger(categoryName, Entries);

        public void Dispose()
        {
        }

        private sealed class CollectingLogger(string category, List<(string, LogLevel, string)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                lock (entries)
                    entries.Add((category, logLevel, formatter(state, exception)));
            }
        }
    }

    [Test]
    public void RegisterSchemaFile_DoesNotThrow()
    {
        Assert.DoesNotThrow(() =>
            ServiceCollectionExtensions.RegisterSchemaFile("openapi/schemas/123456789/openapi.yaml"));
    }

    [Test]
    public void MapOpenApiSchemas_WhenNoRegisteredFiles_ReturnsEmptyResult()
    {
        var app = WebApplication.CreateBuilder().Build();
        var result = app.MapOpenApiSchemas();
        Assert.That(result.Schemas, Is.Empty);
    }

    [Test]
    public void MapOpenApiSchemas_OnlyEntriesWithPublishAs_AreMapped()
    {
        ServiceCollectionExtensions.RegisterSchemaFile("openapi/schemas/111111111/hidden.yaml");
        ServiceCollectionExtensions.RegisterSchemaFile("openapi/schemas/222222222/public.yaml", "/openapi/public.yaml");

        var app = WebApplication.CreateBuilder().Build();
        var result = app.MapOpenApiSchemas();

        Assert.That(result.Schemas, Has.Count.EqualTo(1));
        Assert.That(result.Schemas[0].PublicPath, Is.EqualTo("/openapi/public.yaml"));
    }

    [Test]
    public void MapOpenApiSchemas_PublicPath_IsExactlyPublishAs()
    {
        ServiceCollectionExtensions.RegisterSchemaFile(
            "openapi/schemas/987654321/myapi.yaml",
            "/contracts/public/v1/openapi.yaml");

        var app = WebApplication.CreateBuilder().Build();
        var result = app.MapOpenApiSchemas(prefix: "/ignored");

        Assert.That(result.Schemas, Has.Count.EqualTo(1));
        Assert.That(result.Schemas[0].PublicPath, Is.EqualTo("/contracts/public/v1/openapi.yaml"));
    }

    [Test]
    public void MapOpenApiSchemas_DisplayNameFallsBackToFileNameWithoutExtension()
    {
        ServiceCollectionExtensions.RegisterSchemaFile(
            "openapi/schemas/987654321/myapi.yaml",
            "/openapi/schema.yaml");

        var app = WebApplication.CreateBuilder().Build();
        var result = app.MapOpenApiSchemas();

        Assert.That(result.Schemas[0].Name, Is.EqualTo("myapi"));
    }

    [Test]
    public void MapOpenApiSchemas_DisplayVersionFallsBackToNull()
    {
        ServiceCollectionExtensions.RegisterSchemaFile(
            "openapi/schemas/987654321/myapi.yaml",
            "/openapi/schema.yaml");

        var app = WebApplication.CreateBuilder().Build();
        var result = app.MapOpenApiSchemas();

        Assert.That(result.Schemas[0].Version, Is.Null);
    }

    [Test]
    public void MapOpenApiSchemas_UsesMetadataDisplayNameAndDisplayVersion()
    {
        ServiceCollectionExtensions.RegisterSchemaFile(
            "openapi/schemas/987654321/openapi.yaml",
            "/openapi/schema.yaml",
            "Todo API",
            "1.0.0");

        var app = WebApplication.CreateBuilder().Build();
        var result = app.MapOpenApiSchemas();

        Assert.That(result.Schemas[0].Name, Is.EqualTo("Todo API"));
        Assert.That(result.Schemas[0].Version, Is.EqualTo("1.0.0"));
    }

    [Test]
    public void MapOpenApiSchemas_DoesNotDependOnSchemaFileContentForDisplayMetadata()
    {
        ServiceCollectionExtensions.RegisterSchemaFile(
            "openapi/schemas/987654321/non-existent.yaml",
            "/openapi/schema.yaml",
            "Configured Name",
            "Configured Version");

        var app = WebApplication.CreateBuilder().Build();
        var result = app.MapOpenApiSchemas();
        Assert.That(result.Schemas[0].Name, Is.EqualTo("Configured Name"));
        Assert.That(result.Schemas[0].Version, Is.EqualTo("Configured Version"));
    }

    [Test]
    public void MapOpenApiSchemas_WithDuplicatePublishAs_Throws()
    {
        ServiceCollectionExtensions.RegisterSchemaFile(
            "openapi/schemas/111111111/api-v1.yaml",
            "/contracts/v1/schema.yaml");
        ServiceCollectionExtensions.RegisterSchemaFile(
            "openapi/schemas/222222222/api-v2.yaml",
            "/contracts/v1/schema.yaml");

        var app = WebApplication.CreateBuilder().Build();

        Assert.Throws<InvalidOperationException>(() => app.MapOpenApiSchemas());
    }

    [Test]
    public void MapOpenApiSchemas_DescriptorShape_IsStructurallyPreserved()
    {
        ServiceCollectionExtensions.RegisterSchemaFile(
            "openapi/schemas/987654321/openapi.yaml",
            "/openapi/schema.yaml");

        var app = WebApplication.CreateBuilder().Build();
        var result = app.MapOpenApiSchemas();

        Assert.That(result.Schemas[0].Endpoint, Is.Not.Null);
        Assert.DoesNotThrow(() => result.Schemas[0].Endpoint.WithName("schema"));
    }

    [Test]
    public async Task MapOpenApiSchemas_DescriptorConventionsAndFiltersApplyToTheMappedEndpoint()
    {
        ServiceCollectionExtensions.RegisterSchemaFile("non-existent.yaml", "/schema.yaml");
        await using var app = WebApplication.CreateBuilder().Build();
        var descriptor = app.MapOpenApiSchemas().Schemas.Single();
        descriptor.Endpoint.WithName("schema").AddEndpointFilter((_, _) =>
            ValueTask.FromResult<object?>(TypedResults.Text("filtered")));
        var endpoint = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints).OfType<RouteEndpoint>().Single();
        var context = new DefaultHttpContext { RequestServices = app.Services };
        context.Response.Body = new MemoryStream();

        await endpoint.RequestDelegate!(context);

        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        Assert.Multiple(() =>
        {
            Assert.That(endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName, Is.EqualTo("schema"));
            Assert.That(reader.ReadToEnd(), Is.EqualTo("filtered"));
        });
    }

    [Test]
    public async Task MapOpenApiSchemas_FilterAwaitingNext_ObservesAndReplacesTheFileResult()
    {
        // A filter that awaits next receives the file result before it executes, and can replace it, as with any
        // Delegate endpoint (a RequestDelegate endpoint would hand it EmptyHttpResult after writing the file).
        var file = Path.Combine(Path.GetTempPath(), $"moa-schema-{Guid.NewGuid():N}.yaml");
        await File.WriteAllTextAsync(file, "openapi: 3.0.0");
        try
        {
            ServiceCollectionExtensions.RegisterSchemaFile(file, "/schema.yaml");
            await using var app = WebApplication.CreateBuilder().Build();
            object? observed = null;
            app.MapOpenApiSchemas().Schemas.Single().Endpoint.AddEndpointFilter(async (context, next) =>
            {
                observed = await next(context);
                return TypedResults.Text("replaced");
            });
            var endpoint = ((IEndpointRouteBuilder)app).DataSources
                .SelectMany(source => source.Endpoints).OfType<RouteEndpoint>().Single();
            var context = new DefaultHttpContext { RequestServices = app.Services };
            context.Response.Body = new MemoryStream();

            await endpoint.RequestDelegate!(context);

            context.Response.Body.Position = 0;
            using var reader = new StreamReader(context.Response.Body);
            Assert.Multiple(() =>
            {
                Assert.That(observed, Is.InstanceOf<IFileHttpResult>());
                Assert.That(((IFileHttpResult)observed!).ContentType, Is.EqualTo("text/yaml"));
                Assert.That(reader.ReadToEnd(), Is.EqualTo("replaced"));
            });
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Test]
    public async Task MapOpenApiSchemas_EndpointRemainsDescribedByApiExplorer()
    {
        // Before the RequestDelegate mapping, the schema endpoint carried its handler's MethodInfo, so ApiExplorer
        // (and OpenAPI document generators built on it) listed it as GET with a 200 response.
        ServiceCollectionExtensions.RegisterSchemaFile("non-existent.yaml", "/schema.yaml");
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddEndpointsApiExplorer();
        builder.WebHost.UseSetting("urls", "http://127.0.0.1:0");
        await using var app = builder.Build();
        app.MapOpenApiSchemas().Schemas.Single().Endpoint.WithName("schema").WithTags("schemas");
        // ApiExplorer reads the application's endpoint data source, which is populated when the pipeline is built.
        await app.StartAsync();
        var endpoint = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints).OfType<RouteEndpoint>().Single();

        var descriptions = app.Services
            .GetRequiredService<Microsoft.AspNetCore.Mvc.ApiExplorer.IApiDescriptionGroupCollectionProvider>()
            .ApiDescriptionGroups.Items.SelectMany(group => group.Items).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(endpoint.Metadata.GetMetadata<System.Reflection.MethodInfo>(), Is.Not.Null);
            Assert.That(endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods, Is.EqualTo(new[] { "GET" }));
            Assert.That(descriptions, Has.Count.EqualTo(1));
            Assert.That(descriptions[0].RelativePath, Is.EqualTo("schema.yaml"));
            Assert.That(descriptions[0].HttpMethod, Is.EqualTo("GET"));
            Assert.That(descriptions[0].SupportedResponseTypes.Select(response => response.StatusCode), Is.EqualTo(new[] { 200 }));
            Assert.That(endpoint.Metadata.GetMetadata<ITagsMetadata>()?.Tags, Is.EqualTo(new[] { "schemas" }));
        });
        await app.StopAsync();
    }

    [Test]
    public void MapOpenApiSchemas_DescriptorFullName_ReturnsNameAndVersion()
    {
        ServiceCollectionExtensions.RegisterSchemaFile(
            "openapi/schemas/987654321/openapi.yaml",
            "/openapi/schema.yaml",
            "Todo API",
            "1.0.0");

        var app = WebApplication.CreateBuilder().Build();
        var result = app.MapOpenApiSchemas();

        Assert.That(result.Schemas[0].FullName, Is.EqualTo("Todo API 1.0.0"));
    }
    [Test]
    public void MapOpenApiSchemas_DescriptorFullName_WithoutVersion_ReturnsNameOnly()
    {
        ServiceCollectionExtensions.RegisterSchemaFile(
            "openapi/schemas/987654321/openapi.yaml",
            "/openapi/schema.yaml",
            "Todo API");

        var app = WebApplication.CreateBuilder().Build();
        var result = app.MapOpenApiSchemas();

        Assert.That(result.Schemas[0].FullName, Is.EqualTo("Todo API"));
    }
}