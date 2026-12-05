using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Http.HttpResults;

using MinimalOpenAPI.Samples.SmokeTest.Certification.Contracts;
using MinimalOpenAPI.Samples.SmokeTest.Certification.Endpoints;

namespace MinimalOpenAPI.Samples.SmokeTest;

// Certification coverage for #128 (phase 5, work package F): each handler echoes what it was bound to,
// so the native HTTP checks observe binding, the wire format and the configured JSON options.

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
                Tags = parameters.Tags ?? [],
                Trace = parameters.XTrace,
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
                request.Color?.ToString() ?? "-"),
        }));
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
