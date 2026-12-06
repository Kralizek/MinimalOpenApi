using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

using MinimalOpenAPI.ValidationTests.Library.Contracts;
using MinimalOpenAPI.ValidationTests.Library.Endpoints;

namespace MinimalOpenAPI.ValidationTests;

public sealed class LibraryCreateItemEndpoint : LibraryCreateItemEndpointBase
{
    public override Task<Ok<LibraryEcho>> HandleAsync(LibraryItem body, CancellationToken cancellationToken)
    {
        HandlerCalls.Record(nameof(LibraryCreateItemEndpoint));
        return Task.FromResult(TypedResults.Ok(new LibraryEcho { Summary = $"name={body.Name}" }));
    }
}

public sealed class LibraryFilterEndpoint : LibraryFilterEndpointBase
{
    public override Task<Ok<LibraryEcho>> HandleAsync(Parameters parameters, CancellationToken cancellationToken)
    {
        HandlerCalls.Record(nameof(LibraryFilterEndpoint));
        return Task.FromResult(TypedResults.Ok(new LibraryEcho { Summary = $"status={parameters.Status};term={parameters.Term}" }));
    }
}

/// <summary>Counts handler invocations, so tests can assert that rejected requests never reach a handler.</summary>
public static class HandlerCalls
{
    private static readonly ConcurrentDictionary<string, int> Calls = new();

    public static void Record(string handler) => Calls.AddOrUpdate(handler, 1, static (_, count) => count + 1);

    public static int Count(string handler) => Calls.TryGetValue(handler, out var count) ? count : 0;
}

/// <summary>
/// A handwritten endpoint mapped by the library, to show that the class-library limitation is ASP.NET Core's (and,
/// on .NET 11, that the library's generated validation registration covers it as an explicit call would).
/// </summary>
public static class LibraryHandwrittenEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
        => app.MapPost("/library/handwritten/items", static (LibraryHandwrittenItem item) => TypedResults.Ok(new LibraryHandwrittenEcho($"name={item.Name}")));
}

public sealed class LibraryHandwrittenItem
{
    [MinLength(3)]
    public string Name { get; set; } = string.Empty;
}

public sealed record LibraryHandwrittenEcho(string Summary);