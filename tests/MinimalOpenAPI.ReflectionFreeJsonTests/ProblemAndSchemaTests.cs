using System.Net;
using System.Text.Json;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

using ReflectionFree.Problems.Contracts;
using ReflectionFree.Problems.Endpoints;

namespace ReflectionFree;

public sealed class ValidateNameHandler : ValidateNameEndpointBase
{
    public override Task<NoContent> HandleAsync(Request request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.NoContent());
}

// #201: the problem result wrappers take the mapped ASP.NET Core types, not generated records.
public sealed class GetProblemHandler : GetProblemEndpointBase
{
    public override Task<Results<NoContent, BadRequestProblem, ForbiddenProblem, NotFoundProblem, ConflictProblem, UnprocessableEntityProblem>> HandleAsync(
        string kind, CancellationToken cancellationToken)
        => Task.FromResult<Results<NoContent, BadRequestProblem, ForbiddenProblem, NotFoundProblem, ConflictProblem, UnprocessableEntityProblem>>(kind switch
        {
            "forbidden" => new ForbiddenProblem(new ProblemDetails { Detail = "Not yours." }),
            "missing" => new NotFoundProblem(new ProblemDetails
            {
                Title = "Not found",
                Status = StatusCodes.Status404NotFound,
                Extensions = { ["item"] = "42" },
            }),
            "invalid" => new BadRequestProblem(new HttpValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["name"] = ["Too short."],
            })
            {
                Status = StatusCodes.Status400BadRequest,
            }),
            "conflict" => new ConflictProblem(null),
            "custom" => new UnprocessableEntityProblem(new QuotaProblem { Title = "Quota exceeded", Remaining = 0 }),
            _ => TypedResults.NoContent(),
        });
}

[TestFixture]
public class ProblemAndSchemaTests
{
    [TestCase(true)]
    [TestCase(false)]
    public async Task ValidationRetainsErrorDictionaryWithoutReflection(bool enableValidation)
    {
        PayloadTests.RequireTwoPhaseGeneration();
        await using var host = await TestHost.StartAsync(configureBuilder: builder =>
        {
            if (enableValidation)
                builder.Services.AddValidation();
        });
        using var valid = await host.PostJsonAsync("/validated", """{"name":"valid"}""");
        using var invalid = await host.PostJsonAsync("/validated", """{"name":"x"}""");
        Assert.That(valid.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(invalid.StatusCode, Is.EqualTo(enableValidation ? HttpStatusCode.BadRequest : HttpStatusCode.NoContent));

        if (enableValidation)
        {
            using var json = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync());
            var messages = json.RootElement.GetProperty("errors").GetProperty("Name");
            Assert.That(messages.GetArrayLength(), Is.Positive);
        }
    }

    [TestCase("forbidden", HttpStatusCode.Forbidden, """{"status":403,"detail":"Not yours."}""")]
    [TestCase("missing", HttpStatusCode.NotFound, """{"title":"Not found","status":404,"item":"42"}""")]
    [TestCase("invalid", HttpStatusCode.BadRequest, """{"title":"One or more validation errors occurred.","status":400,"errors":{"name":["Too short."]}}""")]
    [TestCase("conflict", HttpStatusCode.Conflict, "null")]
    [TestCase("custom", HttpStatusCode.UnprocessableEntity, """{"title":"Quota exceeded","remaining":0}""")]
    public async Task MappedAndGeneratedProblemPayloadsAreWrittenWithoutReflection(string kind, HttpStatusCode status, string expected)
    {
        PayloadTests.RequireTwoPhaseGeneration();
        await using var host = await TestHost.StartAsync();

        using var response = await host.Client.GetAsync($"/problems/{kind}");

        Assert.That(response.StatusCode, Is.EqualTo(status));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/problem+json"));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo(expected));
    }

    // #202: with AddProblemDetails(), ASP.NET Core Problem Details payloads are written by IProblemDetailsService.
    [TestCase("forbidden", HttpStatusCode.Forbidden, "https://tools.ietf.org/html/rfc9110#section-15.5.4", "Forbidden")]
    [TestCase("missing", HttpStatusCode.NotFound, "https://tools.ietf.org/html/rfc9110#section-15.5.5", "Not found")]
    [TestCase("invalid", HttpStatusCode.BadRequest, "https://tools.ietf.org/html/rfc9110#section-15.5.1", "One or more validation errors occurred.")]
    public async Task ProblemDetailsPayloadsAreWrittenByTheProblemDetailsService(string kind, HttpStatusCode status, string type, string title)
    {
        PayloadTests.RequireTwoPhaseGeneration();
        await using var host = await TestHost.StartAsync(configureBuilder: builder =>
            builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
                context.ProblemDetails.Extensions["node"] = "test-node"));

        using var response = await host.Client.GetAsync($"/problems/{kind}");

        Assert.That(response.StatusCode, Is.EqualTo(status));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/problem+json"));
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(root.GetProperty("type").GetString(), Is.EqualTo(type));
            Assert.That(root.GetProperty("title").GetString(), Is.EqualTo(title));
            Assert.That(root.GetProperty("status").GetInt32(), Is.EqualTo((int)status));
            Assert.That(root.GetProperty("traceId").GetString(), Is.Not.Empty);
            Assert.That(root.GetProperty("node").GetString(), Is.EqualTo("test-node"));
        });
        if (kind == "missing")
            Assert.That(root.GetProperty("item").GetString(), Is.EqualTo("42"));
        if (kind == "invalid")
            Assert.That(root.GetProperty("errors").GetProperty("name")[0].GetString(), Is.EqualTo("Too short."));
    }

    // A contract-authored problem schema is not an ASP.NET Core ProblemDetails: the service neither enriches nor replaces it.
    [TestCase("custom", HttpStatusCode.UnprocessableEntity, """{"title":"Quota exceeded","remaining":0}""")]
    [TestCase("conflict", HttpStatusCode.Conflict, "null")]
    public async Task OtherProblemPayloadsAreNotWrittenByTheProblemDetailsService(string kind, HttpStatusCode status, string expected)
    {
        PayloadTests.RequireTwoPhaseGeneration();
        await using var host = await TestHost.StartAsync(configureBuilder: builder =>
            builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
                context.ProblemDetails.Extensions["node"] = "test-node"));

        using var response = await host.Client.GetAsync($"/problems/{kind}");

        Assert.That(response.StatusCode, Is.EqualTo(status));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/problem+json"));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo(expected));
    }

    // When no writer accepts the request (here: Accept excludes JSON), the payload is written as without the service.
    [Test]
    public async Task ProblemDetailsPayloadsFallBackWhenTheServiceCannotWriteThem()
    {
        PayloadTests.RequireTwoPhaseGeneration();
        await using var host = await TestHost.StartAsync(configureBuilder: builder =>
            builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
                context.ProblemDetails.Extensions["node"] = "test-node"));

        using var request = new HttpRequestMessage(HttpMethod.Get, "/problems/missing");
        request.Headers.Accept.ParseAdd("text/plain");
        using var response = await host.Client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/problem+json"));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("""{"title":"Not found","status":404,"item":"42"}"""));
    }

    [Test]
    public async Task PublishedSchemaCanBeReadAndReplacedByAFilter()
    {
        PayloadTests.RequireTwoPhaseGeneration();
        await using var host = await TestHost.StartAsync(configureApp: app =>
        {
            var descriptor = app.MapOpenApiSchemas().Schemas.Single(schema => schema.PublicPath == "/openapi/problems.yaml");
            descriptor.Endpoint.WithName("json-test-schema").AddEndpointFilter(async (context, next) =>
            {
                var result = await next(context);
                return context.HttpContext.Request.Headers["x-replace-schema"] == "true" && result is IFileHttpResult
                    ? TypedResults.Text("replaced", statusCode: 203)
                    : result;
            });
        });

        using var original = await host.Client.GetAsync("/openapi/problems.yaml");
        Assert.That(original.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await original.Content.ReadAsStringAsync(), Does.Contain("Reflection-free validation problems"));

        using var request = new HttpRequestMessage(HttpMethod.Get, "/openapi/problems.yaml");
        request.Headers.Add("x-replace-schema", "true");
        using var replacement = await host.Client.SendAsync(request);
        Assert.That(replacement.StatusCode, Is.EqualTo(HttpStatusCode.NonAuthoritativeInformation));
        Assert.That(await replacement.Content.ReadAsStringAsync(), Is.EqualTo("replaced"));
    }
}