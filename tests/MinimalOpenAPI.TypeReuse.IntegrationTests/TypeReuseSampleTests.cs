using System.Net;
using System.Text;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;

using MinimalOpenAPI.Samples.TypeReuse;

namespace MinimalOpenAPI.TypeReuse.IntegrationTests;

/// <summary>
/// End-to-end coverage of <c>sample/TypeReuse</c>: component schemas mapped to existing CLR types with
/// <c>&lt;MinimalOpenApiType&gt;</c> (#111) bind and serialize in the authored wire format.
/// </summary>
[TestFixture]
public class TypeReuseSampleTests
{
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _factory = new WebApplicationFactory<Program>();
        _client = _factory.CreateClient();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task StronglyTypedIdentifier_BindsFromTheRoute_AndIsWrittenAsTheAuthoredString()
    {
        using var json = JsonDocument.Parse(await _client.GetStringAsync("/games/retail/characters"));

        var character = json.RootElement.EnumerateArray().Single();
        Assert.Multiple(() =>
        {
            Assert.That(character.GetProperty("gameContext").GetString(), Is.EqualTo("retail"));
            Assert.That(character.GetProperty("region").GetString(), Is.EqualTo("eu"), "the enum's wire value, not its member name");
            Assert.That(character.GetProperty("home").GetProperty("street").GetString(), Is.EqualTo("1 Harbour Road"),
                "the application-wide converter writes the authored Address shape");
        });
    }

    [Test]
    public async Task UnknownIdentifier_IsRejectedBeforeTheHandler()
    {
        var response = await _client.GetAsync("/games/unknown/characters");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task ExistingContract_IsReadAndWrittenInTheAuthoredShape()
    {
        const string body = """{"name":"Cora","region":"us","home":{"street":"3 Quay Street","city":"Westmouth"}}""";

        var response = await _client.PostAsync("/games/classic/characters", new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), await response.Content.ReadAsStringAsync());
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var character = json.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(character.GetProperty("gameContext").GetString(), Is.EqualTo("classic"));
            Assert.That(character.GetProperty("region").GetString(), Is.EqualTo("us"));
            Assert.That(character.GetProperty("home").GetProperty("city").GetString(), Is.EqualTo("Westmouth"));
            Assert.That(character.GetProperty("home").TryGetProperty("town", out _), Is.False, "not the CLR record's default shape");
        });
    }

    [Test]
    public async Task InvalidContract_IsRejectedByItsConverter()
    {
        const string body = """{"name":"Cora","region":"us","home":{"line1":"x","town":"y"}}""";

        var response = await _client.PostAsync("/games/classic/characters", new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task PublishedDocument_IsTheAuthoredOne()
    {
        var published = await _client.GetStringAsync("/openapi/v1.yaml");

        Assert.That(published, Does.Contain("GameContextId:").And.Contain("enum: [eu, us]"), "type reuse does not rewrite the contract");
    }
}