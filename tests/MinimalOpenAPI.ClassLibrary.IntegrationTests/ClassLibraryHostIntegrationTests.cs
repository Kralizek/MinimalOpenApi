using System.Net;
using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;

namespace MinimalOpenAPI.ClassLibrary.IntegrationTests;

/// <summary>
/// Contracts and handlers declared in referenced class libraries are mapped by a host that only
/// calls <c>AddMinimalOpenApi()</c> and <c>MapMinimalOpenApiEndpoints()</c> (#127, #129).
/// </summary>
[TestFixture]
public class ClassLibraryHostIntegrationTests
{
    private WebApplicationFactory<MinimalOpenAPI.Samples.ClassLibrary.Host.Program> _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _factory = new WebApplicationFactory<MinimalOpenAPI.Samples.ClassLibrary.Host.Program>();
        _client = _factory.CreateClient();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task CatalogLibraryEndpoint_IsMapped()
    {
        var response = await _client.GetAsync("/catalog/items/42");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(json.RootElement.GetProperty("id").GetInt32(), Is.EqualTo(42));
        Assert.That(json.RootElement.GetProperty("name").GetString(), Is.EqualTo("Item 42"));
    }

    /// <summary>
    /// With two-phase generation (#128), every project that generates endpoints owns a JSON context of its payloads,
    /// registered by its generated entry point: the libraries' contexts live in the libraries, and the host needs no
    /// JSON type list. Each is registered once, ahead of the reflection resolver.
    /// </summary>
    [Test]
    public void EveryEndpointsProjectRegistersItsOwnJsonContext()
    {
        var options = _factory.Services
            .GetRequiredService<Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>()
            .Value.SerializerOptions;
        var chain = options.TypeInfoResolverChain;
        var contexts = chain.OfType<System.Text.Json.Serialization.JsonSerializerContext>()
            // Generated context names end with a hash of the document's namespace (_1a2b3c4d).
            .Select(context => $"{context.GetType().Assembly.GetName().Name}:{System.Text.RegularExpressions.Regex.Replace(context.GetType().Name, "_[0-9a-f]{8}$", "")}")
            .ToList();
        var reflection = chain.ToList().FindIndex(resolver => resolver is System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver);

#if MOA_SINGLE_PHASE
        Assert.That(contexts, Is.Empty);
        return;
#endif
#pragma warning disable CS0162 // unreachable in the single-phase build
        Assert.Multiple(() =>
        {
            Assert.That(contexts, Is.EquivalentTo(new[]
            {
                "Catalog:CatalogMinimalOpenApiJsonContext",
                "Billing:BillingMinimalOpenApiJsonContext",
                "Inventory.Api:StockMinimalOpenApiJsonContext",
                "Host:HealthMinimalOpenApiJsonContext",
            }));
            Assert.That(
                chain.Select((resolver, index) => (resolver, index))
                    .Where(entry => entry.resolver is System.Text.Json.Serialization.JsonSerializerContext)
                    .Select(entry => entry.index),
                Has.All.LessThan(reflection < 0 ? int.MaxValue : reflection),
                "every context precedes the reflection resolver");
            // A payload of a library's document is served by that library's context.
            var catalogContext = chain.OfType<System.Text.Json.Serialization.JsonSerializerContext>().Single(c => c.GetType().Name.StartsWith("CatalogMinimalOpenApiJsonContext_", StringComparison.Ordinal));
            Assert.That(options.GetTypeInfo(typeof(Contracts.Catalog.Contracts.CatalogItem)).OriginatingResolver, Is.SameAs(catalogContext));
        });
#pragma warning restore CS0162
    }

    [Test]
    public async Task ExplicitEntryPointCalls_AreIdempotent()
    {
        // The host's generated module initializer already registered the library; calling the generated
        // entry point again (as a library referencing another library would) must not map its routes twice.
        Contracts.Catalog.CatalogMinimalOpenApi.Register();
        Billing.Billing.BillingMinimalOpenApi.Register();

        using var factory = new WebApplicationFactory<MinimalOpenAPI.Samples.ClassLibrary.Host.Program>();
        using var client = factory.CreateClient();

        Assert.That((await client.GetAsync("/catalog/items/1")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await client.GetAsync("/billing/invoices/1")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task BillingLibraryEndpoint_IsMappedWithItsEndpointConfiguration()
    {
        var response = await _client.GetAsync("/billing/invoices/2");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Headers.TryGetValues("X-Billing-Configured", out var values), Is.True);
        Assert.That(values, Is.EqualTo(new[] { "true" }));
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(json.RootElement.GetProperty("total").GetDouble(), Is.EqualTo(21.0));
    }

    [Test]
    public async Task LayeredDocument_IsServedByHandlerAndConfigurationImplementedInTheHost()
    {
        // inventory.yaml: DTOs generated in Inventory.Contracts, endpoints in Inventory.Api,
        // handler and endpoint configuration implemented in the host.
        var response = await _client.GetAsync("/inventory/stock/abc");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Headers.TryGetValues("X-Inventory-Configured", out var values), Is.True);
        Assert.That(values, Is.EqualTo(new[] { "true" }));
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(json.RootElement.GetProperty("sku").GetString(), Is.EqualTo("abc"));
        Assert.That(json.RootElement.GetProperty("quantity").GetInt32(), Is.EqualTo(3));
    }

    [Test]
    public async Task LayeredDocument_MappedTypeFromTheContractsLibrary_RejectsInvalidRouteValues()
    {
        // Sku is mapped to Inventory.Sku in Inventory.Contracts and inherited by Inventory.Api (#111).
        var response = await _client.GetAsync("/inventory/stock/abc123");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task LayeredDocument_HostHandlerResultsAreReturned()
    {
        var response = await _client.GetAsync("/inventory/stock/unknown");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    // Documents declared in referenced libraries are copied to the host's (and this test project's)
    // output by the SDK's standard copy-to-output mechanism and served at their PublishAs paths (#106).
    // billing.yaml and the host's document are both named openapi.yaml and must stay distinct.
    [TestCase("/openapi/catalog.yaml", "Catalog/catalog.yaml")]
    [TestCase("/openapi/billing.yaml", "Billing/openapi.yaml")]
    [TestCase("/openapi/inventory.yaml", "Inventory.Contracts/inventory.yaml")]
    [TestCase("/openapi/health.yaml", "Host/openapi.yaml")]
    public async Task AuthoredDocuments_AreServedAtTheirPublishAsPaths(string route, string sampleFile)
    {
        var response = await _client.GetAsync(route);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var authored = await File.ReadAllTextAsync(Path.Combine(SampleDirectory, sampleFile));
        Assert.That(Normalize(await response.Content.ReadAsStringAsync()), Is.EqualTo(Normalize(authored)),
            "the authored document is served, not a regenerated one");
    }

    private static string SampleDirectory
    {
        get
        {
            var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "MinimalOpenApi.slnx")))
                directory = directory.Parent;
            return Path.Combine(directory!.FullName, "sample", "ClassLibrary");
        }
    }

    private static string Normalize(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd();

    [Test]
    public async Task LibraryMultipartEndpoint_BindsFieldsFilesEnumsArraysAndNestedObjects()
    {
        using var form = ImageForm(("kind", "full-size"), ("caption", "Front"), ("tags", "a"), ("tags", "b"), ("crop.width", "640"));

        var response = await _client.PostAsync("/catalog/items/7/images", form);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Multiple(() =>
        {
            Assert.That(json.RootElement.GetProperty("itemId").GetInt32(), Is.EqualTo(7));
            Assert.That(json.RootElement.GetProperty("fileName").GetString(), Is.EqualTo("front.png"));
            Assert.That(json.RootElement.GetProperty("kind").GetString(), Is.EqualTo("full-size"));
            Assert.That(json.RootElement.GetProperty("caption").GetString(), Is.EqualTo("Front"));
            Assert.That(json.RootElement.GetProperty("tags").EnumerateArray().Select(t => t.GetString()), Is.EqualTo(new[] { "a", "b" }));
            Assert.That(json.RootElement.GetProperty("cropWidth").GetInt32(), Is.EqualTo(640));
        });
    }

    [Test]
    public async Task LibraryMultipartEndpoint_ReportsMissingRequiredFields()
    {
        using var form = ImageForm(("kind", "thumbnail"), ("crop.height", "1"));

        var response = await _client.PostAsync("/catalog/items/7/images", form);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(json.RootElement.GetProperty("errors").EnumerateObject().Select(e => e.Name), Is.EqualTo(new[] { "crop.width" }));
    }

    // The host runs in Development, where the framework throws for binding failures (ThrowOnBadRequest): only the status is stable.
    [TestCase("kind", "huge")]
    [TestCase("crop.width", "wide")]
    [TestCase("crop.width", "")]
    public async Task LibraryMultipartEndpoint_RejectsMalformedValues(string field, string value)
    {
        using var form = ImageForm(("kind", "thumbnail"), (field, value));

        var response = await _client.PostAsync("/catalog/items/7/images", form);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    private static MultipartFormDataContent ImageForm(params (string Name, string Value)[] fields)
    {
        var form = new MultipartFormDataContent();
        var image = new ByteArrayContent([1, 2, 3]);
        image.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        form.Add(image, "image", "front.png");
        foreach (var (name, value) in fields)
            form.Add(new StringContent(value), name);
        return form;
    }

    [Test]
    public async Task HostOwnDocumentEndpoint_IsMapped()
    {
        var response = await _client.GetAsync("/health");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(json.RootElement.GetProperty("status").GetString(), Is.EqualTo("ok"));
    }

#if MOA_SINGLE_PHASE
    // With MinimalOpenApiPreCompilation=false the validation generator does not see generated endpoints.
    private const HttpStatusCode Overlength = HttpStatusCode.OK;
#else
    private const HttpStatusCode Overlength = HttpStatusCode.BadRequest;
#endif

    /// <summary>
    /// ASP.NET Core validation is per project (#128): the host's <c>AddValidation()</c> covers the endpoints
    /// mapped in the host, and the library's own registration (<c>AddCatalogValidation()</c>) covers those mapped
    /// in the library. Single-phase generation is not validated (<c>Overlength</c> is then OK).
    /// </summary>
    [TestCase("12345678", HttpStatusCode.OK)]
    [TestCase("123456789", Overlength)]
    public async Task HostEndpoint_IsValidatedByTheHostRegistration(string probe, HttpStatusCode expected)
    {
        var response = await _client.GetAsync($"/health?probe={probe}");

        Assert.That(response.StatusCode, Is.EqualTo(expected));
        if (expected == HttpStatusCode.BadRequest)
            Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("\"Probe\""));
    }

    [TestCase("twenty characters ok", HttpStatusCode.OK)]
    [TestCase("twenty-one characters!", Overlength)]
    public async Task LibraryEndpoint_IsValidatedByTheLibraryRegistration(string caption, HttpStatusCode expected)
    {
        using var form = ImageForm(("kind", "thumbnail"), ("caption", caption));

        var response = await _client.PostAsync("/catalog/items/7/images", form);

        Assert.That(response.StatusCode, Is.EqualTo(expected));
        if (expected == HttpStatusCode.BadRequest)
            Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("\"Caption\""));
    }

    /// <summary>
    /// Negative controls for the assembly-local boundary: each project's validation registration covers only the
    /// endpoints mapped in that project. The host is started without one project's generated validation resolver,
    /// which is what it gets when it calls only <c>AddValidation()</c> (host only) or only
    /// <c>AddCatalogValidation()</c> (library only). Two-phase generation only: single-phase endpoints are never
    /// validated.
    /// </summary>
#if !MOA_SINGLE_PHASE
    [TestCase("host only", HttpStatusCode.BadRequest, HttpStatusCode.OK)]
    [TestCase("library only", HttpStatusCode.OK, HttpStatusCode.BadRequest)]
    public async Task Each_registration_validates_only_the_endpoints_mapped_in_its_own_project(
        string registration, HttpStatusCode host, HttpStatusCode library)
    {
        var removedFrom = registration == "host only"
            ? typeof(Contracts.CatalogValidationExtensions).Assembly
            : typeof(MinimalOpenAPI.Samples.ClassLibrary.Host.Program).Assembly;
        var removed = 0;
        using var factory = _factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.PostConfigure<Microsoft.Extensions.Validation.ValidationOptions>(options =>
            {
                // Test-only: the resolver list is an evaluation API (ASP0029); it is used here only to start the
                // sample host without one project's registration, not by MinimalOpenAPI or the samples.
#pragma warning disable ASP0029
                foreach (var resolver in options.Resolvers.Where(resolver => resolver.GetType().Assembly == removedFrom).ToList())
                {
                    options.Resolvers.Remove(resolver);
                    removed++;
                }
#pragma warning restore ASP0029
            })));
        using var client = factory.CreateClient();
        using var form = ImageForm(("kind", "thumbnail"), ("caption", "twenty-one characters!"));

        var hostResponse = await client.GetAsync("/health?probe=123456789");
        var libraryResponse = await client.PostAsync("/catalog/items/7/images", form);

        Assert.Multiple(() =>
        {
            Assert.That(removed, Is.GreaterThan(0), "the project's generated validation resolver was registered");
            Assert.That(hostResponse.StatusCode, Is.EqualTo(host), "host endpoint");
            Assert.That(libraryResponse.StatusCode, Is.EqualTo(library), "library endpoint");
        });
    }
#endif
}