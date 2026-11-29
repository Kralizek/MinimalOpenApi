using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using MinimalOpenAPI;

namespace EnumSpike.Tests;

/// <summary>
/// Behavioral compatibility beyond handler signatures (#141 §2, §7): endpoint filter arguments,
/// endpoint and ApiExplorer metadata, validation and error handling, per binding strategy.
/// </summary>
[TestFixture]
public class BehaviorTests
{
    private static readonly string[] Endpoints = Mode.Codecs ? ["probeParams", "A.probeParams", "AS.probeParams", "B.probeParams"] : ["probeParams"];

    private static string Strategy(string endpoint) => endpoint.Contains('.') ? endpoint[..endpoint.IndexOf('.')] : "moa";

    private static string Route(string endpoint, string rest)
        => (Strategy(endpoint) == "moa" ? "" : "/" + Strategy(endpoint)) + rest;

    [Test]
    public async Task Record_behavior_matrix()
    {
        var m = new Matrix();

        await using (var host = await ProbeHost.StartAsync())
        {
            var dataSource = host.App.Services.GetRequiredService<EndpointDataSource>();
            var api = host.App.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>();
            foreach (var name in Endpoints)
            {
                var strategy = Strategy(name);
                var endpoint = dataSource.Endpoints.Single(e => e.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName == name);

                var produces = endpoint.Metadata.OfType<IProducesResponseTypeMetadata>()
                    .Select(p => $"{p.StatusCode}:{p.Type?.Name}:{string.Join("+", p.ContentTypes)}").Distinct().OrderBy(x => x);
                m.Add("behavior", "endpoint metadata: produces", strategy, name, string.Join("; ", produces));

                var kinds = endpoint.Metadata
                    .Select(x => x.GetType().Name)
                    .Where(x => x is not "RuntimeMethodInfo" and not "EndpointNameMetadata" and not "RouteNameMetadata")
                    .GroupBy(x => x).Select(g => g.Count() > 1 ? $"{g.Key}x{g.Count()}" : g.Key).OrderBy(x => x);
                m.Add("behavior", "endpoint metadata: types", strategy, name, string.Join(",", kinds));

                var binding = endpoint.Metadata.OfType<IParameterBindingMetadata>()
                    .Select(b => $"{b.Name}:{b.ParameterInfo.ParameterType.Name}{(b.IsOptional ? "?" : "")}{(b.HasTryParse ? "[TryParse]" : "")}{(b.HasBindAsync ? "[BindAsync]" : "")}");
                m.Add("behavior", "endpoint metadata: IParameterBindingMetadata", strategy, name, string.Join("; ", binding));

                var description = api.ApiDescriptionGroups.Items.SelectMany(g => g.Items)
                    .Single(d => d.ActionDescriptor.EndpointMetadata.OfType<IEndpointNameMetadata>().Any(n => n.EndpointName == name));
                var parameters = description.ParameterDescriptions
                    .Select(p => $"{p.Name}:{p.Source.Id}:{p.Type?.Name}{(p.IsRequired ? "!" : "")}");
                m.Add("behavior", "ApiExplorer parameters", strategy, name, string.Join("; ", parameters));

                // Consumer endpoint filter added through ProbeParamsEndpointConfiguration.
                ProbeParamsEndpointConfiguration.Observed.Clear();
                var request = new HttpRequestMessage(HttpMethod.Get, Route(name, "/params/Delivered?q=InTransit"));
                request.Headers.Add("X-Observe", "1");
                using var response = await host.Client.SendAsync(request);
                m.Add("behavior", "endpoint filter: context.Arguments / GetArgument<Parameters>(1)", strategy, name,
                    $"{(int)response.StatusCode} {string.Join(" ;; ", ProbeParamsEndpointConfiguration.Observed)}");
            }
        }

        // Validation (.NET 10+ AddValidation) of a [AsParameters] property with [MinLength(3)].
        await using (var host = await ProbeHost.StartAsync(b => b.Services.AddValidation()))
        {
            foreach (var name in Endpoints)
            {
                using var response = await host.Client.GetAsync(Route(name, "/params/Delivered?tag=ab"));
                m.Add("behavior", "validation: AddValidation(), tag=ab (minLength 3)", Strategy(name), name,
                    $"{(int)response.StatusCode} {Trim(await response.Content.ReadAsStringAsync())}");
            }

            if (Mode.Codecs)
            {
                using var sanity = await host.Client.GetAsync("/V/ab");
                m.Add("behavior", "validation: AddValidation(), user-code endpoint [MinLength(3)] string x=ab", "V", "V.sanity",
                    $"{(int)sanity.StatusCode} {Trim(await sanity.Content.ReadAsStringAsync())}");
            }
        }

        // Error handling for an invalid enum value under different hosting pipelines.
        var pipelines = new (string Name, Action<WebApplicationBuilder>? Configure, Action<WebApplication>? Use, bool Kestrel)[]
        {
            ("TestServer, no middleware", null, null, false),
            ("TestServer, AddProblemDetails + UseExceptionHandler", b => b.Services.AddProblemDetails(), a => a.UseExceptionHandler(), false),
            ("TestServer, ThrowOnBadRequest=true", b => b.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true), null, false),
            ("Kestrel, no middleware", null, null, true),
        };
        foreach (var (pipeline, configure, use, kestrel) in pipelines)
        {
            await using var host = await StartAsync(configure, use, kestrel);
            foreach (var name in Endpoints)
            {
                var outcome = await Get(host.Client, Route(name, "/params/bogus"));
                m.Add("behavior", $"error: invalid path enum [{pipeline}]", Strategy(name), name, outcome);
                outcome = await Get(host.Client, Route(name, "/params/Delivered?q=bogus"));
                m.Add("behavior", $"error: invalid query enum [{pipeline}]", Strategy(name), name, outcome);
            }
        }

        m.Write("behavior");
    }

    private static string Trim(string body) => body.Length > 160 ? body[..160] + "…" : body;

    private static async Task<string> Get(HttpClient client, string url)
    {
        try
        {
            using var response = await client.GetAsync(url);
            var body = await response.Content.ReadAsStringAsync();
            return $"{(int)response.StatusCode} {response.Content.Headers.ContentType?.MediaType} {Trim(body)}".TrimEnd();
        }
        catch (Exception e)
        {
            return "EXC " + e.GetType().Name;
        }
    }

    private sealed record Host(WebApplication App, HttpClient Client) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await App.DisposeAsync();
        }
    }

    private static async Task<Host> StartAsync(Action<WebApplicationBuilder>? configure, Action<WebApplication>? use, bool kestrel)
    {
        if (!kestrel)
        {
            var probe = await ProbeHost.StartAsync(configure, use);
            return new Host(probe.App, probe.Client);
        }

        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        builder.Services.AddMinimalOpenApi();
        configure?.Invoke(builder);
        var app = builder.Build();
        use?.Invoke(app);
        app.MapMinimalOpenApiEndpoints();
#if ENUM_CODECS
        ExperimentalMappings.Map(app);
#endif
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return new Host(app, new HttpClient { BaseAddress = new Uri(address) });
    }
}
