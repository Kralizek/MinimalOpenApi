// Consumer endpoint implementations. This file is compiled UNCHANGED in every generator mode
// (Baseline, Generic, Specialized); a compile failure in any mode is a source-compatibility break.
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using EnumSpike.Tests.Probe.Contracts;
using EnumSpike.Tests.Probe.Endpoints;

namespace EnumSpike.Tests;

/// <summary>Consumer-owned enum mapped with &lt;MinimalOpenApiType&gt;; owns its wire format.</summary>
[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum Switch
{
    [System.Text.Json.Serialization.JsonStringEnumMemberName("on")] On,
    [System.Text.Json.Serialization.JsonStringEnumMemberName("off")] Off,
}

internal static class Show
{
    public static string Of<T>(T? value) where T : struct => value is { } v ? v.ToString()! : "null";
    public static string Of<T>(IEnumerable<T>? values) => values is null ? "null" : "[" + string.Join(",", values) + "]";
}

public sealed class ProbeParamsEndpoint : ProbeParamsEndpointBase
{
    public override Task<Ok<BindingEcho>> HandleAsync(ShipmentState state, Parameters parameters, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new BindingEcho
        {
            Path = state.ToString(),
            Query = Show.Of(parameters.Q),
            Queries = Show.Of(parameters.Qs),
            Numeric = Show.Of(parameters.N),
            Shadow = Show.Of(parameters.Cs),
            Empty = Show.Of(parameters.E),
            Accented = Show.Of(parameters.U),
            Defaulted = Show.Of(parameters.D),
            Header = Show.Of(parameters.XState),
            Headers = Show.Of(parameters.XStates),
            Cookie = Show.Of(parameters.SessionState),
            Label = parameters.Tag,
        }));
}

public sealed class ProbeRequiredEndpoint : ProbeRequiredEndpointBase
{
    public override Task<Ok<BindingEcho>> HandleAsync(Parameters parameters, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new BindingEcho { Query = parameters.Qr.ToString(), Header = parameters.XRequired.ToString() }));
}

public sealed class ProbeHolderEndpoint : ProbeHolderEndpointBase
{
    public override Task<Ok<Holder>> HandleAsync(Holder request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(request));
}

public sealed class ProbeBodyEndpoint : ProbeBodyEndpointBase
{
    public override Task<Ok<ShipmentState>> HandleAsync(ShipmentState request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(request));
}

public sealed class ProbeStringBodyEndpoint : ProbeStringBodyEndpointBase
{
    public override Task<Ok<BindingEcho>> HandleAsync(string request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new BindingEcho { Label = request }));
}

public sealed class ProbeFormEndpoint : ProbeFormEndpointBase
{
    public override Task<Ok<BindingEcho>> HandleAsync(Request request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new BindingEcho
        {
            Path = request.State.ToString(),
            Optional = Show.Of(request.Optional),
            Queries = Show.Of(request.States),
            Label = request.Label,
        }));
}

public sealed class ProbeFormEndpointConfiguration : ProbeFormEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => endpoint.DisableAntiforgery();
}

public sealed class ProbeStatusOrPetEndpoint : ProbeStatusOrPetEndpointBase
{
    public override Task<Ok<StatusOrPet>> HandleAsync(StatusOrPet request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(request));
}

public sealed class ProbeEventEndpoint : ProbeEventEndpointBase
{
    public override Task<Ok<Event>> HandleAsync(Event request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(request));
}

/// <summary>
/// Consumer endpoint configuration with a filter written against today's argument shape
/// (context.GetArgument&lt;Parameters&gt;(1)). Opt in per request with the X-Observe header.
/// </summary>
public sealed class ProbeParamsEndpointConfiguration : ProbeParamsEndpointConfigurationBase
{
    public static readonly System.Collections.Concurrent.ConcurrentQueue<string> Observed = new();

    public override void Configure(RouteHandlerBuilder endpoint)
        => endpoint.AddEndpointFilter(async (context, next) =>
        {
            if (context.HttpContext.Request.Headers.ContainsKey("X-Observe"))
            {
                var types = string.Join(",", context.Arguments.Select(a => a?.GetType().Name ?? "null"));
                string typed;
                try
                {
                    var parameters = context.GetArgument<ProbeParamsEndpointBase.Parameters>(1);
                    var state = context.GetArgument<ShipmentState>(0);
                    typed = $"GetArgument OK ({state}, q={Show.Of(parameters.Q)})";
                }
                catch (Exception e)
                {
                    typed = "GetArgument " + e.GetType().Name;
                }

                Observed.Enqueue(types + " | " + typed);
            }

            return await next(context);
        });
}
