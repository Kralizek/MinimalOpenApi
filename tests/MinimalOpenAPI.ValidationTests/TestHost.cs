using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

namespace MinimalOpenAPI.ValidationTests;

/// <summary>A Kestrel host on a random loopback port that maps the generated and the handwritten endpoints.</summary>
internal sealed class TestHost : IAsyncDisposable
{
    private readonly WebApplication _app;

    private TestHost(WebApplication app, HttpClient client)
    {
        _app = app;
        Client = client;
    }

    public HttpClient Client { get; }

    public WebApplication App => _app;

    /// <param name="validation">Whether the host calls <c>AddValidation()</c>.</param>
    /// <param name="consumerFilter">
    /// Whether an application endpoint filter rejecting every request with <c>401</c> is added to the generated
    /// endpoints and, equivalently, to a route group containing the handwritten endpoints.
    /// </param>
    public static async Task<TestHost> StartAsync(bool validation, bool consumerFilter = false)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddMinimalOpenApi();
        if (validation)
            builder.Services.AddValidation();

        var app = builder.Build();
        var generated = app.MapMinimalOpenApiEndpoints();
        var handwritten = app.MapGroup(string.Empty);
        if (consumerFilter)
        {
            generated.AddEndpointFilter(static (_, _) => ValueTask.FromResult<object?>(TypedResults.Unauthorized()));
            handwritten.AddEndpointFilter(static (_, _) => ValueTask.FromResult<object?>(TypedResults.Unauthorized()));
        }

        HandwrittenEndpoints.Map(handwritten);
        LibraryHandwrittenEndpoints.Map(app);

        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.Single();
        var client = new HttpClient { BaseAddress = new Uri(address) };
        return new TestHost(app, client);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }
}