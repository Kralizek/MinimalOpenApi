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

    public static async Task<TestHost> StartAsync(bool validation)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddMinimalOpenApi();
        if (validation)
            builder.Services.AddValidation();

        var app = builder.Build();
        app.MapMinimalOpenApiEndpoints();
        HandwrittenEndpoints.Map(app);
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