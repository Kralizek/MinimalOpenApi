using System.Security.Claims;

using Microsoft.AspNetCore.Http.HttpResults;

using MinimalOpenAPI.Samples.AuthenticatedUser.Openapi.Contracts;
using MinimalOpenAPI.Samples.AuthenticatedUser.Openapi.Endpoints;

namespace MinimalOpenAPI.Samples.AuthenticatedUser;

/// <summary>Reads the principal directly from <see cref="IHttpContextAccessor"/> while the request executes.</summary>
public sealed class GetMeHandler(IHttpContextAccessor accessor) : GetMeEndpointBase
{
    public override Task<Ok<UserInfo>> HandleAsync(CancellationToken cancellationToken)
    {
        // Read HttpContext inside HandleAsync, not in the constructor.
        var user = accessor.HttpContext?.User
            ?? throw new InvalidOperationException("GetMeHandler runs only during an HTTP request.");
        return Task.FromResult(TypedResults.Ok(new UserInfo { Name = user.FindFirstValue(ClaimTypes.Name)! }));
    }
}

/// <summary>Uses the application-owned <see cref="ICurrentUser"/> service, which keeps HTTP out of the handler.</summary>
public sealed class ListMyNotesHandler(NoteStore store, ICurrentUser currentUser) : ListMyNotesEndpointBase
{
    public override Task<Ok<Note[]>> HandleAsync(CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(store.ListByOwner(currentUser.Id)));
}

/// <summary>The owner comes from the authenticated principal; the request body cannot set it.</summary>
public sealed class CreateNoteHandler(NoteStore store, ICurrentUser currentUser) : CreateNoteEndpointBase
{
    public override Task<Created<Note>> HandleAsync(Request request, CancellationToken cancellationToken)
    {
        var note = store.Add(currentUser.Id, request.Text);
        return Task.FromResult(TypedResults.Created($"/notes/{note.Id}", note));
    }
}