using Microsoft.AspNetCore.Http.HttpResults;

using MinimalOpenAPI.ValidationTests.Const.Contracts;
using MinimalOpenAPI.ValidationTests.Const.Endpoints;

namespace MinimalOpenAPI.ValidationTests;

// Handlers for const.yaml (OpenAPI 3.1): scalar const values are validated, never defaulted or fixed by the generator.

public sealed class CreateConstItemEndpoint : CreateConstItemEndpointBase
{
    public override Task<Ok<ConstEcho>> HandleAsync(Parameters parameters, ConstItem body, CancellationToken cancellationToken)
        => Echo(nameof(CreateConstItemEndpoint),
            $"mode={CreateItemEndpoint.Show(parameters.Mode)};kind={body.Kind};flag={CreateItemEndpoint.Show(body.Flag)};version={CreateItemEndpoint.Show(body.Version)};ratio={CreateItemEndpoint.Show(body.Ratio)}");

    internal static Task<Ok<ConstEcho>> Echo(string handler, string summary)
    {
        HandlerCalls.Record(handler);
        return Task.FromResult(TypedResults.Ok(new ConstEcho { Summary = summary }));
    }
}

public sealed class UploadConstEndpoint : UploadConstEndpointBase
{
    public override Task<Ok<ConstEcho>> HandleAsync(Request request, CancellationToken cancellationToken)
        => CreateConstItemEndpoint.Echo(nameof(UploadConstEndpoint), $"kind={request.Kind};level={CreateItemEndpoint.Show(request.Level)}");
}

public sealed class UploadConstEndpointConfiguration : UploadConstEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => endpoint.DisableAntiforgery();
}