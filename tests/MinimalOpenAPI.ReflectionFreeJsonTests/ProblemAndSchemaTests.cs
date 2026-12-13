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
    public override Task<Results<NoContent, BadRequestProblem, NotFoundProblem, ConflictProblem, UnprocessableEntityProblem>> HandleAsync(
        string kind, CancellationToken cancellationToken)
        => Task.FromResult<Results<NoContent, BadRequestProblem, NotFoundProblem, ConflictProblem, UnprocessableEntityProblem>>(kind switch
        {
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