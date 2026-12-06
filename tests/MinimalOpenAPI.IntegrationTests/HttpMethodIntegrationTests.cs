using System.Net;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

using MinimalOpenAPI.IntegrationTests.HttpMethods.Endpoints;

namespace MinimalOpenAPI.IntegrationTests;

public sealed class HeadResourceEndpoint : HeadResourceEndpointBase
{
    public override Task<Ok> HandleAsync(CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok());
}

public sealed class OptionsResourceEndpoint : OptionsResourceEndpointBase
{
    public override Task<NoContent> HandleAsync(CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.NoContent());
}

public sealed class TraceResourceEndpoint : TraceResourceEndpointBase
{
    public override Task<Accepted> HandleAsync(CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Accepted((string?)null));
}

[TestFixture]
public class HttpMethodIntegrationTests
{
    [TestCase("HEAD", HttpStatusCode.OK)]
    [TestCase("OPTIONS", HttpStatusCode.NoContent)]
    [TestCase("TRACE", HttpStatusCode.Accepted)]
    [TestCase("GET", HttpStatusCode.MethodNotAllowed)]
    public async Task PathDispatchesOnlyToAuthoredMethods(string method, HttpStatusCode status)
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), "/http-method-test");
        using var response = await client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(status));
    }
}