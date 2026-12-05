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