using Microsoft.AspNetCore.Http.HttpResults;

using MinimalOpenAPI.Samples.ClassLibrary.Host.Health.Contracts;
using MinimalOpenAPI.Samples.ClassLibrary.Host.Health.Endpoints;

namespace MinimalOpenAPI.Samples.ClassLibrary.Host;

/// <summary>Handles <c>GET /health</c>, declared by the host's own OpenAPI document. The optional <c>probe</c> query value is validated by the host's <c>AddValidation()</c>.</summary>
public sealed class GetHealthHandler : GetHealthEndpointBase
{
    public override Task<Ok<Health.Contracts.Health>> HandleAsync(Parameters parameters, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new Health.Contracts.Health { Status = "ok" }));
}