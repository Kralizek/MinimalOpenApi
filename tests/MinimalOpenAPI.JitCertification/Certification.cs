using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Http.HttpResults;

using MinimalOpenAPI.Samples.SmokeTest.Certification.Contracts;
using MinimalOpenAPI.Samples.SmokeTest.Certification.Endpoints;

namespace MinimalOpenAPI.Samples.SmokeTest;

// Echo bound values so the HTTP checks observe binding, wire format and application JSON options.

public sealed class GetCertItemHandler : GetCertItemEndpointBase
{
    public override Task<Results<Ok<GetCertItemEndpointBase.OkResponse>, GetCertItemEndpointBase.NotFoundProblem>> HandleAsync(
        long itemId, Parameters parameters, CancellationToken cancellationToken)
        => Task.FromResult<Results<Ok<GetCertItemEndpointBase.OkResponse>, GetCertItemEndpointBase.NotFoundProblem>>(itemId == 404
            ? new GetCertItemEndpointBase.NotFoundProblem(new ItemProblem { ItemId = itemId })
            : TypedResults.Ok(new GetCertItemEndpointBase.OkResponse
            {
                ItemId = itemId,
                Color = parameters.Color,
                Appearance = parameters.Appearance!.Value,
                Tags = parameters.Tags ?? [],
                Trace = parameters.XTrace,
                Visit = parameters.Visit!,
            }));
}

public sealed class RecordReadingHandler : RecordReadingEndpointBase
{
    public override Task<Created<Reading>> HandleAsync(Request request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Created("/cert/readings/1", new Reading
        {
            Temperature = request.Temperature,
            Label = request.Label,
            InternalNote = "removed by the application's resolver modifier",
        }));
}

public sealed class UploadCertFilesHandler : UploadCertFilesEndpointBase
{
    public override Task<Ok<UploadCertFilesEndpointBase.OkResponse>> HandleAsync(Request request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new UploadCertFilesEndpointBase.OkResponse
        {
            Text = string.Join('|',
                $"{request.Meta.Title}:{request.Meta.Rating?.ToString() ?? "-"}",
                string.Join(',', request.Files.Select(f => $"{f.FileName}={f.Length}")),
                string.Join(',', request.Scores ?? []),
                request.Labels ?? "-",
                request.Color?.ToString() ?? "-")
                + (request.Profile is { } profile ? $"|{profile.DisplayName}:{profile.Region}" : string.Empty),
        }));
}

public sealed class UploadProfile(string displayName)
{
    [StringLength(5)]
    public string DisplayName { get; } = displayName;

    public string Region { get; set; } = "unspecified";
}

/// <summary>allOf, read-only and write-only members in nested objects and dictionary values, and dictionaries.</summary>
public sealed class CreateCertPetHandler : CreateCertPetEndpointBase
{
    public override Task<Created<PetResponse>> HandleAsync(PetRequest request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Created("/cert/pets/p1", new PetResponse
        {
            Id = "p1",
            Name = request.Name,
            Owner = request.Owner is { } owner
                ? new OwnerResponse { Name = $"{owner.Name}:{(owner.Pin is null ? "no-pin" : "pin")}", Since = "2024" }
                : null,
            Labels = request.Labels,
            Notes = request.Notes?.ToDictionary(static n => n.Key, static n => new NoteResponse { Text = n.Value.Text, EditedBy = "handler" }),
        }));
}

/// <summary>A dictionary response.</summary>
public sealed class GetCertInventoryHandler : GetCertInventoryEndpointBase
{
    public override Task<Ok<Dictionary<string, int>>> HandleAsync(CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new Dictionary<string, int> { ["apples"] = 3, ["pears"] = 0 }));
}

/// <summary>
/// Seven distinct result types: a tail-nested <c>Results</c>, including a file result the handler returns and
/// typed problems.
/// </summary>
public sealed class GetCertOutcomeHandler : GetCertOutcomeEndpointBase
{
    public override Task<Results<OkFile, Created<Outcome>, Accepted<Outcome>, NoContent, NotFoundProblem, Results<Conflict<Outcome>, UnprocessableEntityProblem>>> HandleAsync(
        int code, CancellationToken cancellationToken)
    {
        Results<OkFile, Created<Outcome>, Accepted<Outcome>, NoContent, NotFoundProblem, Results<Conflict<Outcome>, UnprocessableEntityProblem>> result = code switch
        {
            200 => new OkFile("report-200"u8.ToArray(), fileDownloadName: "report.bin"),
            201 => TypedResults.Created("/cert/outcomes/201", new Outcome { Code = code }),
            202 => TypedResults.Accepted("/cert/outcomes/202", new Outcome { Code = code }),
            204 => TypedResults.NoContent(),
            409 => (Results<Conflict<Outcome>, UnprocessableEntityProblem>)TypedResults.Conflict(new Outcome { Code = code }),
            422 => (Results<Conflict<Outcome>, UnprocessableEntityProblem>)new UnprocessableEntityProblem(new ItemProblem { ItemId = code }),
            _ => new NotFoundProblem(new ItemProblem { ItemId = code }),
        };
        return Task.FromResult(result);
    }
}

/// <summary>An operation-level filter, added in <c>Configure</c>: it runs inside the generated endpoint.</summary>
public sealed class UploadCertFilesConfiguration : UploadCertFilesEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint)
        => endpoint.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers["X-Operation-Filter"] = "uploadCertFiles";
            return await next(context);
        });
}

/// <summary>An existing value type for the mapped <c>Temperature</c> component, serialized by an application converter.</summary>
public readonly record struct Celsius(double Degrees);

/// <summary>Registered in the HTTP JSON options: reads and writes the number, rounded to one decimal.</summary>
public sealed class CelsiusJsonConverter : JsonConverter<Celsius>
{
    public override Celsius Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => new(reader.GetDouble());

    public override void Write(Utf8JsonWriter writer, Celsius value, JsonSerializerOptions options)
        => writer.WriteNumberValue(Math.Round(value.Degrees, 1, MidpointRounding.AwayFromZero));
}

/// <summary>The payload of a handwritten endpoint, serialized through the application's own JSON context.</summary>
public sealed record AntiforgeryToken(string Token);

[JsonSerializable(typeof(AntiforgeryToken))]
public sealed partial class ApplicationJsonContext : JsonSerializerContext;
