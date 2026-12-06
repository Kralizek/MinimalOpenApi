using System.Net;
using System.Text.Json;

using Microsoft.AspNetCore.Http.HttpResults;

using ReflectionFree.Problems.Endpoints;

namespace ReflectionFree;

public sealed class ValidateNameHandler : ValidateNameEndpointBase
{
    public override Task<NoContent> HandleAsync(Request request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.NoContent());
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