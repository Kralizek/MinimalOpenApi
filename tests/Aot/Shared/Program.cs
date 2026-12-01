using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;

using MinimalOpenAPI;

namespace AotProbe;

/// <summary>
/// The probe application. Without arguments it is an ordinary web app; with <c>--self-test</c> it starts
/// on random loopback ports, runs <see cref="ProbeChecks"/> against itself and exits non-zero when a check
/// fails, which is how scripts/aot-probe.sh exercises the native binary. The checks run in three phases:
/// <list type="bullet">
///   <item><c>combined</c>: one app as a consumer writes it (AddMinimalOpenApi, MapMinimalOpenApiEndpoints,
///   MapOpenApiSchemas). This is what has to work.</item>
///   <item><c>isolated</c>: one app per feature area that maps only that area's document, through the
///   generated registration methods. Endpoints are built together on the first request, so one endpoint
///   that cannot be built fails every request of its app; isolation shows which areas work on their own.</item>
///   <item><c>target</c>: one app with every document, the multipart operation bound field by field as a
///   two-phase generator would emit it (experiment 5); every check but the generated [FromForm] record's.</item>
/// </list>
/// </summary>
public static class ProbeApp
{
    /// <summary>Response header naming an exception captured by <see cref="Build"/>'s middleware.</summary>
    public const string ExceptionHeader = "X-Probe-Exception";

    /// <summary>
    /// Whether this layout makes MinimalOpenAPI's endpoints visible to other source generators (the Request
    /// Delegate Generator and ASP.NET Core's validation generator): Precompiled, PreCompilation and AutoJson*.
    /// </summary>
    public static bool EndpointsVisibleToGenerators =>
#if PRECOMPILED
        true;
#else
        false;
#endif

    /// <summary>A feature area: one OpenAPI document (or none), registered and mapped on its own.</summary>
    public sealed record Area(string Name, Action<IServiceCollection> AddServices, Action<WebApplication> Map)
    {
        public override string ToString() => Name;
    }

    public static IReadOnlyList<Area> Areas { get; } =
    [
        new("app", static _ => { }, static _ => { }),
        new("json",
            static services => Document(services, Json.Endpoints.MinimalOpenApiGeneratedServiceCollectionExtensions.AddGeneratedEndpoints, JsonMetadata.Json),
            static app => Json.Endpoints.MinimalOpenApiGeneratedEndpointRouteBuilderExtensions.MapEndpoints(app, app.MapGroup(string.Empty))),
        new("parameters",
            static services => Document(services, Parameters.Endpoints.MinimalOpenApiGeneratedServiceCollectionExtensions.AddGeneratedEndpoints, JsonMetadata.Parameters),
            static app => Parameters.Endpoints.MinimalOpenApiGeneratedEndpointRouteBuilderExtensions.MapEndpoints(app, app.MapGroup(string.Empty))),
        new("files",
            static services => Document(services, Files.Endpoints.MinimalOpenApiGeneratedServiceCollectionExtensions.AddGeneratedEndpoints, JsonMetadata.Files),
            static app => Files.Endpoints.MinimalOpenApiGeneratedEndpointRouteBuilderExtensions.MapEndpoints(app, app.MapGroup(string.Empty))),
        new("multipart",
            static services => Document(services, Multipart.Endpoints.MinimalOpenApiGeneratedServiceCollectionExtensions.AddGeneratedEndpoints, JsonMetadata.Multipart),
            static app => Multipart.Endpoints.MinimalOpenApiGeneratedEndpointRouteBuilderExtensions.MapEndpoints(app, app.MapGroup(string.Empty))),
        new("multipart-params",
            static services => Document(services, Multipart.Endpoints.MinimalOpenApiGeneratedServiceCollectionExtensions.AddGeneratedEndpoints, JsonMetadata.Multipart),
            static app => MultipartParameterMapping.Map(app)),
        new("unions",
            static services => Document(services, Unions.Endpoints.MinimalOpenApiGeneratedServiceCollectionExtensions.AddGeneratedEndpoints, JsonMetadata.Unions),
            static app => Unions.Endpoints.MinimalOpenApiGeneratedEndpointRouteBuilderExtensions.MapEndpoints(app, app.MapGroup(string.Empty))),
        new("configuration",
            static services => Document(services, Configuration.Endpoints.MinimalOpenApiGeneratedServiceCollectionExtensions.AddGeneratedEndpoints, JsonMetadata.Configuration),
            static app => Configuration.Endpoints.MinimalOpenApiGeneratedEndpointRouteBuilderExtensions.MapEndpoints(app, app.MapGroup(string.Empty))),
        new("validation",
            static services => Document(services, Validation.Endpoints.MinimalOpenApiGeneratedServiceCollectionExtensions.AddGeneratedEndpoints, JsonMetadata.Validation),
            static app => Validation.Endpoints.MinimalOpenApiGeneratedEndpointRouteBuilderExtensions.MapEndpoints(app, app.MapGroup(string.Empty))),
        new("catalog",
            static services => Document(services, Catalog.Endpoints.MinimalOpenApiGeneratedServiceCollectionExtensions.AddGeneratedEndpoints, JsonMetadata.Catalog),
            static app => Catalog.Endpoints.MinimalOpenApiGeneratedEndpointRouteBuilderExtensions.MapEndpoints(app, app.MapGroup(string.Empty))),
        new("publishing", static _ => { }, static app => app.MapOpenApiSchemas()),
    ];

    /// <summary>Builds the app with every document (<paramref name="area"/> null) or with one area only.</summary>
    /// <param name="target">Map the target state of a two-phase generator instead of today's generated mappings.</param>
    public static WebApplication Build(string[] args, bool loopback, Area? area = null, bool target = false)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Logging.ClearProviders();
        if (loopback)
        {
            builder.WebHost.UseUrls("http://127.0.0.1:0");
        }

        if (area is null)
        {
            builder.Services.AddMinimalOpenApi();
#if AUTO_JSON
            // A second call must not register MinimalOpenAPI's serializer contexts twice.
            builder.Services.AddMinimalOpenApi();
#endif
        }
        else
        {
            area.AddServices(builder.Services);
        }

        // ASP.NET Core validation (#151): its source generator must see the endpoints to validate them.
        builder.Services.AddValidation();
        ConsumerJson.Configure(builder.Services);

        var app = builder.Build();

        // Report exceptions (including endpoint construction, which happens in routing on the first
        // request) as status 599 with the exception in a header, so a failed check says why.
        app.Use(static async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (Exception ex) when (!context.Response.HasStarted)
            {
                context.Response.Clear();
                context.Response.StatusCode = 599;
                var message = $"{ex.GetType().Name}: {ex.Message}".ReplaceLineEndings(" ");
                context.Response.Headers[ExceptionHeader] = message.Length <= 400 ? message : message[..400];
            }
        });
        app.UseRouting();

        // Endpoints the application maps itself: the Request Delegate Generator intercepts these calls.
        app.MapGet("/app/health", static () => "healthy");
        app.MapGet("/app/info", static () => TypedResults.Ok(new AppInfo("probe", Areas.Count)));
        app.MapPost("/app/validated", static (AppValidated body) => TypedResults.Ok(body));
        app.MapGet("/app/json-resolvers", static (ConsumerJson.ResolverChainSnapshot snapshot, IOptions<JsonOptions> options)
            => options.Value is not null ? string.Join(",", snapshot.Resolvers) : string.Empty);

        if (area is not null)
        {
            area.Map(app);
        }
        else if (target)
        {
            // The target state of a two-phase generator: every document's generated mapping, with the multipart
            // operation bound field by field (MultipartParameterMapping) instead of as a [FromForm] record.
            foreach (var mapped in Areas.Where(static a => a.Name != "multipart"))
            {
                mapped.Map(app);
            }
        }
        else
        {
            app.MapMinimalOpenApiEndpoints();
            MultipartParameterMapping.Map(app);
            app.MapOpenApiSchemas();
        }

        return app;
    }

    /// <summary>Registers one document's services, and in the AutoJson layouts its generated JSON metadata.</summary>
    private static void Document(IServiceCollection services, Func<IServiceCollection, IServiceCollection> addGeneratedEndpoints, Action<IServiceCollection>? json)
    {
        addGeneratedEndpoints(services);
        json?.Invoke(services);
    }

    /// <summary>Starts the app on a random loopback port and returns a client for it.</summary>
    public static async Task<(WebApplication App, HttpClient Client)> StartAsync(Area? area = null, bool target = false)
    {
        var app = Build([], loopback: true, area, target);
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return (app, new HttpClient { BaseAddress = new Uri(address) });
    }

    /// <summary>
    /// Runs both phases and prints one line per check; returns the number of failed checks, not counting the
    /// expected failures of checks that need generator-visible endpoints in layouts that lack them.
    /// </summary>
    public static async Task<int> RunSelfTestAsync(TextWriter output)
    {
        var (app, client) = await StartAsync();
        ProbeChecks.Result combined;
        await using (app)
        using (client)
        {
            combined = await ProbeChecks.RunAsync(client, ProbeChecks.All, "combined", output);
        }

        var isolated = new ProbeChecks.Result(0, 0, 0);
        foreach (var area in Areas)
        {
            var checks = ProbeChecks.All.Where(check => check.Area == area.Name).ToList();
            (app, client) = await StartAsync(area);
            await using (app)
            using (client)
            {
                isolated += await ProbeChecks.RunAsync(client, checks, "isolated", output);
            }
        }

        // Every check but those of the generated [FromForm] record, which the target state replaces.
        var targetChecks = ProbeChecks.All.Where(static check => check.Area != "multipart").ToList();
        (app, client) = await StartAsync(target: true);
        ProbeChecks.Result target;
        await using (app)
        using (client)
        {
            target = await ProbeChecks.RunAsync(client, targetChecks, "target", output);
        }

        output.WriteLine($"[SUMMARY] combined {combined.Passed}/{ProbeChecks.All.Count} passed, {combined.ExpectedFailures} expected failures");
        output.WriteLine($"[SUMMARY] isolated {isolated.Passed}/{ProbeChecks.All.Count} passed, {isolated.ExpectedFailures} expected failures");
        output.WriteLine($"[SUMMARY] target {target.Passed}/{targetChecks.Count} passed, {target.ExpectedFailures} expected failures");
        return combined.Failed + isolated.Failed + target.Failed;
    }
}

/// <summary>
/// Each document's generated JSON metadata registration: emitted by the relay generator in the AutoJson
/// layouts (experiment 4), absent elsewhere.
/// </summary>
internal static class JsonMetadata
{
#if AUTO_JSON
    public static readonly Action<IServiceCollection> Json = global::AotProbe.Json.Endpoints.MinimalOpenApiJson.Register;
    public static readonly Action<IServiceCollection> Parameters = global::AotProbe.Parameters.Endpoints.MinimalOpenApiJson.Register;
    public static readonly Action<IServiceCollection> Files = global::AotProbe.Files.Endpoints.MinimalOpenApiJson.Register;
    public static readonly Action<IServiceCollection> Multipart = global::AotProbe.Multipart.Endpoints.MinimalOpenApiJson.Register;
    public static readonly Action<IServiceCollection> Unions = global::AotProbe.Unions.Endpoints.MinimalOpenApiJson.Register;
    public static readonly Action<IServiceCollection> Configuration = global::AotProbe.Configuration.Endpoints.MinimalOpenApiJson.Register;
    public static readonly Action<IServiceCollection> Validation = global::AotProbe.Validation.Endpoints.MinimalOpenApiJson.Register;
    public static readonly Action<IServiceCollection> Catalog = global::AotProbe.Catalog.Endpoints.MinimalOpenApiJson.Register;
#else
    public static readonly Action<IServiceCollection>? Json = null;
    public static readonly Action<IServiceCollection>? Parameters = null;
    public static readonly Action<IServiceCollection>? Files = null;
    public static readonly Action<IServiceCollection>? Multipart = null;
    public static readonly Action<IServiceCollection>? Unions = null;
    public static readonly Action<IServiceCollection>? Configuration = null;
    public static readonly Action<IServiceCollection>? Validation = null;
    public static readonly Action<IServiceCollection>? Catalog = null;
#endif
}

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (!args.Contains("--self-test"))
        {
            await ProbeApp.Build(args, loopback: false).RunAsync();
            return 0;
        }

        return await ProbeApp.RunSelfTestAsync(Console.Out) == 0 ? 0 : 1;
    }
}