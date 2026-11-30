using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.HttpResults;

using MinimalOpenAPI.UnionCompatibilityTests.Generated.Contracts;
using MinimalOpenAPI.UnionCompatibilityTests.Generated.Endpoints;

namespace MinimalOpenAPI.UnionCompatibilityTests;

[TestFixture]
public sealed class UnionHttpCompatibilityTests
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddMinimalOpenApi();
        builder.Services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.TypeInfoResolver = JsonTypeInfoResolver.Combine(
                UnionJsonContext.Default,
                new DefaultJsonTypeInfoResolver()));

        _app = builder.Build();
        _app.MapMinimalOpenApiEndpoints();
        _app.MapPost("/primitive", static (Primitive payload, HttpContext context) => Echo(context, payload));
        _app.MapPost("/animal", static (Animal payload, HttpContext context) => Echo(context, payload));
        _app.MapPost("/event", static (Event payload, HttpContext context) => Echo(context, payload));
        _app.MapPost("/generated-pet", static (GeneratedPet payload, HttpContext context) =>
            EchoGenerated(context, payload, payload.Value?.GetType().Name));
        _app.MapPost("/id-or-pet", static (IdOrPet payload, HttpContext context) =>
            EchoGenerated(context, payload, payload.Value?.GetType().Name));
        _app.MapPost("/flag-or-pet", static (FlagOrPet payload, HttpContext context) =>
            EchoGenerated(context, payload, payload.Value?.GetType().Name));
        _app.MapPost("/status-or-pet", static (StatusOrPet payload, HttpContext context) =>
            EchoGenerated(context, payload, payload.Value?.GetType().Name));
        _app.MapPost("/switch-or-flag", static (SwitchOrFlag payload, HttpContext context) =>
            EchoGenerated(context, payload, payload.Value?.GetType().Name));
        _app.MapPost("/mapped-pet", static (MappedPet payload, HttpContext context) =>
            EchoGenerated(context, payload, payload.Value?.GetType().Name));
        _app.MapPost("/generated-event", static (GeneratedEvent payload, HttpContext context) =>
            EchoGenerated(context, payload, payload.Value?.GetType().Name));
        _app.MapPost("/generated-labels", static (GeneratedLabels payload) => TypedResults.Ok(new
        {
            payload,
            cases = payload.Labels.ToDictionary(label => label.Key, label => label.Value.Value?.GetType().Name),
        }));
        _app.MapPost("/generated-value", static (GeneratedValue payload, HttpContext context) =>
            EchoGenerated(context, payload, payload.Value?.GetType().Name));

        await _app.StartAsync();
        var address = _app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.Single();
        _client = new HttpClient { BaseAddress = new Uri(address) };
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Test]
    public void UsesSystemTextJson11AndTheExpectedUnionMarker()
    {
        var assembly = typeof(JsonSerializer).Assembly;
        Assert.That(assembly.GetName().Version?.Major, Is.EqualTo(11));
#if NET10_0
        Assert.That(Path.GetFullPath(assembly.Location), Does.StartWith(Path.GetFullPath(AppContext.BaseDirectory)));
#else
        Assert.That(Path.GetFullPath(assembly.Location), Does.Not.StartWith(Path.GetFullPath(AppContext.BaseDirectory)));
#endif
        Assert.That(
            typeof(Primitive).IsDefined(typeof(System.Runtime.CompilerServices.UnionAttribute), inherit: false),
            Is.True);
    }

    [TestCase("42", "Int32")]
    [TestCase("true", "Boolean")]
    public Task PrimitiveCases_RoundTripThroughMinimalApi(string json, string expectedCase)
        => AssertRoundTripAsync("/primitive", json, expectedCase);

    [TestCase("""{"name":"Rex","breed":"Husky"}""", "Dog")]
    [TestCase("""{"name":"Mog","lives":9}""", "Cat")]
    public Task StructuralCases_RoundTripThroughMinimalApi(string json, string expectedCase)
        => AssertRoundTripAsync("/animal", json, expectedCase);

    [TestCase("""{"name":"Unknown"}""")]
    [TestCase("""{"name":"Unknown","breed":"Husky","lives":9}""")]
    public Task StructuralCasesWithoutOneDistinctMatch_ReturnBadRequest(string json)
        => AssertRejectedAsync("/animal", json);

    [TestCase("""{"id":42,"kind":"created"}""", "Created")]
    [TestCase("""{"kind":"deleted","id":42}""", "Deleted")]
    public Task DiscriminatorCases_RoundTripWithoutChangingTheWireShape(string json, string expectedCase)
        => AssertRoundTripAsync("/event", json, expectedCase);

    [TestCase("""{"id":42}""")]
    [TestCase("""{"id":42,"kind":"unknown"}""")]
    [TestCase("""{"kind":"created","kind":"deleted","id":42}""")]
    public Task MissingUnknownOrDuplicateDiscriminators_ReturnBadRequest(string json)
        => AssertRejectedAsync("/event", json);

    [TestCase("""{"name":"Rex","breed":"Husky"}""", "GeneratedDog")]
    [TestCase("""{"name":"Mog","lives":9}""", "GeneratedCat")]
    public Task GeneratedStructuralUnion_RoundTripsThroughMinimalApi(string json, string expectedCase)
        => AssertRoundTripAsync("/generated-pet", json, expectedCase);

    [TestCase("""{"name":"Rex","breed":"Husky"}""", "GeneratedDog")]
    [TestCase("""{"name":"Tweety","wingspan":20}""", "Bird")]
    public Task UnionWithAMappedCase_RoundTripsTheExistingClrType(string json, string expectedCase)
        => AssertRoundTripAsync("/mapped-pet", json, expectedCase);

    [TestCase("""{"name":"Unknown"}""")]
    [TestCase("""{"name":"Unknown","breed":"Husky","wingspan":20}""")]
    public Task UnionWithAMappedCase_RejectsAmbiguousPayloads(string json)
        => AssertRejectedAsync("/mapped-pet", json);

    [TestCase("/id-or-pet", "\"pet-42\"", "String")]
    [TestCase("/id-or-pet", """{"name":"Rex","breed":"Husky"}""", "GeneratedDog")]
    [TestCase("/flag-or-pet", "true", "Boolean")]
    [TestCase("/flag-or-pet", """{"name":"Rex","breed":"Husky"}""", "GeneratedDog")]
    [TestCase("/status-or-pet", """{"name":"Rex","breed":"Husky"}""", "GeneratedDog")]
    [TestCase("/status-or-pet", """{"name":"Mog","lives":9}""", "GeneratedCat")]
    [TestCase("/switch-or-flag", "\"on\"", "Switch")]
    [TestCase("/switch-or-flag", "false", "Boolean")]
    public Task MixedScalarAndObjectUnion_RoundTrips(string route, string json, string expectedCase)
        => AssertRoundTripAsync(route, json, expectedCase);

    [TestCase("/status-or-pet", "\"available\"", "PetStatus")]
    [TestCase("/status-or-pet", "\"adopted\"", "PetStatus")]
    [TestCase("/status-or-pet", "\"on-hold\"", "PetStatus")]
    public Task EnumAndObjectUnion_RoundTripsTheAuthoredEnumValue(string route, string json, string expectedCase)
        => AssertRoundTripAsync(route, json, expectedCase);

    // #141: the enum case reads the same spellings as the enum everywhere else (C# names, unambiguous
    // case-insensitive matches, surrounding white space) and is written with its authored value.
    [TestCase("\"OnHold\"")]
    [TestCase("\"ON-HOLD\"")]
    [TestCase("\"onhold\"")]
    [TestCase("\" on-hold \"")]
    public async Task EnumAndObjectUnion_ReadsEnumAliasesAndWritesTheAuthoredValue(string json)
    {
        using var response = await PostJsonAsync("/status-or-pet", json);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Headers.GetValues("X-Union-Case").Single(), Is.EqualTo("PetStatus"));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("\"on-hold\""));
    }

    [TestCase("/id-or-pet", "42")]
    [TestCase("/id-or-pet", "true")]
    [TestCase("/id-or-pet", """{"name":"Rex"}""")]
    [TestCase("/flag-or-pet", "\"yes\"")]
    [TestCase("/status-or-pet", "\"unknown\"")]
    [TestCase("/status-or-pet", "true")]
    [TestCase("/status-or-pet", "1")]
    [TestCase("/status-or-pet", "\"2\"")]
    [TestCase("/status-or-pet", "\"On Hold\"")]
    [TestCase("/status-or-pet", """{"name":"Rex","breed":"Husky","lives":9}""")]
    [TestCase("/switch-or-flag", "\"maybe\"")]
    public Task MixedScalarAndObjectUnion_RejectsUnclassifiablePayloads(string route, string json)
        => AssertRejectedAsync(route, json);

    [TestCase("\"available\"", "\"status:Available\"")]
    [TestCase("""{"name":"Rex","breed":"Husky"}""", """{"name":"Rex","breed":"Husky"}""")]
    [TestCase("""{"name":"Mog","lives":9}""", "\"cat:Mog\"")]
    public async Task GeneratedEndpoint_BindsAndReturnsComponentUnions(string json, string expected)
    {
        using var response = await PostJsonAsync("/adoptions", json);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo(expected));
    }

    [TestCase("""{"id":42,"kind":"created"}""", "GeneratedCreated")]
    [TestCase("""{"kind":"deleted","id":42}""", "GeneratedDeleted")]
    public Task GeneratedDiscriminatorUnion_PreservesAuthoredWireShape(string json, string expectedCase)
        => AssertRoundTripAsync("/generated-event", json, expectedCase);

    [TestCase("42", "Int32")]
    [TestCase("true", "Boolean")]
    public Task GeneratedPrimitiveUnion_RoundTripsThroughMinimalApi(string json, string expectedCase)
        => AssertRoundTripAsync("/generated-value", json, expectedCase);

    [TestCase("""{"name":"Unknown"}""")]
    [TestCase("""{"name":"Unknown","breed":"Husky","lives":9}""")]
    public Task GeneratedStructuralUnion_RejectsAmbiguousPayloads(string json)
        => AssertRejectedAsync("/generated-pet", json);

    [TestCase("""{"id":42}""")]
    [TestCase("""{"id":42,"kind":"unknown"}""")]
    [TestCase("""{"kind":"created","kind":"deleted","id":42}""")]
    [TestCase("""{"kind":"created","Kind":"deleted","id":42}""")]
    public Task GeneratedDiscriminatorUnion_RejectsInvalidDiscriminators(string json)
        => AssertRejectedAsync("/generated-event", json);

    [TestCase("""{"values":[{"name":"Mog","choices":[42,true]}]}""", "\"Mog:42\"")]
    [TestCase("""{"values":[{"count":1}]}""", "true")]
    public async Task GeneratedEndpoint_BindsNestedCasesAndReturnsAnInlineUnion(string json, string expected)
    {
        using var response = await PostJsonAsync("/generated-echo", json);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo(expected));
    }

    [Test]
    public async Task GeneratedEndpoint_PreservesTheOtherHttpResult()
    {
        using var response = await PostJsonAsync("/generated-echo", """{"values":[]}""");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
    }

    [Test]
    public async Task GeneratedDictionaryOfUnions_ClassifiesEachValue()
    {
        const string json = """{"labels":{"plain":{"text":"urgent"},"styled":{"icon":"fragile"}}}""";

        using var response = await PostJsonAsync("/generated-labels", json);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        Assert.That(JsonNode.DeepEquals(body["payload"], JsonNode.Parse(json)), Is.True, body.ToJsonString());
        Assert.That(body["cases"]!["plain"]!.GetValue<string>(), Does.EndWith("Case1"));
        Assert.That(body["cases"]!["styled"]!.GetValue<string>(), Does.EndWith("Case2"));
    }

    [TestCase("""{"labels":{"bad":42}}""")]
    [TestCase("""{"labels":{"bad":{"other":"neither case"}}}""")]
    [TestCase("""{"labels":{"bad":{"text":"both","icon":"cases"}}}""")]
    public Task GeneratedDictionaryOfUnions_RejectsUnclassifiableValues(string json)
        => AssertRejectedAsync("/generated-labels", json);

    private async Task AssertRoundTripAsync(string route, string json, string expectedCase)
    {
        using var response = await PostJsonAsync(route, json);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Headers.GetValues("X-Union-Case").Single(), Is.EqualTo(expectedCase));

        var actualJson = await response.Content.ReadAsStringAsync();
        Assert.That(JsonNode.DeepEquals(JsonNode.Parse(json), JsonNode.Parse(actualJson)), Is.True);
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/json"));
    }

    public sealed class AdoptPetHandler : AdoptPetEndpointBase
    {
        public override Task<Ok<IdOrPet>> HandleAsync(StatusOrPet request, CancellationToken cancellationToken)
        {
            IdOrPet result = request.Value switch
            {
                PetStatus status => $"status:{status}",
                GeneratedDog dog => dog,
                GeneratedCat cat => $"cat:{cat.Name}",
                _ => throw new InvalidOperationException("Unclassified union case."),
            };
            return Task.FromResult(TypedResults.Ok(result));
        }
    }

    public sealed class EchoUnionHandler : EchoUnionEndpointBase
    {
        public override Task<Results<Ok<EchoUnionEndpointBaseStatus200Union>, NoContent>> HandleAsync(
            Request request, CancellationToken cancellationToken)
        {
            Results<Ok<EchoUnionEndpointBaseStatus200Union>, NoContent> result = request.Values.FirstOrDefault().Value switch
            {
                EchoUnionEndpointBaseRequestValuesItemUnionCase1 named =>
                    TypedResults.Ok<EchoUnionEndpointBaseStatus200Union>($"{named.Name}:{named.Choices?[0].Value}"),
                EchoUnionEndpointBaseRequestValuesItemUnionCase2 => TypedResults.Ok<EchoUnionEndpointBaseStatus200Union>(true),
                _ => TypedResults.NoContent()
            };
            return Task.FromResult(result);
        }
    }

    private async Task AssertRejectedAsync(string route, string json)
    {
        using var response = await PostJsonAsync(route, json);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    private async Task<HttpResponseMessage> PostJsonAsync(string route, string json)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        return await _client.PostAsync(route, content);
    }

    private static IResult Echo<T>(HttpContext context, T payload)
    {
        context.Response.Headers["X-Union-Case"] = payload switch
        {
            Primitive value => value.Value?.GetType().Name ?? "none",
            Animal value => value.Value?.GetType().Name ?? "none",
            Event value => value.Value?.GetType().Name ?? "none",
            _ => throw new InvalidOperationException($"Unexpected union type '{typeof(T)}'.")
        };

        return TypedResults.Ok(payload);
    }

    private static IResult EchoGenerated<T>(HttpContext context, T payload, string? caseName)
    {
        context.Response.Headers["X-Union-Case"] = caseName ?? "none";
        return TypedResults.Ok(payload);
    }
}