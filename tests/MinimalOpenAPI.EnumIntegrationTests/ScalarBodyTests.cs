using System.Net;

using Microsoft.AspNetCore.Http.HttpResults;

using MinimalOpenAPI.EnumIntegrationTests.ScalarBodies.Endpoints;

namespace MinimalOpenAPI.EnumIntegrationTests;

public sealed class EchoStringEndpoint : EchoStringEndpointBase
{
    public override Task<Ok<string>> HandleAsync(string request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(request));
}

public sealed class EchoNumberEndpoint : EchoNumberEndpointBase
{
    public override Task<Ok<int>> HandleAsync(int request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(request));
}

public sealed class EchoOptionalStringEndpoint : EchoOptionalStringEndpointBase
{
    public override Task<Ok<string>> HandleAsync(string? request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(request ?? "(null)"));
}

public sealed class EchoStringsEndpoint : EchoStringsEndpointBase
{
    public override Task<Ok<string[]>> HandleAsync(string[] request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(request));
}

/// <summary>
/// Top-level scalar JSON request bodies are read from the body. Before the fix the generated mapping
/// let Minimal APIs infer the query string for them, so the body was ignored.
/// </summary>
[TestFixture]
public sealed class ScalarBodyTests
{
    private TestHost _host = null!;

    [OneTimeSetUp]
    public async Task StartAsync() => _host = await TestHost.StartAsync();

    [OneTimeTearDown]
    public async Task StopAsync() => await _host.DisposeAsync();

    [TestCase("/scalar/string", "\"from-body\"", "\"from-body\"")]
    [TestCase("/scalar/number", "42", "42")]
    [TestCase("/scalar/strings", """["a","b"]""", """["a","b"]""")]
    [TestCase("/scalar/optional-string", "\"from-body\"", "\"from-body\"")]
    public async Task Scalar_bodies_are_read_from_the_body(string route, string json, string expected)
    {
        using var response = await _host.PostJsonAsync(route, json);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo(expected));
    }

    [Test]
    public async Task The_query_string_no_longer_binds_a_scalar_body()
    {
        using var response = await _host.PostJsonAsync("/scalar/string?request=from-query", "\"from-body\"");

        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("\"from-body\""));
    }

    [TestCase("/scalar/string")]
    [TestCase("/scalar/number")]
    public async Task A_missing_required_scalar_body_is_a_bad_request(string route)
    {
        using var response = await _host.PostEmptyJsonAsync(route + "?request=1");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task A_missing_optional_scalar_body_binds_null()
    {
        using var response = await _host.PostEmptyJsonAsync("/scalar/optional-string");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("\"(null)\""));
    }

    [TestCase("/scalar/string", "42")]
    [TestCase("/scalar/number", "\"forty-two\"")]
    public async Task A_scalar_body_of_the_wrong_json_type_is_a_bad_request(string route, string json)
    {
        using var response = await _host.PostJsonAsync(route, json);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }
}