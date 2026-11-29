using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MinimalOpenAPI;

namespace EnumSpike.Tests;

public static class Mode
{
#if ENUM_MODE_GENERIC
    public const string Name = "Generic";
#elif ENUM_MODE_SPECIALIZED
    public const string Name = "Specialized";
#elif ENUM_MODE_BODYFIX
    public const string Name = "BodyFix";
#else
    public const string Name = "Baseline";
#endif

#if ENUM_CODECS
    public static readonly bool Codecs = true;
#else
    public static readonly bool Codecs = false;
#endif

    public static string Framework => System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;

    public static string StjVersion => typeof(JsonSerializer).Assembly.GetName().Version!.ToString();
}

/// <summary>In-memory host: the generated MOA mapping plus (experimental modes) the /A /B /C strategies.</summary>
public sealed class ProbeHost : IAsyncDisposable
{
    private ProbeHost(WebApplication app, HttpClient client)
    {
        App = app;
        Client = client;
    }

    public WebApplication App { get; }
    public HttpClient Client { get; }

    public JsonSerializerOptions JsonOptions => App.Services.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;

    public static async Task<ProbeHost> StartAsync(Action<WebApplicationBuilder>? configure = null, Action<WebApplication>? map = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddMinimalOpenApi();
        builder.Services.AddEndpointsApiExplorer();
        configure?.Invoke(builder);

        var app = builder.Build();
        app.MapMinimalOpenApiEndpoints();
#if ENUM_CODECS
        ExperimentalMappings.Map(app);
#endif
        map?.Invoke(app);
        await app.StartAsync();
        return new ProbeHost(app, app.GetTestClient());
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await App.DisposeAsync();
    }
}
