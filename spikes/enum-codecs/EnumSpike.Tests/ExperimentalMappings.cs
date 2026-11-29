// Hand-written equivalents of what the generator would emit for each binding strategy (#141 §7).
// They call the SAME generated handler bases as the generated MapEndpoints, so consumer handlers are
// unchanged; only the mapping delegate differs. Mapped under /A, /B and /C prefixes.
#if ENUM_CODECS
using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using EnumSpike.Tests.Probe.Contracts;
using EnumSpike.Tests.Probe.Endpoints;
using Codecs = EnumSpike.Tests.Probe.Contracts.MinimalOpenApiEnumCodecs;
#if ENUM_MODE_GENERIC
using ShipmentStateArg = MinimalOpenAPI.Experimental.EnumParameter<EnumSpike.Tests.Probe.Contracts.ShipmentState, EnumSpike.Tests.Probe.Contracts.MinimalOpenApiEnumCodecs.ShipmentStateCodec>;
using NumericCodeArg = MinimalOpenAPI.Experimental.EnumParameter<EnumSpike.Tests.Probe.Contracts.NumericCode, EnumSpike.Tests.Probe.Contracts.MinimalOpenApiEnumCodecs.NumericCodeCodec>;
using CaseShadowArg = MinimalOpenAPI.Experimental.EnumParameter<EnumSpike.Tests.Probe.Contracts.CaseShadow, EnumSpike.Tests.Probe.Contracts.MinimalOpenApiEnumCodecs.CaseShadowCodec>;
using EmptyValueArg = MinimalOpenAPI.Experimental.EnumParameter<EnumSpike.Tests.Probe.Contracts.EmptyValue, EnumSpike.Tests.Probe.Contracts.MinimalOpenApiEnumCodecs.EmptyValueCodec>;
using AccentedArg = MinimalOpenAPI.Experimental.EnumParameter<EnumSpike.Tests.Probe.Contracts.Accented, EnumSpike.Tests.Probe.Contracts.MinimalOpenApiEnumCodecs.AccentedCodec>;
#else
using ShipmentStateArg = EnumSpike.Tests.Probe.Contracts.MinimalOpenApiEnumCodecs.ShipmentStateParameter;
using NumericCodeArg = EnumSpike.Tests.Probe.Contracts.MinimalOpenApiEnumCodecs.NumericCodeParameter;
using CaseShadowArg = EnumSpike.Tests.Probe.Contracts.MinimalOpenApiEnumCodecs.CaseShadowParameter;
using EmptyValueArg = EnumSpike.Tests.Probe.Contracts.MinimalOpenApiEnumCodecs.EmptyValueParameter;
using AccentedArg = EnumSpike.Tests.Probe.Contracts.MinimalOpenApiEnumCodecs.AccentedParameter;
#endif

namespace EnumSpike.Tests;

internal static class Project
{
    public static TEnum[]? Array<TArg, TEnum>(TArg[]? values, Func<TArg, TEnum> value)
    {
        if (values is null) return null;
        var result = new TEnum[values.Length];
        for (var i = 0; i < values.Length; i++) result[i] = value(values[i]);
        return result;
    }
}

// ── Approach A: parsable adapters + internal binding models projected to the public models ────

/// <summary>Internal binding model for ProbeParamsEndpointBase.Parameters (same names, attributes, validation).</summary>
internal sealed record ProbeParamsBindingA
{
    [FromQuery(Name = "q")] public ShipmentStateArg? Q { get; init; }
    [FromQuery(Name = "qs")] public ShipmentStateArg[]? Qs { get; init; }
    [FromQuery(Name = "n")] public NumericCodeArg? N { get; init; }
    [FromQuery(Name = "cs")] public CaseShadowArg? Cs { get; init; }
    [FromQuery(Name = "e")] public EmptyValueArg? E { get; init; }
    [FromQuery(Name = "u")] public AccentedArg? U { get; init; }
    [FromQuery(Name = "d")] public ShipmentStateArg? D { get; init; }
    [FromHeader(Name = "X-State")] public ShipmentStateArg? XState { get; init; }
    [FromHeader(Name = "X-States")] public ShipmentStateArg[]? XStates { get; init; }
    public ShipmentStateArg? SessionState { get; init; }
    [FromQuery(Name = "tag")]
    [System.ComponentModel.DataAnnotations.MinLength(3)]
    public string? Tag { get; init; }

    public ProbeParamsEndpointBase.Parameters ToPublic() => new()
    {
        Q = Q?.Value,
        Qs = Project.Array(Qs, static a => a.Value),
        N = N?.Value,
        Cs = Cs?.Value,
        E = E?.Value,
        U = U?.Value,
        D = D?.Value,
        XState = XState?.Value,
        XStates = Project.Array(XStates, static a => a.Value),
        SessionState = SessionState?.Value,
        Tag = Tag,
    };
}

internal sealed record ProbeRequiredBindingA
{
    [FromQuery(Name = "qr")] public ShipmentStateArg Qr { get; init; } = default!;
    [FromHeader(Name = "X-Required")] public ShipmentStateArg XRequired { get; init; } = default!;

    public ProbeRequiredEndpointBase.Parameters ToPublic() => new() { Qr = Qr.Value, XRequired = XRequired.Value };
}

internal sealed record ProbeFormBindingA
{
    [FromForm(Name = "state")] public required ShipmentStateArg State { get; init; }
    [FromForm(Name = "optional")] public ShipmentStateArg? Optional { get; init; }
    [FromForm(Name = "states")] public ShipmentStateArg[]? States { get; init; }
    [FromForm(Name = "label")] public string? Label { get; init; }

    public ProbeFormEndpointBase.Request ToPublic() => new()
    {
        State = State.Value,
        Optional = Optional?.Value,
        States = Project.Array(States, static a => a.Value),
        Label = Label,
    };
}

// ── Approach B: bind strings, convert with the codec inside the mapping delegate ─────────────

internal static class Convert
{
    public static ShipmentState Required(string value, string name)
        => Codecs.ShipmentStateCodec.TryParse(value, out var result) ? result : throw Bad(name, value);

    public static ShipmentState? Optional(string? value, string name)
        => value is null ? null : Required(value, name);

    public static ShipmentState[]? Many(string[]? values, string name)
    {
        if (values is null) return null;
        var result = new ShipmentState[values.Length];
        for (var i = 0; i < values.Length; i++) result[i] = Required(values[i], name);
        return result;
    }

    public static T? Optional<T>(string? value, string name, TryParse<T> parse) where T : struct
        => value is null ? null : parse(value, out var result) ? result : throw Bad(name, value);

    public delegate bool TryParse<T>(string? value, out T result);

    // Same exception type and status the framework uses for unparsable parameters (when
    // ThrowOnBadRequest is on); the response is produced by the host's exception handling.
    private static BadHttpRequestException Bad(string name, string value)
        => new($"Failed to bind parameter \"{name}\" from \"{value}\".", StatusCodes.Status400BadRequest);
}

internal sealed record ProbeParamsBindingB
{
    [FromQuery(Name = "q")] public string? Q { get; init; }
    [FromQuery(Name = "qs")] public string[]? Qs { get; init; }
    [FromQuery(Name = "n")] public string? N { get; init; }
    [FromQuery(Name = "cs")] public string? Cs { get; init; }
    [FromQuery(Name = "e")] public string? E { get; init; }
    [FromQuery(Name = "u")] public string? U { get; init; }
    [FromQuery(Name = "d")] public string? D { get; init; }
    [FromHeader(Name = "X-State")] public string? XState { get; init; }
    [FromHeader(Name = "X-States")] public string[]? XStates { get; init; }
    public string? SessionState { get; init; }
    [FromQuery(Name = "tag")]
    [System.ComponentModel.DataAnnotations.MinLength(3)]
    public string? Tag { get; init; }

    public ProbeParamsEndpointBase.Parameters ToPublic() => new()
    {
        Q = Convert.Optional(Q, "q"),
        Qs = Convert.Many(Qs, "qs"),
        N = Convert.Optional<NumericCode>(N, "n", Codecs.NumericCodeCodec.TryParse),
        Cs = Convert.Optional<CaseShadow>(Cs, "cs", Codecs.CaseShadowCodec.TryParse),
        E = Convert.Optional<EmptyValue>(E, "e", Codecs.EmptyValueCodec.TryParse),
        U = Convert.Optional<Accented>(U, "u", Codecs.AccentedCodec.TryParse),
        D = Convert.Optional(D, "d"),
        XState = Convert.Optional(XState, "X-State"),
        XStates = Convert.Many(XStates, "X-States"),
        SessionState = Convert.Optional(SessionState, "SessionState"),
        Tag = Tag,
    };
}

internal sealed record ProbeRequiredBindingB
{
    [FromQuery(Name = "qr")] public string Qr { get; init; } = default!;
    [FromHeader(Name = "X-Required")] public string XRequired { get; init; } = default!;

    public ProbeRequiredEndpointBase.Parameters ToPublic() => new()
    {
        Qr = Convert.Required(Qr, "qr"),
        XRequired = Convert.Required(XRequired, "X-Required"),
    };
}

internal sealed record ProbeFormBindingB
{
    [FromForm(Name = "state")] public required string State { get; init; }
    [FromForm(Name = "optional")] public string? Optional { get; init; }
    [FromForm(Name = "states")] public string[]? States { get; init; }
    [FromForm(Name = "label")] public string? Label { get; init; }

    public ProbeFormEndpointBase.Request ToPublic() => new()
    {
        State = Convert.Required(State, "state"),
        Optional = Convert.Optional(Optional, "optional"),
        States = Convert.Many(States, "states"),
        Label = Label,
    };
}

// ── Approach C probes ───────────────────────────────────────────────────────────────────────

/// <summary>C1: a C# 14 static extension TryParse on the enum. Minimal APIs ignore it (enums use Enum.TryParse).</summary>
public static class ShipmentStateExtensionParsing
{
    extension(ShipmentState)
    {
        public static bool TryParse(string? s, out ShipmentState result) => Codecs.ShipmentStateCodec.TryParse(s, out result);
    }
}

/// <summary>C2: custom BindAsync binding model; binding and errors are reimplemented by MOA.</summary>
internal sealed class ProbeRequiredBindingC : IBindableFromHttpContext<ProbeRequiredBindingC>
{
    public required ProbeRequiredEndpointBase.Parameters Value { get; init; }

    public static ValueTask<ProbeRequiredBindingC?> BindAsync(HttpContext context, ParameterInfo parameter)
    {
        var query = context.Request.Query["qr"];
        var header = context.Request.Headers["X-Required"];
        // Returning null for a non-nullable parameter makes the framework answer 400.
        if (query.Count != 1 || header.Count != 1
            || !Codecs.ShipmentStateCodec.TryParse(query[0], out var qr)
            || !Codecs.ShipmentStateCodec.TryParse(header[0], out var xr))
            return ValueTask.FromResult<ProbeRequiredBindingC?>(null);
        return ValueTask.FromResult<ProbeRequiredBindingC?>(new ProbeRequiredBindingC
        {
            Value = new ProbeRequiredEndpointBase.Parameters { Qr = qr, XRequired = xr },
        });
    }
}

internal static class ObjectExtensions
{
    public static T? As<T>(this object? value) where T : class => value as T;
}

internal static class ExperimentalMappings
{
    public static void Map(IEndpointRouteBuilder app)
    {
        // A
        var a = app.MapGroup("/A");
        var aParams = a.MapGet("/params/{state}", static (ShipmentStateArg state, [AsParameters] ProbeParamsBindingA parameters, ProbeParamsEndpointBase handler, CancellationToken ct)
            => handler.HandleAsync(state.Value, parameters.ToPublic(), ct)).WithName("A.probeParams")
            .Produces<BindingEcho>(StatusCodes.Status200OK);
        // As the generated mapping does: application configuration applies to the endpoint.
        app.ServiceProvider.GetService(typeof(ProbeParamsEndpointConfigurationBase)).As<ProbeParamsEndpointConfigurationBase>()?.Configure(aParams);
        a.MapGet("/required", static ([AsParameters] ProbeRequiredBindingA parameters, ProbeRequiredEndpointBase handler, CancellationToken ct)
            => handler.HandleAsync(parameters.ToPublic(), ct)).WithName("A.probeRequired");
        a.MapPost("/form", static ([FromForm] ProbeFormBindingA request, ProbeFormEndpointBase handler, CancellationToken ct)
            => handler.HandleAsync(request.ToPublic(), ct)).WithName("A.probeForm").DisableAntiforgery();

        // A + filter shim: application filters see the public argument shapes.
        var shim = app.MapGroup("/AS");
        // A group-level application filter (as on the group MapMinimalOpenApiEndpoints returns).
        shim.AddEndpointFilter(static (context, next) =>
        {
            if (context.HttpContext.Request.Headers.ContainsKey("X-Observe"))
                ProbeParamsEndpointConfiguration.Observed.Enqueue("group filter: " + string.Join(",", context.Arguments.Select(a => a?.GetType().Name ?? "null")));
            return next(context);
        });
        var shimParams = shim.MapGet("/params/{state}", static (ShipmentStateArg state, [AsParameters] ProbeParamsBindingA parameters, ProbeParamsEndpointBase handler, CancellationToken ct)
            => handler.HandleAsync(state.Value, parameters.ToPublic(), ct)).WithName("AS.probeParams")
            .Produces<BindingEcho>(StatusCodes.Status200OK);
        // Outermost endpoint filter: re-present the arguments with the public handler types. Typed
        // invocation contexts reject arguments of another type, so a new context is created.
        shimParams.AddEndpointFilter(static (context, next) => next(EndpointFilterInvocationContext.Create(
            context.HttpContext,
            context.GetArgument<ShipmentStateArg>(0).Value,
            context.GetArgument<ProbeParamsBindingA>(1).ToPublic(),
            context.GetArgument<ProbeParamsEndpointBase>(2),
            context.GetArgument<CancellationToken>(3))));
        app.ServiceProvider.GetService(typeof(ProbeParamsEndpointConfigurationBase)).As<ProbeParamsEndpointConfigurationBase>()?.Configure(shimParams);
        // Innermost endpoint filter: invoke the handler with the public arguments (short-circuit).
        // Minimal APIs run filters even when binding failed and only skip the handler in the final
        // invocation (status >= 400); the shim must mirror that check or it would run the handler
        // with default arguments.
        shimParams.AddEndpointFilter(static async (context, next) =>
            context.HttpContext.Response.StatusCode >= 400
                ? Results.Empty
                : await context.GetArgument<ProbeParamsEndpointBase>(2).HandleAsync(
                    context.GetArgument<ShipmentState>(0),
                    context.GetArgument<ProbeParamsEndpointBase.Parameters>(1),
                    context.GetArgument<CancellationToken>(3)));

        // Validation sanity check: a user-code endpoint with a validated parameter.
        app.MapGet("/V/{x}", static ([System.ComponentModel.DataAnnotations.MinLength(3)] string x) => TypedResults.Ok(x)).WithName("V.sanity");

        // B
        var b = app.MapGroup("/B");
        var bParams = b.MapGet("/params/{state}", static (string state, [AsParameters] ProbeParamsBindingB parameters, ProbeParamsEndpointBase handler, CancellationToken ct)
            => handler.HandleAsync(Convert.Required(state, "state"), parameters.ToPublic(), ct)).WithName("B.probeParams")
            .Produces<BindingEcho>(StatusCodes.Status200OK);
        app.ServiceProvider.GetService(typeof(ProbeParamsEndpointConfigurationBase)).As<ProbeParamsEndpointConfigurationBase>()?.Configure(bParams);
        b.MapGet("/required", static ([AsParameters] ProbeRequiredBindingB parameters, ProbeRequiredEndpointBase handler, CancellationToken ct)
            => handler.HandleAsync(parameters.ToPublic(), ct)).WithName("B.probeRequired");
        b.MapPost("/form", static ([FromForm] ProbeFormBindingB request, ProbeFormEndpointBase handler, CancellationToken ct)
            => handler.HandleAsync(request.ToPublic(), ct)).WithName("B.probeForm").DisableAntiforgery();

        // C
        var c = app.MapGroup("/C");
        c.MapGet("/extension/{state}", static (ShipmentState state) => TypedResults.Ok(new BindingEcho { Path = state.ToString() })).WithName("C.extension");
        c.MapGet("/required", static (ProbeRequiredBindingC parameters, ProbeRequiredEndpointBase handler, CancellationToken ct)
            => handler.HandleAsync(parameters.Value, ct)).WithName("C.probeRequired");
    }
}
#endif
