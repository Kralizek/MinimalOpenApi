using System.Collections.Concurrent;

using Microsoft.AspNetCore.Http.HttpResults;

using MinimalOpenAPI.EnumIntegrationTests.Binding.Contracts;
using MinimalOpenAPI.EnumIntegrationTests.Binding.Endpoints;

namespace MinimalOpenAPI.EnumIntegrationTests;

// Ordinary handler implementations: they compile unchanged against the generated bases, whatever
// the endpoint mapping binds.

public sealed class BindParametersEndpoint : BindParametersEndpointBase
{
    public override Task<Ok<BindingEcho>> HandleAsync(ShipmentState state, Parameters parameters, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new BindingEcho
        {
            Path = state,
            Q = parameters.Q,
            Qs = parameters.Qs,
            N = parameters.N,
            E = parameters.E,
            U = parameters.U,
            Header = parameters.XState,
            HeaderCode = parameters.XCode,
            Headers = parameters.XStates,
            Cookie = parameters.SessionState,
            CookieCode = parameters.SessionCode,
            Text = parameters.Tag,
            Region = parameters.Region,
        }));
}

public sealed class BindRequiredEndpoint : BindRequiredEndpointBase
{
    public override Task<Ok<BindingEcho>> HandleAsync(Parameters parameters, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new BindingEcho { Q = parameters.Qr, Header = parameters.XRequired }));
}

public sealed class BindCookieCountEndpoint : BindCookieCountEndpointBase
{
    public override Task<Ok<int>> HandleAsync(Parameters parameters, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(parameters.VisitCount));
}

public readonly record struct Device(string Name)
{
    public static bool TryParse(string value, IFormatProvider? provider, out Device device)
    {
        device = new(value);
        return value is "desktop" or "mobile";
    }
}

public sealed class BindCookieDeviceEndpoint : BindCookieDeviceEndpointBase
{
    public override Task<Ok<BindingEcho>> HandleAsync(Parameters parameters, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new BindingEcho { Text = parameters.DeviceId?.Name }));
}

public sealed class BindFormEndpoint : BindFormEndpointBase
{
    public override Task<Ok<BindingEcho>> HandleAsync(Request request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new BindingEcho
        {
            Path = request.State,
            Optional = request.Optional,
            Qs = request.States,
            Text = request.Label,
            Kind = request.Metadata?.Kind,
            Region = request.Metadata?.Note,
            File = request.File?.FileName,
        }));
}

public sealed class BindOptionalFormEndpoint : BindOptionalFormEndpointBase
{
    public override Task<Ok<BindingEcho>> HandleAsync(Request request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new BindingEcho { Optional = request.Optional, Text = "bound" }));
}

public sealed class BindPlainEndpoint : BindPlainEndpointBase
{
    public override Task<Ok<BindingEcho>> HandleAsync(int id, Parameters parameters, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new BindingEcho { Text = $"{id}:{parameters.Name}", Region = parameters.Tag ?? "(null)" }));
}

public sealed class BindPlainFormEndpoint : BindPlainFormEndpointBase
{
    public override Task<Ok<BindingEcho>> HandleAsync(Request request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new BindingEcho { Text = request.Label }));
}

/// <summary>Records the argument types endpoint filters observe, for requests carrying <see cref="Header"/>.</summary>
internal static class ObservedArguments
{
    public const string Header = "X-Observe";

    public static ConcurrentDictionary<string, string> ByRequest { get; } = new();

    /// <summary>What a filter reads with <c>GetHandlerArgument</c>, by request.</summary>
    public static ConcurrentDictionary<string, string> HandlerArguments { get; } = new();

    public static void Observe(RouteHandlerBuilder endpoint)
        => endpoint.AddEndpointFilter(static (context, next) =>
        {
            if (context.HttpContext.Request.Headers.TryGetValue(Header, out var key))
                ByRequest[key.ToString()] = string.Join(",", context.Arguments.Select(static a => a?.GetType().Name ?? "null"));
            return next(context);
        });
}

public sealed class BindParametersEndpointConfiguration : BindParametersEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint)
    {
        ObservedArguments.Observe(endpoint);
        endpoint.AddEndpointFilter(static (context, next) =>
        {
            if (context.HttpContext.Request.Headers.TryGetValue(ObservedArguments.Header, out var key))
            {
                var state = context.GetHandlerArgument<ShipmentState>(0);
                var parameters = context.GetHandlerArgument<BindParametersEndpointBase.Parameters>(1);
                ObservedArguments.HandlerArguments[key.ToString()] = $"{state}:{parameters.Q}:{string.Join("+", parameters.Qs ?? [])}";
            }

            return next(context);
        });
    }
}

public sealed class BindPlainEndpointConfiguration : BindPlainEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint)
    {
        ObservedArguments.Observe(endpoint);
        endpoint.AddEndpointFilter(static (context, next) =>
        {
            if (context.HttpContext.Request.Headers.TryGetValue(ObservedArguments.Header, out var key))
                ObservedArguments.HandlerArguments[key.ToString()] = $"{context.GetHandlerArgument<int>(0)}:{context.GetHandlerArgument<BindPlainEndpointBase.Parameters>(1).Name}";
            return next(context);
        });
    }
}

public sealed class BindFormEndpointConfiguration : BindFormEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint)
    {
        endpoint.DisableAntiforgery();
        ObservedArguments.Observe(endpoint);
    }
}

public sealed class BindOptionalFormEndpointConfiguration : BindOptionalFormEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => endpoint.DisableAntiforgery();
}

public sealed class BindPlainFormEndpointConfiguration : BindPlainFormEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => endpoint.DisableAntiforgery();
}