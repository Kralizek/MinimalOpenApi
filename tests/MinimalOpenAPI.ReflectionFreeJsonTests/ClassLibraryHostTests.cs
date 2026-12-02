using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Options;

using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace ReflectionFree;

/// <summary>
/// The ClassLibrary sample host, with reflection-based serialization disabled: libraries that generate all layers
/// (Catalog, Billing) host their own contexts, the Contracts/Endpoints split (Inventory) gets its context in the
/// endpoints library, and the host has its own document. The host only calls AddMinimalOpenApi() and
/// MapMinimalOpenApiEndpoints(): no JSON type list and no manual registration.
/// </summary>
[TestFixture]
public class ClassLibraryHostTests
{
    private WebApplicationFactory<MinimalOpenAPI.Samples.ClassLibrary.Host.Program> _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public void SetUp()
    {
        PayloadTests.RequireTwoPhaseGeneration();
        _factory = new WebApplicationFactory<MinimalOpenAPI.Samples.ClassLibrary.Host.Program>();
        _client = _factory.CreateClient();
    }

    [OneTimeTearDown]
    public void TearDown()
    {
        _client?.Dispose();
        _factory?.Dispose();
    }

    [Test]
    public void EachEndpointsProjectRegistersItsOwnContext()
    {
        var chain = _factory.Services.GetRequiredService<IOptions<HttpJsonOptions>>().Value.SerializerOptions.TypeInfoResolverChain;
        var contexts = chain.OfType<JsonSerializerContext>().Select(c => c.GetType().Assembly.GetName().Name).ToList();

        Assert.That(contexts, Is.SupersetOf(new[] { "Catalog", "Billing", "Inventory.Api", "Host" }));
        Assert.That(chain, Has.None.InstanceOf<DefaultJsonTypeInfoResolver>());
    }

    [Test]
    public async Task LibraryGeneratingAllLayers()
    {
        using var json = await GetJsonAsync("/catalog/items/42", HttpStatusCode.OK);
        Assert.That(json.RootElement.GetProperty("name").GetString(), Is.EqualTo("Item 42"));

        using var invoice = await GetJsonAsync("/billing/invoices/2", HttpStatusCode.OK);
        Assert.That(invoice.RootElement.GetProperty("total").GetDouble(), Is.EqualTo(21.0));
    }

    [Test]
    public async Task ContractsAndEndpointsSplit()
    {
        using var json = await GetJsonAsync("/inventory/stock/abc", HttpStatusCode.OK);
        Assert.That(json.RootElement.GetProperty("sku").GetString(), Is.EqualTo("abc"));
        Assert.That(json.RootElement.GetProperty("quantity").GetInt32(), Is.EqualTo(3));

        Assert.That((await _client.GetAsync("/inventory/stock/unknown")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task HostDocument()
    {
        using var json = await GetJsonAsync("/health", HttpStatusCode.OK);
        Assert.That(json.RootElement.GetProperty("status").GetString(), Is.EqualTo("ok"));
    }

    private async Task<JsonDocument> GetJsonAsync(string route, HttpStatusCode expected)
    {
        var response = await _client.GetAsync(route);
        Assert.That(response.StatusCode, Is.EqualTo(expected), await response.Content.ReadAsStringAsync());
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }
}