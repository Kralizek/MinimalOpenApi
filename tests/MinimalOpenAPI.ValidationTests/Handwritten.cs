using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Mvc;

namespace MinimalOpenAPI.ValidationTests;

// Handwritten endpoints equivalent to the generated ones: the same constraints, bound the same way. They tell a
// MinimalOpenAPI defect apart from ASP.NET Core behaviour.

public sealed record HandwrittenItem
{
    [JsonPropertyName("name")]
    [StringLength(10, MinimumLength = 3)]
    public required string Name { get; init; }

    [JsonPropertyName("quantity")]
    [System.ComponentModel.DataAnnotations.Range(1, 100)]
    public int? Quantity { get; init; }

    [JsonPropertyName("tags")]
    [MaxLength(2)]
    public string[]? Tags { get; init; }
}

public sealed record HandwrittenSearch
{
    [FromQuery(Name = "term")]
    [MinLength(3)]
    public string Term { get; init; } = default!;

    [FromQuery(Name = "limit")]
    [System.ComponentModel.DataAnnotations.Range(1, 50)]
    public int? Limit { get; init; }

    [FromHeader(Name = "X-Trace")]
    [MaxLength(5)]
    public string? XTrace { get; init; }
}

public sealed class HandwrittenUpload
{
    [FromForm(Name = "title")]
    [MinLength(3)]
    public string? Title { get; init; }

    [FromForm(Name = "count")]
    [System.ComponentModel.DataAnnotations.Range(1, 10)]
    public int? Count { get; init; }

    [FromForm(Name = "scores")]
    [MaxLength(2)]
    public int[]? Scores { get; init; }

    [FromForm(Name = "details.name")]
    [MaxLength(5)]
    public string? Details_Name { get; init; }

    [FromForm(Name = "document")]
    public IFormFile? Document { get; init; }
}

// Not a generated type: with MinimalOpenApiPreCompilation=false the Request Delegate Generator cannot see those.
public sealed record HandwrittenEcho(string Summary);

internal static class HandwrittenEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/handwritten/items", static (HandwrittenItem item) => TypedResults.Ok(new HandwrittenEcho($"name={item.Name}")));
        app.MapGet("/handwritten/search", static ([AsParameters] HandwrittenSearch search) => TypedResults.Ok(new HandwrittenEcho($"term={search.Term}")));
        app.MapPost("/handwritten/uploads", static ([AsParameters] HandwrittenUpload upload) => TypedResults.Ok(new HandwrittenEcho($"title={upload.Title}")))
            .DisableAntiforgery()
            .AddEndpointFilter(RequireDocument);
    }

    // The equivalent of the generated required-field check: an endpoint filter rejecting a form without "document".
    private static async ValueTask<object?> RequireDocument(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var form = await context.HttpContext.Request.ReadFormAsync(context.HttpContext.RequestAborted);
        if (form.Files.GetFile("document") is null)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["document"] = ["The document field is required."] });

        return await next(context);
    }
}