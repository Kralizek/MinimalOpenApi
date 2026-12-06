using Microsoft.AspNetCore.Http.HttpResults;

using MinimalOpenAPI.Samples.SmokeTest.Unions.Contracts;
using MinimalOpenAPI.Samples.SmokeTest.Unions.Endpoints;

namespace MinimalOpenAPI.Samples.SmokeTest;

/// <summary>A native schema union with a discriminator, compiled only by the .NET 11 SDK (C# 15).</summary>
public sealed class MeasureShapeHandler : MeasureShapeEndpointBase
{
    public override Task<Ok<MeasureShapeEndpointBase.OkResponse>> HandleAsync(Shape request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new MeasureShapeEndpointBase.OkResponse
        {
            Area = request switch
            {
                Circle circle => Math.Round(Math.PI * circle.Radius * circle.Radius, 2),
                Square square => square.Side * square.Side,
            },
            Shape = request,
        }));
}
