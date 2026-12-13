using Microsoft.AspNetCore.Http.HttpResults;

using ReflectionFree.Payloads.Contracts;
using ReflectionFree.Payloads.Endpoints;

namespace ReflectionFree;

// Handlers returning fixed values, so tests can assert the exact JSON every payload type produces.

public sealed class GetCountHandler : GetCountEndpointBase
{
    public override Task<Ok<int?>> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(TypedResults.Ok<int?>(7));
}

public sealed class SetFlagHandler : SetFlagEndpointBase
{
    public override Task<Ok<bool?>> HandleAsync(bool request, CancellationToken cancellationToken) => Task.FromResult(TypedResults.Ok<bool?>(!request));
}

public sealed class GetNoteHandler : GetNoteEndpointBase
{
    public override Task<Ok<string?>> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(TypedResults.Ok<string?>("n"));
}

public sealed class GetStatusHandler : GetStatusEndpointBase
{
    public override Task<Ok<OptionalStatus>> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(TypedResults.Ok(OptionalStatus.Closed));
}

public sealed class SetPetHandler : SetPetEndpointBase
{
    public override Task<Ok<Pet?>> HandleAsync(Pet request, CancellationToken cancellationToken) => Task.FromResult(TypedResults.Ok<Pet?>(request));
}

public sealed class GetMoneyHandler : GetMoneyEndpointBase
{
    public override Task<Ok<Money?>> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(TypedResults.Ok<Money?>(new Money(12.5m)));
}

public sealed class GetTagHandler : GetTagEndpointBase
{
    public override Task<Ok<Tag?>> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(TypedResults.Ok<Tag?>(new Tag { Name = "red" }));
}

public sealed class GetDayHandler : GetDayEndpointBase
{
    public override Task<Ok<DateOnly>> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(TypedResults.Ok(new DateOnly(2026, 12, 2)));
}

public sealed class CreateOrderHandler : CreateOrderEndpointBase
{
    public override Task<Results<Created<Order>, NotFoundProblem, ConflictProblem>> HandleAsync(Order request, CancellationToken cancellationToken)
        => Task.FromResult<Results<Created<Order>, NotFoundProblem, ConflictProblem>>(request.Id switch
        {
            "missing" => new NotFoundProblem(new Microsoft.AspNetCore.Mvc.ProblemDetails { Title = "Missing" }),
            "taken" => new ConflictProblem(new ConflictResponse { ConflictingId = "taken" }),
            _ => TypedResults.Created($"/orders/{request.Id}", request),
        });
}

public sealed class AcceptRequiredNullableHandler : AcceptRequiredNullableEndpointBase
{
    public override Task<Ok<DirectionalDetailResponse>> HandleAsync(Request request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new DirectionalDetailResponse { Input = request.Detail.Input, Output = request.Label }));
}

public sealed class GetIdHandler : GetIdEndpointBase
{
    public override Task<Ok<Guid>> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(TypedResults.Ok(Guid.Empty));
}

public sealed class GetIdOrNullHandler : GetIdOrNullEndpointBase
{
    public override Task<Ok<Guid?>> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(TypedResults.Ok<Guid?>(Guid.Empty));
}

public sealed class GetWhenHandler : GetWhenEndpointBase
{
    public override Task<Ok<DateTimeOffset>> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(TypedResults.Ok(DateTimeOffset.UnixEpoch));
}

public sealed class GetDateHandler : GetDateEndpointBase
{
    public override Task<Ok<DateOnly?>> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(TypedResults.Ok<DateOnly?>(new DateOnly(2026, 1, 1)));
}

public sealed class GetTimeHandler : GetTimeEndpointBase
{
    public override Task<Ok<string>> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(TypedResults.Ok("10:00:00"));
}

public sealed class GetLinkHandler : GetLinkEndpointBase
{
    public override Task<Ok<string>> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(TypedResults.Ok("https://example.org/"));
}

public sealed class GetAnyHandler : GetAnyEndpointBase
{
    public override Task<Ok> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(TypedResults.Ok());
}

public sealed class GetIdsHandler : GetIdsEndpointBase
{
    public override Task<Ok<Guid[]>> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(TypedResults.Ok(new[] { Guid.Empty }));
}

public sealed class GetScoresHandler : GetScoresEndpointBase
{
    public override Task<Ok<Dictionary<string, double>>> HandleAsync(CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new Dictionary<string, double> { ["a"] = 1.5 }));
}

public sealed class GetCount31Handler : ReflectionFree.Payloads31.Endpoints.GetCount31EndpointBase
{
    public override Task<Ok<int?>> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(TypedResults.Ok<int?>(3));
}

public sealed class GetLevel31Handler : ReflectionFree.Payloads31.Endpoints.GetLevel31EndpointBase
{
    public override Task<Ok<string?>> HandleAsync(CancellationToken cancellationToken) => Task.FromResult(TypedResults.Ok<string?>(null));
}

// Every optional member set when mode is "set"; only the required ones otherwise.
public sealed class GetPresenceHandler : GetPresenceEndpointBase
{
    public override Task<Ok<Presence>> HandleAsync(string mode, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(mode == "set"
            ? new Presence
            {
                RequiredName = "r",
                RequiredNote = "n",
                RequiredCount = 1,
                OptionalName = "o",
                OptionalNote = "m",
                OptionalCount = 2,
                OptionalNullableCount = 3,
                OptionalFlag = false,
                OptionalWhen = DateTimeOffset.UnixEpoch,
                OptionalId = Guid.Empty,
                OptionalStatus = Status.Open,
                OptionalNullableStatus = OptionalStatus.Closed,
                OptionalDog = new Dog { Bark = "woof" },
                OptionalChild = new PresenceOptionalChild { Size = 4 },
                OptionalTags = ["t"],
                OptionalScores = new Dictionary<string, double> { ["a"] = 1.5 },
                OptionalMoney = new Money(5m),
                OptionalNullableMoney = new Money(6m),
            }
            : new Presence { RequiredName = "r", RequiredNote = null, RequiredCount = 0 }));
}

public sealed class GetPresence31Handler : ReflectionFree.Payloads31.Endpoints.GetPresence31EndpointBase
{
    public override Task<Ok<OkResponse>> HandleAsync(string mode, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(mode == "set"
            ? new OkResponse
            {
                RequiredName = "r",
                RequiredNote = "n",
                OptionalName = "o",
                OptionalNote = "m",
                OptionalCount = 0,
                OptionalNullableCount = 1,
                OptionalChild = new OkResponseOptionalChild(),
            }
            : new OkResponse { RequiredName = "r", RequiredNote = null }));
}