using System.Net.Http.Headers;
using System.Text;

using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

namespace ReflectionFree;

/// <summary>
/// A Kestrel host on a random loopback port that maps every generated MinimalOpenAPI endpoint
/// (copied from MinimalOpenAPI.EnumIntegrationTests, with a hook that runs before AddMinimalOpenApi()).
/// Kestrel rather than TestServer, so header and URL handling is the one of a real server.
/// </summary>
internal sealed class TestHost : IAsyncDisposable
{
    /// <summary>Response header carrying the type of an exception captured by <see cref="ExceptionCapture"/>.</summary>
    public const string ExceptionHeader = "X-Test-Exception";

    private readonly WebApplication _app;

    private TestHost(WebApplication app, HttpClient client)
    {
        _app = app;
        Client = client;
    }

    public HttpClient Client { get; }

    public IServiceProvider Services => _app.Services;

    public static async Task<TestHost> StartAsync(
        Action<WebApplicationBuilder>? configureBuilder = null,
        Action<WebApplication>? configureApp = null,
        Action<RouteGroupBuilder>? configureGroup = null,
        Action<WebApplicationBuilder>? configureBeforeMinimalOpenApi = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        configureBeforeMinimalOpenApi?.Invoke(builder);
        builder.Services.AddMinimalOpenApi();
        configureBuilder?.Invoke(builder);

        var app = builder.Build();
        configureApp?.Invoke(app);
        var group = app.MapMinimalOpenApiEndpoints();
        configureGroup?.Invoke(group);

        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.Single();
        return new TestHost(app, new HttpClient { BaseAddress = new Uri(address) });
    }

    /// <summary>
    /// Middleware that turns an unhandled exception into status 599 with its type in
    /// <see cref="ExceptionHeader"/>, so tests can tell framework 400s from exceptions.
    /// </summary>
    public static void ExceptionCapture(WebApplication app)
        => app.Use(static async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (Exception exception) when (!context.Response.HasStarted)
            {
                context.Response.Clear();
                context.Response.StatusCode = 599;
                context.Response.Headers[ExceptionHeader] = exception.GetType().Name;
            }
        });

    public Task<HttpResponseMessage> PostJsonAsync(string route, string json)
        => Client.PostAsync(route, new StringContent(json, Encoding.UTF8, "application/json"));

    public Task<HttpResponseMessage> PostEmptyJsonAsync(string route)
    {
        var content = new ByteArrayContent([]);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return Client.PostAsync(route, content);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }
}