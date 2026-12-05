using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

using MinimalOpenAPI.Samples.SmokeTest.Problems.Endpoints;

namespace MinimalOpenAPI.Samples.SmokeTest;

public sealed class GetProblemHandler : GetProblemEndpointBase
{
    public override Task<Results<NotFoundProblem, ConflictProblem>> HandleAsync(string kind, CancellationToken cancellationToken)
        => Task.FromResult<Results<NotFoundProblem, ConflictProblem>>(kind == "missing"
            ? new NotFoundProblem(new ProblemDetails { Title = "Missing" })
            : new ConflictProblem(new ConflictResponse { Reason = "Taken" }));
}

public sealed class ValidateNameHandler : ValidateNameEndpointBase
{
    public override Task<NoContent> HandleAsync(Request request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.NoContent());
}

/// <summary>An existing domain type for the mapped <c>Contact</c> component, with its own validation.</summary>
public sealed class ContactCard
{
    [System.ComponentModel.DataAnnotations.StringLength(5)]
    public required string Name { get; init; }

    public int Age { get; set; } = -1;
}

/// <summary>An existing collection type for the mapped <c>ScoreList</c> component.</summary>
public sealed class ScoreList : List<int>;

public sealed class SubmitContactHandler : MinimalOpenAPI.Samples.SmokeTest.Forms.Endpoints.SubmitContactEndpointBase
{
    public override Task<Ok<OkResponse>> HandleAsync(Request request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new OkResponse
        {
            Text = $"{request.Contact.Name}/{request.Contact.Age}/{string.Join(",", request.Scores ?? [])}",
        }));
}

public sealed class SubmitContactConfiguration : MinimalOpenAPI.Samples.SmokeTest.Forms.Endpoints.SubmitContactEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => endpoint.DisableAntiforgery();
}
