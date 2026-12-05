using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using Microsoft.Extensions.Options;

using ReflectionFree.Payloads.Contracts;

using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace ReflectionFree;

/// <summary>
/// How application JSON configuration composes with the generated contexts, with reflection-based serialization
/// disabled (as under Native AOT), whether it is registered before or after <c>AddMinimalOpenApi()</c>.
/// </summary>
[TestFixture]
public class ResolverCompositionTests
{
    public enum Order { Before, After }

    [OneTimeSetUp]
    public void RequireTwoPhaseGeneration() => PayloadTests.RequireTwoPhaseGeneration();

    /// <summary>A modifier wrapped around the resolver applies to generated payloads, in either order.</summary>
    [TestCase(Order.Before)]
    [TestCase(Order.After)]
    public async Task ResolverModifiersApplyToGeneratedPayloads(Order order)
    {
        await using var host = await StartAsync(order, options =>
            options.SerializerOptions.TypeInfoResolver = options.SerializerOptions.TypeInfoResolver!.WithAddedModifier(RenameTagName));

        var response = await host.Client.GetAsync("/tag");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("""{"label":"red"}"""));
    }

    [TestCase(Order.Before, "missing", HttpStatusCode.NotFound, "title", "Missing")]
    [TestCase(Order.After, "missing", HttpStatusCode.NotFound, "title", "Missing")]
    [TestCase(Order.Before, "taken", HttpStatusCode.Conflict, "conflictingId", "taken")]
    [TestCase(Order.After, "taken", HttpStatusCode.Conflict, "conflictingId", "taken")]
    public async Task ProblemResponsesUseConfiguredMetadata(Order order, string id, HttpStatusCode status, string propertyName, string expected)
    {
        await using var host = await StartAsync(order, options =>
            options.SerializerOptions.TypeInfoResolver = options.SerializerOptions.TypeInfoResolver!.WithAddedModifier(info =>
            {
                if (info.Type == typeof(Microsoft.AspNetCore.Mvc.ProblemDetails)
                    || info.Type == typeof(Payloads.Endpoints.CreateOrderEndpointBase.ConflictResponse))
                    foreach (var property in info.Properties.Where(property => property.Name == propertyName))
                        property.Name = "custom";
            }));

        var response = await host.PostJsonAsync("/orders", $$"""{"id":"{{id}}"}""");

        Assert.That(response.StatusCode, Is.EqualTo(status));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/problem+json"));
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(json.RootElement.GetProperty("custom").GetString(), Is.EqualTo(expected));
        Assert.That(json.RootElement.TryGetProperty(propertyName, out _), Is.False);
    }

    /// <summary>A context the application inserts first keeps precedence for the types it lists, in either order.</summary>
    [TestCase(Order.Before)]
    [TestCase(Order.After)]
    public async Task ApplicationContextsInsertedFirstKeepPrecedence(Order order)
    {
        await using var host = await StartAsync(order, options =>
            options.SerializerOptions.TypeInfoResolverChain.Insert(0, ApplicationJsonContext.Default));

        var options = Options(host);

        Assert.That(options.GetTypeInfo(typeof(Tag)).OriginatingResolver, Is.SameAs(ApplicationJsonContext.Default));
        Assert.That(options.GetTypeInfo(typeof(Payloads.Contracts.Order)).OriginatingResolver, Is.Not.SameAs(ApplicationJsonContext.Default));
        Assert.That((await host.Client.GetAsync("/builtin/id")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>
    /// An application that replaces the resolver with its own context keeps it first; generated payloads are still
    /// served, by the generated contexts after it.
    /// </summary>
    [TestCase(Order.Before)]
    [TestCase(Order.After)]
    public async Task ReplacedResolversKeepPrecedenceAndGeneratedPayloadsStillWork(Order order)
    {
        await using var host = await StartAsync(order, options =>
            options.SerializerOptions.TypeInfoResolver = ApplicationJsonContext.Default);

        var options = Options(host);

        Assert.That(options.TypeInfoResolverChain[0], Is.SameAs(ApplicationJsonContext.Default));
        Assert.That(options.GetTypeInfo(typeof(Tag)).OriginatingResolver, Is.SameAs(ApplicationJsonContext.Default));
        var response = await host.PostJsonAsync("/orders", """{"id":"1","status":"open"}""");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("\"status\":\"open\""));
    }

    [TestCase(Order.Before)]
    [TestCase(Order.After)]
    public async Task ConvertersOfTheOptionsApplyToGeneratedPayloads(Order order)
    {
        await using var host = await StartAsync(order, options => options.SerializerOptions.Converters.Add(new FixedDateConverter()));

        Assert.That(await (await host.Client.GetAsync("/day")).Content.ReadAsStringAsync(), Is.EqualTo("\"fixed\""));
        Assert.That(await (await host.PostJsonAsync("/orders", """{"id":"1","day":"2026-12-02"}""")).Content.ReadAsStringAsync(),
            Does.Contain("\"day\":\"fixed\""));
    }

    [TestCase(Order.Before)]
    [TestCase(Order.After)]
    public async Task NamingPoliciesOfTheOptionsApplyToGeneratedPayloads(Order order)
    {
        await using var host = await StartAsync(order, options => options.SerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.KebabCaseUpper);

        Assert.That(await (await host.Client.GetAsync("/builtin/scores")).Content.ReadAsStringAsync(), Is.EqualTo("""{"A":1.5}"""));
    }

    private static Task<TestHost> StartAsync(Order order, Action<HttpJsonOptions> configure)
        => order == Order.Before
            ? TestHost.StartAsync(configureBeforeMinimalOpenApi: builder => builder.Services.ConfigureHttpJsonOptions(configure))
            : TestHost.StartAsync(configureBuilder: builder => builder.Services.ConfigureHttpJsonOptions(configure));

    private static JsonSerializerOptions Options(TestHost host)
        => host.Services.GetRequiredService<IOptions<HttpJsonOptions>>().Value.SerializerOptions;

    private static void RenameTagName(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Type != typeof(Tag))
            return;
        foreach (var property in typeInfo.Properties)
        {
            if (property.Name == "name")
                property.Name = "label";
        }
    }

    private sealed class FixedDateConverter : JsonConverter<DateOnly>
    {
        public override DateOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => DateOnly.MinValue;

        public override void Write(Utf8JsonWriter writer, DateOnly value, JsonSerializerOptions options) => writer.WriteStringValue("fixed");
    }
}

/// <summary>An application's own context, listing a mapped type that a generated context lists too.</summary>
[JsonSerializable(typeof(Tag))]
internal sealed partial class ApplicationJsonContext : JsonSerializerContext;