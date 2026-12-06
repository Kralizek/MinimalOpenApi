using System.Reflection;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;

namespace MinimalOpenAPI.FormBindingTests;

/// <summary>
/// Antiforgery enforcement and Request Delegate Generator interception of the generated multipart mappings (#128),
/// compared with an equivalent handwritten endpoint.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class MultipartEndpointTests
{
#if MOA_RDG
    private const bool RdgEnabled = true;
#else
    private const bool RdgEnabled = false;
#endif
#if MOA_RDG && !MOA_SINGLE_PHASE
    // With single-phase generation the mappings are generated after the Request Delegate Generator runs (MOA027).
    private const bool GeneratedMappingsIntercepted = true;
#else
    private const bool GeneratedMappingsIntercepted = false;
#endif

    private TestHost _host = null!;

    [OneTimeSetUp]
    public async Task StartAsync()
    {
        FormEndpoints.RequireAntiforgery = true;
        try
        {
            _host = await TestHost.StartAsync(
                builder => builder.Services.AddAntiforgery(),
                app =>
                {
                    app.UseAntiforgery();
                    app.MapGet("/antiforgery-token", (IAntiforgery antiforgery, HttpContext context) => antiforgery.GetAndStoreTokens(context).RequestToken!);
                    app.MapPost("/handwritten", ([FromForm] string title, IFormFile document) => TypedResults.Ok(title));
                });
        }
        finally
        {
            FormEndpoints.RequireAntiforgery = false;
        }
    }

    [OneTimeTearDown]
    public async Task StopAsync() => await _host.DisposeAsync();

    [TestCase("/forms/all", Form.Valid, nameof(SubmitAllEndpoint))]
    [TestCase("/forms/optional", "note=n", nameof(SubmitOptionalEndpoint))]
    [TestCase("/forms/enums", "state=delivered&mark=flagged", nameof(SubmitEnumsEndpoint))]
    // Antiforgery is enforced before the required-field check.
    [TestCase("/forms/all", "unrelated=1", nameof(SubmitAllEndpoint))]
    public async Task FormWithoutAntiforgeryToken_IsRejected(string path, string form, string handler)
    {
        var calls = HandlerCalls.Count(handler);

        using var content = Form.Parse(form);
        var response = await _host.Client.PostAsync(path, content);

        Assert.That(await Form.DescribeAsync(response), Is.EqualTo("400"));
        Assert.That(HandlerCalls.Count(handler), Is.EqualTo(calls));
    }

    [Test]
    public async Task FormWithInvalidAntiforgeryToken_IsRejected()
    {
        await _host.Client.GetStringAsync("/antiforgery-token");
        using var content = Form.Parse(Form.Valid);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/forms/all") { Content = content };
        request.Headers.Add("RequestVerificationToken", "forged");

        var response = await _host.Client.SendAsync(request);

        Assert.That((int)response.StatusCode, Is.EqualTo(400));
    }

    [Test]
    public async Task FormWithAntiforgeryToken_IsAccepted()
    {
        var token = await _host.Client.GetStringAsync("/antiforgery-token");
        using var content = Form.Parse(Form.Valid);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/forms/all") { Content = content };
        request.Headers.Add("RequestVerificationToken", token);

        var response = await _host.Client.SendAsync(request);

        Assert.That(await Form.DescribeAsync(response), Does.StartWith("200 title=Hi;"));
    }

    // The Request Delegate Generator answers a failed antiforgery validation with a 500 (dotnet/aspnetcore#58441);
    // the generated endpoints restore the runtime binder's 400. When this starts failing, the workaround can go.
    [Test]
    public async Task HandwrittenFormEndpointWithoutAntiforgeryToken_MatchesTheFramework()
    {
        using var content = Form.Parse("title=Hi&@document=d.bin");

        var response = await _host.Client.PostAsync("/handwritten", content);

        Assert.That((int)response.StatusCode, Is.EqualTo(RdgEnabled ? 500 : 400));
    }

    [TestCase("/forms/all")]
    [TestCase("/forms/optional")]
    [TestCase("/forms/enums")]
    // Mapped components constructed field by field (#128).
    [TestCase("/forms/constructed")]
    public void GeneratedMultipartMapping_IsInterceptedByTheRequestDelegateGenerator(string path)
    {
        var endpoint = _host.App.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == path);

        // Only the antiforgery rejection wraps the framework's delegate; the required-field check is an endpoint filter.
        Delegate inner = endpoint.RequestDelegate!;
        var wrappers = 0;
        while (inner.Target?.GetType().GetField("inner", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) is { } field)
        {
            inner = (Delegate)field.GetValue(inner.Target)!;
            wrappers++;
        }

        Assert.That(wrappers, Is.EqualTo(1));
        Assert.That(IsGenerated(inner), Is.EqualTo(GeneratedMappingsIntercepted), inner.Method.DeclaringType?.FullName);
    }

    // Arrays of mapped objects, and mapped types that cannot be constructed from their schema, keep the framework's
    // complex form mapper: mapped in the regular phase, where the Request Delegate Generator does not see it.
    [TestCase("/forms/mapped")]
    [TestCase("/forms/fallback")]
    public void MappedMultipartMapping_UsesTheRuntimeBinder(string path)
    {
        var endpoint = _host.App.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == path);
        var inner = (Delegate)endpoint.RequestDelegate!.Target!.GetType()
            .GetField("inner", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .GetValue(endpoint.RequestDelegate.Target)!;

        Assert.That(IsGenerated(inner), Is.False);
    }

    [Test]
    public void HandwrittenMapping_IsInterceptedWhenTheGeneratorIsEnabled()
    {
        var endpoint = _host.App.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == "/handwritten");

        Assert.That(IsGenerated(endpoint.RequestDelegate!), Is.EqualTo(RdgEnabled), endpoint.RequestDelegate!.Method.DeclaringType?.FullName);
    }

    private static bool IsGenerated(Delegate requestDelegate)
        => requestDelegate.Method.DeclaringType?.FullName?.StartsWith("Microsoft.AspNetCore.Http.Generated.", StringComparison.Ordinal) == true;
}