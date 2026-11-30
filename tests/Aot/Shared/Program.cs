using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

using MinimalOpenAPI;

namespace AotProbe;

/// <summary>
/// The probe application. Without arguments it is an ordinary web app; with <c>--self-test</c> it starts
/// on random loopback ports, runs <see cref="ProbeChecks"/> against itself and exits non-zero when a check
/// fails, which is how scripts/aot-probe.sh exercises the native binary. The checks run in two phases:
/// <list type="bullet">
///   <item><c>combined</c>: one app as a consumer writes it (AddMinimalOpenApi, MapMinimalOpenApiEndpoints,
///   MapOpenApiSchemas). This is what has to work.</item>
///   <item><c>isolated</c>: one app per feature area that maps only that area's document, through the
///   generated registration methods. Endpoints are built together on the first request, so one endpoint
///   that cannot be built fails every request of its app; isolation shows which areas work on their own.</item>
/// </list>
/// </summary>
public static class ProbeApp
{
    /// <summary>Response header naming an exception captured by <see cref="Build"/>'s middleware.</summary>
    public const string ExceptionHeader = "X-Probe-Exception";

    /// <summary>A feature area: one OpenAPI document (or none), registered and mapped on its own.</summary>
    public sealed record Area(string Name, Action<IServiceCollection> AddServices, Action<WebApplication> Map)
    {
        public override string ToString() => Name;
    }

    public static IReadOnlyList<Area> Areas { get; } =
    [
        new("app", static _ => { }, static _ => { }),
        new("json",
            static services => Json.Endpoints.MinimalOpenApiGeneratedServiceCollectionExtensions.AddGeneratedEndpoints(services),
            static app => Json.Endpoints.MinimalOpenApiGeneratedEndpointRouteBuilderExtensions.MapEndpoints(app, app.MapGroup(string.Empty))),
        new("parameters",
            static services => Parameters.Endpoints.MinimalOpenApiGeneratedServiceCollectionExtensions.AddGeneratedEndpoints(services),
            static app => Parameters.Endpoints.MinimalOpenApiGeneratedEndpointRouteBuilderExtensions.MapEndpoints(app, app.MapGroup(string.Empty))),
        new("files",
            static services => Files.Endpoints.MinimalOpenApiGeneratedServiceCollectionExtensions.AddGeneratedEndpoints(services),
            static app => Files.Endpoints.MinimalOpenApiGeneratedEndpointRouteBuilderExtensions.MapEndpoints(app, app.MapGroup(string.Empty))),
        new("multipart",
            static services => Multipart.Endpoints.MinimalOpenApiGeneratedServiceCollectionExtensions.AddGeneratedEndpoints(services),
            static app => Multipart.Endpoints.MinimalOpenApiGeneratedEndpointRouteBuilderExtensions.MapEndpoints(app, app.MapGroup(string.Empty))),
        new("unions",
            static services => Unions.Endpoints.MinimalOpenApiGeneratedServiceCollectionExtensions.AddGeneratedEndpoints(services),
            static app => Unions.Endpoints.MinimalOpenApiGeneratedEndpointRouteBuilderExtensions.MapEndpoints(app, app.MapGroup(string.Empty))),
        new("configuration",
            static services => Configuration.Endpoints.MinimalOpenApiGeneratedServiceCollectionExtensions.AddGeneratedEndpoints(services),
            static app => Configuration.Endpoints.MinimalOpenApiGeneratedEndpointRouteBuilderExtensions.MapEndpoints(app, app.MapGroup(string.Empty))),
        new("publishing", static _ => { }, static app => app.MapOpenApiSchemas()),
    ];

    /// <summary>Builds the app with every document (<paramref name="area"/> null) or with one area only.</summary>
    public static WebApplication Build(string[] args, bool loopback, Area? area = null)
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
        }
        else
        {
            area.AddServices(builder.Services);
        }

#if !SINGLE_PROJECT
        builder.Services.ConfigureHttpJsonOptions(static options
            => options.SerializerOptions.TypeInfoResolverChain.Insert(0, ProbeJsonContext.Default));
#endif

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

        // An endpoint the application maps itself: the Request Delegate Generator intercepts this call.
        app.MapGet("/app/health", static () => "healthy");

        if (area is null)
        {
            app.MapMinimalOpenApiEndpoints();
            app.MapOpenApiSchemas();
        }
        else
        {
            area.Map(app);
        }

        return app;
    }

    /// <summary>Starts the app on a random loopback port and returns a client for it.</summary>
    public static async Task<(WebApplication App, HttpClient Client)> StartAsync(Area? area = null)
    {
        var app = Build([], loopback: true, area);
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return (app, new HttpClient { BaseAddress = new Uri(address) });
    }

    /// <summary>Runs both phases and prints one line per check; returns the number of failed checks.</summary>
    public static async Task<int> RunSelfTestAsync(TextWriter output)
    {
        var failures = 0;

        var (app, client) = await StartAsync();
        await using (app)
        using (client)
        {
            failures += await ProbeChecks.RunAsync(client, ProbeChecks.All, "combined", output);
        }

        var isolatedFailures = 0;
        foreach (var area in Areas)
        {
            var checks = ProbeChecks.All.Where(check => check.Area == area.Name).ToList();
            (app, client) = await StartAsync(area);
            await using (app)
            using (client)
            {
                isolatedFailures += await ProbeChecks.RunAsync(client, checks, "isolated", output);
            }
        }

        output.WriteLine($"[SUMMARY] combined {ProbeChecks.All.Count - failures}/{ProbeChecks.All.Count} passed");
        output.WriteLine($"[SUMMARY] isolated {ProbeChecks.All.Count - isolatedFailures}/{ProbeChecks.All.Count} passed");
        return failures + isolatedFailures;
    }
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