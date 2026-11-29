using System.Text;
using BenchmarkDotNet.Attributes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MinimalOpenAPI.Experimental;
using B = Bench.Baseline.Enums.Contracts;
using G = Bench.Generic.Enums.Contracts;
using GC_ = Bench.Generic.Enums.Contracts.MinimalOpenApiEnumCodecs;
using S = Bench.Specialized.Enums.Contracts;
using SC = Bench.Specialized.Enums.Contracts.MinimalOpenApiEnumCodecs;

namespace EnumSpike.Benchmarks;

// ── Public handler-facing models (as generated today): identical shape for every variant ─────

public sealed record NativeParams
{
    [FromQuery(Name = "a")] public B.Size3 A { get; init; }
    [FromQuery(Name = "b")] public B.Size100? Bv { get; init; }
    [FromQuery(Name = "c")] public B.Size500? C { get; init; }
    [FromQuery(Name = "list")] public B.Size20[]? List { get; init; }
    [FromHeader(Name = "X-Mode")] public B.Size3? Mode { get; init; }
}

public sealed record GParams { public G.Size3 A { get; init; } public G.Size100? Bv { get; init; } public G.Size500? C { get; init; } public G.Size20[]? List { get; init; } public G.Size3? Mode { get; init; } }
public sealed record SParams { public S.Size3 A { get; init; } public S.Size100? Bv { get; init; } public S.Size500? C { get; init; } public S.Size20[]? List { get; init; } public S.Size3? Mode { get; init; } }

public sealed record NativeForm
{
    [FromForm(Name = "state")] public required B.Size20 State { get; init; }
    [FromForm(Name = "list")] public B.Size20[]? List { get; init; }
    [FromForm(Name = "label")] public string? Label { get; init; }
}

public sealed record SForm { public required S.Size20 State { get; init; } public S.Size20[]? List { get; init; } public string? Label { get; init; } }

// ── Internal binding models per strategy ───────────────────────────────────────────────────

internal sealed record GenericBinding
{
    [FromQuery(Name = "a")] public EnumParameter<G.Size3, GC_.Size3Codec> A { get; init; }
    [FromQuery(Name = "b")] public EnumParameter<G.Size100, GC_.Size100Codec>? Bv { get; init; }
    [FromQuery(Name = "c")] public EnumParameter<G.Size500, GC_.Size500Codec>? C { get; init; }
    [FromQuery(Name = "list")] public EnumParameter<G.Size20, GC_.Size20Codec>[]? List { get; init; }
    [FromHeader(Name = "X-Mode")] public EnumParameter<G.Size3, GC_.Size3Codec>? Mode { get; init; }

    public GParams ToPublic() => new() { A = A.Value, Bv = Bv?.Value, C = C?.Value, List = EnumParameter.Unwrap(List), Mode = Mode?.Value };
}

internal sealed record SpecializedBinding
{
    [FromQuery(Name = "a")] public SC.Size3Parameter A { get; init; }
    [FromQuery(Name = "b")] public SC.Size100Parameter? Bv { get; init; }
    [FromQuery(Name = "c")] public SC.Size500Parameter? C { get; init; }
    [FromQuery(Name = "list")] public SC.Size20Parameter[]? List { get; init; }
    [FromHeader(Name = "X-Mode")] public SC.Size3Parameter? Mode { get; init; }

    public SParams ToPublic()
    {
        S.Size20[]? list = null;
        if (List is { } l) { list = new S.Size20[l.Length]; for (var i = 0; i < l.Length; i++) list[i] = l[i].Value; }
        return new() { A = A.Value, Bv = Bv?.Value, C = C?.Value, List = list, Mode = Mode?.Value };
    }
}

internal sealed record StringBinding
{
    [FromQuery(Name = "a")] public string A { get; init; } = default!;
    [FromQuery(Name = "b")] public string? Bv { get; init; }
    [FromQuery(Name = "c")] public string? C { get; init; }
    [FromQuery(Name = "list")] public string[]? List { get; init; }
    [FromHeader(Name = "X-Mode")] public string? Mode { get; init; }

    private static BadHttpRequestException Bad(string name) => new($"Failed to bind parameter \"{name}\".", 400);

    public SParams ToPublic()
    {
        S.Size20[]? list = null;
        if (List is { } l)
        {
            list = new S.Size20[l.Length];
            for (var i = 0; i < l.Length; i++) list[i] = SC.Size20Codec.TryParse(l[i], out var v) ? v : throw Bad("list");
        }

        return new()
        {
            A = SC.Size3Codec.TryParse(A, out var a) ? a : throw Bad("a"),
            Bv = Bv is null ? null : SC.Size100Codec.TryParse(Bv, out var b) ? b : throw Bad("b"),
            C = C is null ? null : SC.Size500Codec.TryParse(C, out var c) ? c : throw Bad("c"),
            List = list,
            Mode = Mode is null ? null : SC.Size3Codec.TryParse(Mode, out var m) ? m : throw Bad("X-Mode"),
        };
    }
}

internal sealed record SpecializedFormBinding
{
    [FromForm(Name = "state")] public required SC.Size20Parameter State { get; init; }
    [FromForm(Name = "list")] public SC.Size20Parameter[]? List { get; init; }
    [FromForm(Name = "label")] public string? Label { get; init; }

    public SForm ToPublic()
    {
        S.Size20[]? list = null;
        if (List is { } l) { list = new S.Size20[l.Length]; for (var i = 0; i < l.Length; i++) list[i] = l[i].Value; }
        return new() { State = State.Value, List = list, Label = Label };
    }
}

/// <summary>Identical handler logic for every strategy.</summary>
public static class Logic
{
    public static int Sum(int path, int a, int? b, int? c, IEnumerable<int>? list, int? mode)
        => path + a + (b ?? 0) + (c ?? 0) + (list?.Sum() ?? 0) + (mode ?? 0);

    public static IResult Native(B.Size20 state, NativeParams p) => TypedResults.Ok(Sum((int)state, (int)p.A, (int?)p.Bv, (int?)p.C, p.List?.Select(x => (int)x), (int?)p.Mode));
    public static IResult Generic(G.Size20 state, GParams p) => TypedResults.Ok(Sum((int)state, (int)p.A, (int?)p.Bv, (int?)p.C, p.List?.Select(x => (int)x), (int?)p.Mode));
    public static IResult Specialized(S.Size20 state, SParams p) => TypedResults.Ok(Sum((int)state, (int)p.A, (int?)p.Bv, (int?)p.C, p.List?.Select(x => (int)x), (int?)p.Mode));
    public static IResult NativeForm(NativeForm f) => TypedResults.Ok(Sum((int)f.State, 0, null, null, f.List?.Select(x => (int)x), null));
    public static IResult SpecializedForm(SForm f) => TypedResults.Ok(Sum((int)f.State, 0, null, null, f.List?.Select(x => (int)x), null));
}

public static class BenchHost
{
    public static readonly string[] Strategies = ["native", "adapter-generic", "adapter-specialized", "adapter-shim", "string"];

    public static WebApplication Build(params string[] strategies)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        var app = builder.Build();
        foreach (var s in strategies) Map(app, s);
        return app;
    }

    private static void Map(WebApplication app, string strategy)
    {
        switch (strategy)
        {
            case "native":
                app.MapGet("/native/items/{state}", static (B.Size20 state, [AsParameters] NativeParams p) => Logic.Native(state, p));
                app.MapPost("/native/form", static ([FromForm] NativeForm f) => Logic.NativeForm(f)).DisableAntiforgery();
                break;
            case "adapter-generic":
                app.MapGet("/adapter-generic/items/{state}", static (EnumParameter<G.Size20, GC_.Size20Codec> state, [AsParameters] GenericBinding p) => Logic.Generic(state.Value, p.ToPublic()));
                break;
            case "adapter-specialized":
                app.MapGet("/adapter-specialized/items/{state}", static (SC.Size20Parameter state, [AsParameters] SpecializedBinding p) => Logic.Specialized(state.Value, p.ToPublic()));
                app.MapPost("/adapter-specialized/form", static ([FromForm] SpecializedFormBinding f) => Logic.SpecializedForm(f.ToPublic())).DisableAntiforgery();
                break;
            case "adapter-shim":
                var shim = app.MapGet("/adapter-shim/items/{state}", static (SC.Size20Parameter state, [AsParameters] SpecializedBinding p) => Logic.Specialized(state.Value, p.ToPublic()));
                shim.AddEndpointFilter(static (c, next) => next(EndpointFilterInvocationContext.Create(c.HttpContext, c.GetArgument<SC.Size20Parameter>(0).Value, c.GetArgument<SpecializedBinding>(1).ToPublic())));
                shim.AddEndpointFilter(static (c, next) => ValueTask.FromResult<object?>(
                    c.HttpContext.Response.StatusCode >= 400 ? Results.Empty : Logic.Specialized(c.GetArgument<S.Size20>(0), c.GetArgument<SParams>(1))));
                break;
            case "string":
                app.MapGet("/string/items/{state}", static (string state, [AsParameters] StringBinding p)
                    => Logic.Specialized(SC.Size20Codec.TryParse(state, out var s) ? s : throw new BadHttpRequestException("state", 400), p.ToPublic()));
                break;
        }
    }

    public static string Query(string strategy)
    {
        // Native accepts only CLR names; the codec strategies use the authored values.
        var native = strategy == "native";
        string N<TE, TC>(int i) where TE : struct, Enum where TC : IEnumCodec<TE>
        {
            var v = (TE)Enum.ToObject(typeof(TE), i);
            return Uri.EscapeDataString(native ? v.ToString() : TC.Format(v)!);
        }

        return $"/{strategy}/items/{N<G.Size20, GC_.Size20Codec>(7)}?a={N<G.Size3, GC_.Size3Codec>(2)}&b={N<G.Size100, GC_.Size100Codec>(57)}&c={N<G.Size500, GC_.Size500Codec>(311)}"
               + $"&list={N<G.Size20, GC_.Size20Codec>(1)}&list={N<G.Size20, GC_.Size20Codec>(12)}&list={N<G.Size20, GC_.Size20Codec>(19)}";
    }

    public static string Header(string strategy)
        => strategy == "native" ? ((G.Size3)1).ToString() : GC_.Size3Codec.Format((G.Size3)1)!;

    public static (string State, string[] List) FormValues(string strategy)
    {
        string V(int i) => strategy == "native" ? ((G.Size20)i).ToString() : GC_.Size20Codec.Format((G.Size20)i)!;
        return (V(7), [V(1), V(12), V(19)]);
    }
}

/// <summary>End-to-end through TestServer + HttpClient (host and client reused).</summary>
[BenchmarkCategory("Http.EndToEnd")]
public class HttpEndToEnd
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private string _url = "";
    private string _header = "";

    [Params("native", "adapter-generic", "adapter-specialized", "adapter-shim", "string")]
    public string Strategy { get; set; } = "native";

    [GlobalSetup]
    public async Task Setup()
    {
        _app = BenchHost.Build(BenchHost.Strategies);
        await _app.StartAsync();
        _client = _app.GetTestClient();
        _url = BenchHost.Query(Strategy);
        _header = BenchHost.Header(Strategy);
        var check = await Get();
        if (check != "200") throw new InvalidOperationException($"{Strategy}: {check} for {_url}");
    }

    [GlobalCleanup]
    public async Task Cleanup() { _client.Dispose(); await _app.DisposeAsync(); }

    [Benchmark]
    public Task<string> GetWithEnumParameters() => Get();

    private async Task<string> Get()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, _url);
        request.Headers.Add("X-Mode", _header);
        using var response = await _client.SendAsync(request);
        await response.Content.ReadAsByteArrayAsync();
        return ((int)response.StatusCode).ToString();
    }
}

/// <summary>Multipart form with enum fields (native form binding vs adapter binding model).</summary>
[BenchmarkCategory("Http.Form")]
public class HttpForm
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private byte[] _body = [];
    private string _contentType = "";

    [Params("native", "adapter-specialized")]
    public string Strategy { get; set; } = "native";

    [GlobalSetup]
    public async Task Setup()
    {
        _app = BenchHost.Build("native", "adapter-specialized");
        await _app.StartAsync();
        _client = _app.GetTestClient();
        var (state, list) = BenchHost.FormValues(Strategy);
        var form = new MultipartFormDataContent("bench-boundary") { { new StringContent(state), "state" }, { new StringContent("label"), "label" } };
        foreach (var v in list) form.Add(new StringContent(v), "list");
        _body = await form.ReadAsByteArrayAsync();
        _contentType = form.Headers.ContentType!.ToString();
        if (await Post() != 200) throw new InvalidOperationException(Strategy);
    }

    [GlobalCleanup]
    public async Task Cleanup() { _client.Dispose(); await _app.DisposeAsync(); }

    [Benchmark]
    public Task<int> PostMultipart() => Post();

    private async Task<int> Post()
    {
        var content = new ByteArrayContent(_body);
        content.Headers.TryAddWithoutValidation("Content-Type", _contentType);
        using var response = await _client.PostAsync($"/{Strategy}/form", content);
        await response.Content.ReadAsByteArrayAsync();
        return (int)response.StatusCode;
    }
}

/// <summary>Binding isolated from the HTTP stack: the endpoint RequestDelegate on a prepared HttpContext.</summary>
[BenchmarkCategory("Http.Binding")]
public class HttpBindingOnly
{
    private WebApplication _app = null!;
    private RequestDelegate _endpoint = null!;
    private string _state = "";
    private QueryString _query;
    private string _header = "";

    [Params("native", "adapter-generic", "adapter-specialized", "adapter-shim", "string")]
    public string Strategy { get; set; } = "native";

    [GlobalSetup]
    public async Task Setup()
    {
        _app = BenchHost.Build(Strategy);
        await _app.StartAsync();
        var route = ((IEndpointRouteBuilder)_app).DataSources.SelectMany(d => d.Endpoints).OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText!.Contains("/items/"));
        _endpoint = route.RequestDelegate!;
        var url = BenchHost.Query(Strategy);
        var path = url[..url.IndexOf('?')];
        _state = Uri.UnescapeDataString(path[(path.LastIndexOf('/') + 1)..]);
        _query = new QueryString(url[url.IndexOf('?')..]);
        _header = BenchHost.Header(Strategy);
        var status = await Invoke();
        if (status != 200) throw new InvalidOperationException($"{Strategy}: {status}");
    }

    [GlobalCleanup]
    public Task Cleanup() => _app.DisposeAsync().AsTask();

    [Benchmark]
    public Task<int> InvokeEndpoint() => Invoke();

    private async Task<int> Invoke()
    {
        var context = new DefaultHttpContext { RequestServices = _app.Services };
        context.Request.Method = "GET";
        context.Request.RouteValues["state"] = _state;
        context.Request.QueryString = _query;
        context.Request.Headers["X-Mode"] = _header;
        context.Response.Body = Stream.Null;
        await _endpoint(context);
        return context.Response.StatusCode;
    }
}

/// <summary>Cold path: build and start a host with one strategy, serve the first request (#141 §9.3).</summary>
[BenchmarkCategory("Http.Startup")]
public class HttpStartup
{
    [Params("native", "adapter-generic", "adapter-specialized", "adapter-shim", "string")]
    public string Strategy { get; set; } = "native";

    [Benchmark]
    public async Task<int> StartAndFirstRequest()
    {
        await using var app = BenchHost.Build(Strategy);
        await app.StartAsync();
        using var client = app.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, BenchHost.Query(Strategy));
        request.Headers.Add("X-Mode", BenchHost.Header(Strategy));
        using var response = await client.SendAsync(request);
        return (int)response.StatusCode;
    }
}
