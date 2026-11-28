using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

using MinimalOpenAPI.IntegrationTests.NamedAliases.Contracts;
using MinimalOpenAPI.IntegrationTests.NamedAliases.Endpoints;

namespace MinimalOpenAPI.IntegrationTests;

/// <summary>Echoes what was bound from the route, query, header and JSON body, all typed through alias components.</summary>
public sealed class CreateAliasCustomersEndpoint : CreateAliasCustomersEndpointBase
{
    public override Task<Ok<Customer[]>> HandleAsync(string gameContext, Parameters parameters, Customer request, CancellationToken cancellationToken)
    {
        var customer = request with
        {
            Context = gameContext,
            Tenant = parameters.XTenant,
            // An omitted array query parameter binds as an empty array.
            Tags = parameters.Tag is { Length: > 0 } tags ? tags : request.Tags,
        };
        return Task.FromResult(TypedResults.Ok(Enumerable.Repeat(customer, parameters.Count ?? 1).ToArray()));
    }
}

public sealed class GetAliasLookupsEndpoint : GetAliasLookupsEndpointBase
{
    public override Task<Ok<Dictionary<string, Address>>> HandleAsync(CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new Dictionary<string, Address>
        {
            ["home"] = new() { City = "Stockholm" },
            ["work"] = new() { City = "Uppsala" },
        }));
}

public sealed class UploadAliasAvatarEndpoint : UploadAliasAvatarEndpointBase
{
    public override Task<Ok<AvatarReceipt>> HandleAsync(Request request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new AvatarReceipt { Context = request.Context, Size = request.File.Length }));
}

/// <summary>The BasicTodo host has no antiforgery middleware, so this form endpoint opts out.</summary>
public sealed class UploadAliasAvatarEndpointConfiguration : UploadAliasAvatarEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint)
        => endpoint.DisableAntiforgery();
}

/// <summary>
/// End-to-end coverage for <c>$ref</c>s to named scalar, array and dictionary components: values bind
/// from every parameter location and round-trip through JSON and multipart bodies as the underlying
/// wire types.
/// </summary>
[TestFixture]
public class NamedAliasIntegrationTests
{
    private static readonly Guid Tenant = Guid.Parse("8f7d1c2e-3b4a-4c5d-9e6f-0a1b2c3d4e5f");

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

    private static HttpRequestMessage CreateCustomers(string query, string? tenant = null, object? body = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/alias-test/contexts/retail/customers{query}")
        {
            Content = JsonContent.Create(body ?? new
            {
                context = "ignored",
                tags = new[] { "from-body" },
                book = new Dictionary<string, object> { ["home"] = new { city = "Stockholm" } },
                nickname = (string?)null,
            }),
        };
        request.Headers.Add("X-Tenant", tenant ?? Tenant.ToString());
        return request;
    }

    [Test]
    public async Task ScalarAndArrayAliases_BindFromRouteQueryAndHeader_AndRoundTripThroughJson()
    {
        var response = await _client.SendAsync(CreateCustomers("?count=2&tag=gold&tag=early"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var customers = json.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(customers.ValueKind, Is.EqualTo(JsonValueKind.Array), "the CustomerList alias is a JSON array");
            Assert.That(customers.GetArrayLength(), Is.EqualTo(2), "the PageSize alias binds as an integer");
            var customer = customers[0];
            Assert.That(customer.GetProperty("context").GetString(), Is.EqualTo("retail"), "the GameContextId alias binds from the route");
            Assert.That(customer.GetProperty("tenant").GetGuid(), Is.EqualTo(Tenant), "the TenantId alias binds from the header");
            Assert.That(customer.GetProperty("tags").EnumerateArray().Select(t => t.GetString()), Is.EqualTo(new[] { "gold", "early" }),
                "the TagList alias binds from repeated query values");
            Assert.That(customer.GetProperty("book").GetProperty("home").GetProperty("city").GetString(), Is.EqualTo("Stockholm"),
                "the AddressBook alias round-trips as a JSON object");
            Assert.That(customer.GetProperty("nickname").ValueKind, Is.EqualTo(JsonValueKind.Null), "the nullable Nickname alias accepts null");
        });
    }

    [Test]
    public async Task ArrayAlias_InTheBody_IsUsedWhenTheQueryOmitsIt()
    {
        var response = await _client.SendAsync(CreateCustomers(""));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(json.RootElement.GetArrayLength(), Is.EqualTo(1));
        Assert.That(json.RootElement[0].GetProperty("tags").EnumerateArray().Select(t => t.GetString()), Is.EqualTo(new[] { "from-body" }));
    }

    [TestCase("?count=many", null, TestName = "Invalid integer alias in the query is rejected")]
    [TestCase("", "not-a-guid", TestName = "Invalid uuid alias in the header is rejected")]
    public async Task InvalidAliasValues_AreRejectedByBinding(string query, string? tenant)
    {
        var response = await _client.SendAsync(CreateCustomers(query, tenant));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task DictionaryAlias_Response_IsAJsonObject()
    {
        var response = await _client.GetAsync("/alias-test/lookups");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(json.RootElement.GetProperty("work").GetProperty("city").GetString(), Is.EqualTo("Uppsala"));
    }

    [Test]
    public async Task ScalarAlias_BindsAsAMultipartField()
    {
        using var form = new MultipartFormDataContent
        {
            { new StringContent("classic"), "context" },
            { new ByteArrayContent(Encoding.ASCII.GetBytes("12345")), "file", "avatar.png" },
        };

        var response = await _client.PostAsync("/alias-test/avatars", form);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(json.RootElement.GetProperty("context").GetString(), Is.EqualTo("classic"));
        Assert.That(json.RootElement.GetProperty("size").GetInt64(), Is.EqualTo(5));
    }
}