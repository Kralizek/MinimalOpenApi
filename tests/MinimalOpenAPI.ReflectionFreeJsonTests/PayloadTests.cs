using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using Microsoft.Extensions.Options;

using ReflectionFree.Payloads.Contracts;

using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace ReflectionFree;

/// <summary>
/// Every payload of this project's documents round-trips over HTTP with reflection-based serialization disabled,
/// so only the generated JSON contexts can provide metadata (#128).
/// </summary>
[TestFixture]
public class PayloadTests
{
    private TestHost _host = null!;

    [OneTimeSetUp]
    public async Task StartAsync()
    {
        RequireTwoPhaseGeneration();
        Assert.That(JsonSerializer.IsReflectionEnabledByDefault, Is.False, "this project disables reflection-based serialization");
        _host = await TestHost.StartAsync(configureApp: TestHost.ExceptionCapture);
    }

    [OneTimeTearDown]
    public async Task StopAsync()
    {
        if (_host is not null)
            await _host.DisposeAsync();
    }

    [TestCase("/count", "7")]
    [TestCase("/note", "\"n\"")]
    [TestCase("/status", "\"closed\"")]
    [TestCase("/money", """{"amount":12.5}""")]
    [TestCase("/tag", """{"name":"red"}""")]
    [TestCase("/day", "\"2026-12-02\"")]
    [TestCase("/builtin/id", "\"00000000-0000-0000-0000-000000000000\"")]
    [TestCase("/builtin/id-or-null", "\"00000000-0000-0000-0000-000000000000\"")]
    [TestCase("/builtin/when", "\"1970-01-01T00:00:00+00:00\"")]
    [TestCase("/builtin/date", "\"2026-01-01\"")]
    [TestCase("/builtin/time", "\"10:00:00\"")]
    [TestCase("/builtin/link", "\"https://example.org/\"")]
    [TestCase("/builtin/ids", """["00000000-0000-0000-0000-000000000000"]""")]
    [TestCase("/builtin/scores", """{"a":1.5}""")]
    [TestCase("/v31/count", "3")]
    // ASP.NET Core writes no body for a null result value.
    [TestCase("/v31/level", "")]
    public async Task ResponsePayloadsSerialize(string route, string expected)
    {
        var response = await _host.Client.GetAsync(route);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), Exception(response));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo(expected));
    }

    [Test]
    public async Task NullablePrimitiveRequestAndResponse()
    {
        var response = await Client().PutAsync("/flag", Json("true"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), Exception(response));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("false"));
    }

    [TestCase("""{"bark":"woof"}""")]
    [TestCase("""{"meow":"purr"}""")]
    public async Task UnionRequestAndResponse(string pet)
    {
        var response = await Client().PutAsync("/pet", Json(pet));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), Exception(response));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo(pet));
    }

    [Test]
    public async Task ObjectWithNullableEnumStructAndUnionMembers()
    {
        const string order = """{"id":"1","status":"open","total":{"amount":3},"day":"2026-12-02","quantity":2,"pet":{"meow":"purr"}}""";

        var response = await _host.PostJsonAsync("/orders", order);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), Exception(response));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo(order));
    }

    [Test]
    public async Task ObjectWithNullMembers()
    {
        var response = await _host.PostJsonAsync("/orders", """{"id":"2","status":null,"total":null,"day":null,"quantity":null,"pet":null}""");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), Exception(response));
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(json.RootElement.GetProperty("id").GetString(), Is.EqualTo("2"));
    }

    [TestCase("missing", HttpStatusCode.NotFound, "\"title\":\"Missing\"")]
    [TestCase("taken", HttpStatusCode.Conflict, "\"conflictingId\":\"taken\"")]
    public async Task ProblemPayloads(string id, HttpStatusCode status, string fragment)
    {
        var response = await _host.PostJsonAsync("/orders", $$"""{"id":"{{id}}"}""");

        Assert.That(response.StatusCode, Is.EqualTo(status), Exception(response));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/problem+json"));
        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain(fragment));
    }

    [Test]
    public async Task MalformedJsonIsABadRequest()
    {
        var response = await _host.PostJsonAsync("/orders", "{");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), Exception(response));
    }

    [TestCase("""{"label":null,"detail":{"input":null}}""", HttpStatusCode.OK)]
    [TestCase("""{"label":"ok","detail":{"input":"2026-12-02"}}""", HttpStatusCode.OK)]
    [TestCase("""{"detail":{"input":null}}""", HttpStatusCode.BadRequest)]
    [TestCase("""{"label":null,"detail":{}}""", HttpStatusCode.BadRequest)]
    public async Task Required_nullable_members_need_presence_but_accept_null(string payload, HttpStatusCode expected)
    {
        using var response = await _host.PostJsonAsync("/required-nullable", payload);

        Assert.That(response.StatusCode, Is.EqualTo(expected), Exception(response));
    }

    // Unset optional members whose schema does not permit null are omitted; required members and members
    // whose schema permits null are always written, as null when unset.
    [TestCase("/presence/unset", """{"requiredName":"r","requiredNote":null,"requiredCount":0,"optionalNote":null,"optionalNullableCount":null,"optionalNullableStatus":null,"optionalNullableMoney":null}""")]
    [TestCase("/presence/set", """{"requiredName":"r","requiredNote":"n","requiredCount":1,"optionalName":"o","optionalNote":"m","optionalCount":2,"optionalNullableCount":3,"optionalFlag":false,"optionalWhen":"1970-01-01T00:00:00+00:00","optionalId":"00000000-0000-0000-0000-000000000000","optionalStatus":"open","optionalNullableStatus":"closed","optionalDog":{"bark":"woof"},"optionalChild":{"size":4},"optionalTags":["t"],"optionalScores":{"a":1.5},"optionalMoney":{"amount":5},"optionalNullableMoney":{"amount":6}}""")]
    [TestCase("/v31/presence/unset", """{"requiredName":"r","requiredNote":null,"optionalNote":null,"optionalNullableCount":null}""")]
    [TestCase("/v31/presence/set", """{"requiredName":"r","requiredNote":"n","optionalName":"o","optionalNote":"m","optionalCount":0,"optionalNullableCount":1,"optionalChild":{}}""")]
    public async Task Unset_optional_members_are_omitted_unless_their_schema_permits_null(string route, string expected)
    {
        var response = await _host.Client.GetAsync(route);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), Exception(response));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo(expected));
    }

    [Test]
    public void EveryGeneratedContextIsRegisteredBeforeAnyOtherResolver()
    {
        var chain = _host.Services.GetRequiredService<IOptions<HttpJsonOptions>>().Value.SerializerOptions.TypeInfoResolverChain;
        var names = chain.OfType<JsonSerializerContext>().Select(c => c.GetType().Name).ToList();

        Assert.That(names, Has.Some.StartsWith("PayloadsMinimalOpenApiJsonContext_"));
        Assert.That(names, Has.Some.StartsWith("Payloads31MinimalOpenApiJsonContext_"));
        Assert.That(chain, Has.None.InstanceOf<DefaultJsonTypeInfoResolver>(), "reflection is disabled");
    }

    internal static void RequireTwoPhaseGeneration()
    {
#if MOA_SINGLE_PHASE
        Assert.Ignore("Single-phase generation (MinimalOpenApiPreCompilation=false) generates no JSON contexts; see SinglePhaseTests.");
#endif
    }

    private HttpClient Client() => _host.Client;

    private static StringContent Json(string json) => new(json, System.Text.Encoding.UTF8, "application/json");

    private static string Exception(HttpResponseMessage response)
        => response.Headers.TryGetValues(TestHost.ExceptionHeader, out var values) ? "exception: " + string.Join(",", values) : "";
}