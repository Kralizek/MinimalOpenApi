using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

using MinimalOpenAPI.Samples.UnionsAndEnums.Openapi.Contracts;
using MinimalOpenAPI.Samples.UnionsAndEnums.Openapi.Endpoints;

namespace MinimalOpenAPI.Samples.UnionsAndEnums;

/// <summary>
/// Handles <c>GET /shelters/{region}/pets</c>. The route, query and header values arrive as generated enums,
/// bound from their authored values (<c>north-east</c>, <c>on-hold</c>); <see cref="Pet"/> is a native union.
/// </summary>
public sealed class ListPetsHandler(IPetRepository pets) : ListPetsEndpointBase
{
    public override Task<Ok<Pet[]>> HandleAsync(Region region, Parameters parameters, CancellationToken cancellationToken)
    {
        IEnumerable<PetRecord> records = pets.List(region);

        if (parameters.Status is { Length: > 0 } statuses)
            records = records.Where(record => statuses.Contains(record.Status));

        records = parameters.XSort switch
        {
            SortOrder.Name => records.OrderBy(record => NameOf(record.Pet), StringComparer.Ordinal),
            SortOrder.Newest => records.OrderByDescending(record => record.Id),
            _ => records,
        };

        return Task.FromResult(TypedResults.Ok(records.Select(record => record.Pet).ToArray()));
    }

    /// <summary>A union is inspected with pattern matching on its cases.</summary>
    internal static string NameOf(Pet pet) => pet switch
    {
        Dog dog => dog.Name,
        Cat cat => cat.Name,
    };
}

/// <summary>Handles <c>POST /shelters/{region}/pets</c>: the JSON request body is a native union.</summary>
public sealed class RegisterPetHandler(IPetRepository pets) : RegisterPetEndpointBase
{
    public override Task<Results<Created<PetRecord>, BadRequestProblem>> HandleAsync(
        Region region,
        Pet request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(ListPetsHandler.NameOf(request)))
        {
            return Task.FromResult<Results<Created<PetRecord>, BadRequestProblem>>(
                new BadRequestProblem(new ProblemDetails { Title = "A pet needs a name." }));
        }

        var record = pets.Add(region, request);
        return Task.FromResult<Results<Created<PetRecord>, BadRequestProblem>>(
            TypedResults.Created($"/pets/{record.Id}", record));
    }
}

/// <summary>
/// Handles <c>POST /pets/{id}/adoption</c>. <see cref="AdoptionOutcome"/> is a union of the generated
/// <see cref="PetStatus"/> enum and the <see cref="Adoption"/> object: an available pet is adopted, otherwise
/// its current status is returned.
/// </summary>
public sealed class AdoptPetHandler(IPetRepository pets) : AdoptPetEndpointBase
{
    public override Task<Results<Ok<AdoptionOutcome>, NotFoundProblem>> HandleAsync(
        int id,
        Request request,
        CancellationToken cancellationToken)
    {
        if (pets.Find(id) is not { } pet)
        {
            return Task.FromResult<Results<Ok<AdoptionOutcome>, NotFoundProblem>>(
                new NotFoundProblem(new NotFoundResponse { PetId = id }));
        }

        if (pet.Status != PetStatus.Available)
            return Task.FromResult<Results<Ok<AdoptionOutcome>, NotFoundProblem>>(TypedResults.Ok<AdoptionOutcome>(pet.Status));

        pets.Update(pet with { Status = PetStatus.Adopted });
        AdoptionOutcome outcome = new Adoption { PetId = id, Adopter = request.Adopter };
        return Task.FromResult<Results<Ok<AdoptionOutcome>, NotFoundProblem>>(TypedResults.Ok(outcome));
    }
}

/// <summary>
/// Handles <c>POST /pets/{id}/photos</c>: a multipart form with a file, a generated enum and a nested record.
/// </summary>
public sealed class UploadPhotoHandler : UploadPhotoEndpointBase
{
    public override Task<Ok<OkResponse>> HandleAsync(int id, Request request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new OkResponse
        {
            FileName = request.Photo.FileName,
            Length = request.Photo.Length,
            Status = request.Status,
            Caption = request.Caption,
            TakenBy = request.Details?.TakenBy,
        }));
}

/// <summary>Disables antiforgery for the multipart endpoint, as the sample has no antiforgery tokens.</summary>
public sealed class UploadPhotoEndpointConfiguration : UploadPhotoEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => endpoint.DisableAntiforgery();
}