using System.Globalization;

using Microsoft.AspNetCore.Http.HttpResults;

using MinimalOpenAPI.ValidationTests.Validation.Contracts;
using MinimalOpenAPI.ValidationTests.Validation.Endpoints;

namespace MinimalOpenAPI.ValidationTests;

// Ordinary handlers written against the public handler-facing types: they record each invocation and echo the
// values they received, so tests can tell a rejected request (never reaching the handler) from an accepted one.

public sealed class CreateItemEndpoint : CreateItemEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Item body, CancellationToken cancellationToken)
        => Echo(nameof(CreateItemEndpoint), $"name={body.Name};quantity={Show(body.Quantity)};tags={List(body.Tags)}");

    internal static Task<Ok<Echo>> Echo(string handler, string summary)
    {
        HandlerCalls.Record(handler);
        return Task.FromResult(TypedResults.Ok(new Echo { Summary = summary }));
    }

    internal static string Show(object? value) => value switch
    {
        null => "null",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString()!,
    };

    internal static string List<T>(IEnumerable<T>? values) => values is null ? "null" : $"[{string.Join(",", values.Select(static v => Show(v)))}]";
}

public sealed class SearchEndpoint : SearchEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Parameters parameters, CancellationToken cancellationToken)
        => CreateItemEndpoint.Echo(nameof(SearchEndpoint), $"term={parameters.Term};limit={CreateItemEndpoint.Show(parameters.Limit)};trace={CreateItemEndpoint.Show(parameters.XTrace)}");
}

public sealed class FilterEndpoint : FilterEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Parameters parameters, CancellationToken cancellationToken)
        => CreateItemEndpoint.Echo(nameof(FilterEndpoint), $"status={parameters.Status};term={parameters.Term};limit={CreateItemEndpoint.Show(parameters.Limit)};trace={CreateItemEndpoint.Show(parameters.XTrace)}");
}

public sealed class GetByStatusEndpoint : GetByStatusEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Status status, Parameters parameters, CancellationToken cancellationToken)
        => CreateItemEndpoint.Echo(nameof(GetByStatusEndpoint), $"status={status};term={parameters.Term}");
}

public sealed class GetCodeEndpoint : GetCodeEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(string code, CancellationToken cancellationToken)
        => CreateItemEndpoint.Echo(nameof(GetCodeEndpoint), $"code={code}");
}

public sealed class UploadEndpoint : UploadEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Request request, CancellationToken cancellationToken)
        => CreateItemEndpoint.Echo(nameof(UploadEndpoint), string.Join(";",
            $"title={request.Title}",
            $"count={CreateItemEndpoint.Show(request.Count)}",
            $"status={CreateItemEndpoint.Show(request.Status)}",
            $"scores={CreateItemEndpoint.List(request.Scores)}",
            $"tags={CreateItemEndpoint.List(request.Tags)}",
            $"document={request.Document.FileName}",
            $"attachments={CreateItemEndpoint.List(request.Attachments?.Select(static f => f.FileName))}",
            $"details={CreateItemEndpoint.Show(request.Details?.Name)}",
            $"states={CreateItemEndpoint.List(request.States)}"));
}

public sealed class UploadEndpointConfiguration : UploadEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => endpoint.DisableAntiforgery();
}

/// <summary>
/// A mapped multipart component (#128): constructed field by field, then validated by ASP.NET Core validation with its
/// own annotations, not the schema's.
/// </summary>
public sealed class ProfileCard
{
    [System.ComponentModel.DataAnnotations.StringLength(5)]
    public string? Name { get; set; }

    [System.ComponentModel.DataAnnotations.Range(0, 150)]
    public int Age { get; set; }
}

/// <summary>
/// A mapped multipart component created by its factory (#128), validated by ASP.NET Core validation with its own
/// annotations and <see cref="System.ComponentModel.DataAnnotations.IValidatableObject"/>.
/// </summary>
public sealed class PassCard
    : IMinimalOpenApiFactory<PassCard, MinimalOpenAPI.ValidationTests.Validation.Contracts.PassFactoryInput>,
      System.ComponentModel.DataAnnotations.IValidatableObject
{
    private PassCard(string code) => Code = code;

    [System.ComponentModel.DataAnnotations.StringLength(3)]
    public string Code { get; }

    public static PassCard Create(MinimalOpenAPI.ValidationTests.Validation.Contracts.PassFactoryInput input) => new(input.Code);

    public IEnumerable<System.ComponentModel.DataAnnotations.ValidationResult> Validate(System.ComponentModel.DataAnnotations.ValidationContext validationContext)
    {
        if (Code == "bad")
            yield return new System.ComponentModel.DataAnnotations.ValidationResult("The code is revoked.", [nameof(Code)]);
    }
}

public sealed class SubmitProfileEndpoint : SubmitProfileEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Request request, CancellationToken cancellationToken)
        => CreateItemEndpoint.Echo(nameof(SubmitProfileEndpoint), $"profile={request.Profile.Name}/{request.Profile.Age}{(request.Pass is null ? string.Empty : ";pass=" + request.Pass.Code)}");
}

public sealed class SubmitProfileEndpointConfiguration : SubmitProfileEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => endpoint.DisableAntiforgery();
}

public sealed class SubmitConstraintsEndpoint : SubmitConstraintsEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Request request, CancellationToken cancellationToken)
        => CreateItemEndpoint.Echo(nameof(SubmitConstraintsEndpoint),
            $"big={CreateItemEndpoint.Show(request.Big)};code={CreateItemEndpoint.Show(request.Code)};id={CreateItemEndpoint.Show(request.Id)};numbers={CreateItemEndpoint.List(request.Numbers)}");
}

public sealed class SubmitConstraintsEndpointConfiguration : SubmitConstraintsEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => endpoint.DisableAntiforgery();
}

public sealed class CreateConstrainedEndpoint : CreateConstrainedEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Constrained body, CancellationToken cancellationToken)
        => CreateItemEndpoint.Echo(nameof(CreateConstrainedEndpoint),
            $"big={CreateItemEndpoint.Show(body.Big)};code={CreateItemEndpoint.Show(body.Code)};id={CreateItemEndpoint.Show(body.Id)};numbers={CreateItemEndpoint.List(body.Numbers)}");
}
/// <summary>Mapped to the Line schema; an array of it makes the form bind through the complex form mapper (#128).</summary>
public sealed class LineCard
{
    public string? Name { get; set; }
}

public sealed class SubmitOrderEndpoint : SubmitOrderEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Request request, CancellationToken cancellationToken)
        => CreateItemEndpoint.Echo(nameof(SubmitOrderEndpoint), $"reference={CreateItemEndpoint.Show(request.Reference)};lines={CreateItemEndpoint.List(request.Lines?.Select(static l => l.Name))}");
}

public sealed class SubmitOrderEndpointConfiguration : SubmitOrderEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => endpoint.DisableAntiforgery();
}

/// <summary>Mapped to the Badge schema: its optional init-only member cannot be assigned conditionally (MOA029).</summary>
public sealed class BadgeCard
{
    public string? Label { get; init; } = "none";
}

public sealed class SubmitBadgeEndpoint : SubmitBadgeEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Request request, CancellationToken cancellationToken)
        => CreateItemEndpoint.Echo(nameof(SubmitBadgeEndpoint), $"note={CreateItemEndpoint.Show(request.Note)};badge={CreateItemEndpoint.Show(request.Badge?.Label)}");
}

public sealed class SubmitBadgeEndpointConfiguration : SubmitBadgeEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => endpoint.DisableAntiforgery();
}