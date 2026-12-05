using System.Collections.Concurrent;
using System.Globalization;

using Microsoft.AspNetCore.Http.HttpResults;

using MinimalOpenAPI.FormBindingTests.Multipart.Contracts;
using MinimalOpenAPI.FormBindingTests.Multipart.Endpoints;

namespace MinimalOpenAPI.FormBindingTests;

public sealed record PostalAddress(string Street, string City);

public sealed class NumberList : List<int>;

/// <summary>A mapped type with initializers, which the constructed binding preserves for absent fields (#128).</summary>
public sealed class ContactCard
{
    public string? Name { get; set; }

    public string Country { get; set; } = "SE";

    public int Age { get; set; } = -1;

    public ShipmentState? State { get; set; }

    public IReadOnlyList<string>? Tags { get; set; }

    public PostalAddress? Home { get; set; }

    public static int Constructed;

    public ContactCard() => Interlocked.Increment(ref Constructed);

    public override string ToString()
        => $"{Name ?? "null"}/{Country}/{Age}/{State?.ToString() ?? "null"}/{SubmitAllEndpoint.List(Tags)}/{(Home is null ? "null" : $"{Home.Street}|{Home.City}")}";
}

/// <summary>A mapped type that cannot be constructed from its schema (an optional field is init-only): bound at run time.</summary>
public sealed class Badge
{
    public string? Label { get; init; } = "none";
}

public sealed class SubmitConstructedEndpoint : SubmitConstructedEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Request request, CancellationToken cancellationToken)
    {
        HandlerCalls.Record(nameof(SubmitConstructedEndpoint));
        return Task.FromResult(TypedResults.Ok(new Echo
        {
            Summary = $"to={request.To.Street}/{request.To.City};contact={request.Contact?.ToString() ?? "null"};numbers={SubmitAllEndpoint.List(request.Numbers?.Select(static n => n.ToString(CultureInfo.InvariantCulture)))};details.contact={request.Details?.Contact?.ToString() ?? "null"}",
        }));
    }
}

public sealed class SubmitConstructedEndpointConfiguration : SubmitConstructedEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => FormEndpoints.Configure(endpoint);
}

public sealed class SubmitFallbackEndpoint : SubmitFallbackEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Request request, CancellationToken cancellationToken)
    {
        HandlerCalls.Record(nameof(SubmitFallbackEndpoint));
        return Task.FromResult(TypedResults.Ok(new Echo { Summary = $"badge={request.Badge.Label ?? "null"}" }));
    }
}

public sealed class SubmitFallbackEndpointConfiguration : SubmitFallbackEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => FormEndpoints.Configure(endpoint);
}

public sealed class SubmitMappedEndpoint : SubmitMappedEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Request request, CancellationToken cancellationToken)
    {
        HandlerCalls.Record(nameof(SubmitMappedEndpoint));
        return Task.FromResult(TypedResults.Ok(new Echo
        {
            Summary = $"to={request.To.Street}/{request.To.City};copies={SubmitAllEndpoint.List(request.Copies?.Select(static a => $"{a.Street}/{a.City}"))};state={request.State};numbers={SubmitAllEndpoint.List(request.Numbers?.Select(static n => n.ToString(CultureInfo.InvariantCulture)))}",
        }));
    }
}

public sealed class SubmitMappedEndpointConfiguration : SubmitMappedEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => FormEndpoints.Configure(endpoint);
}

public sealed class SubmitPartiesEndpoint : SubmitPartiesEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Request request, CancellationToken cancellationToken)
    {
        HandlerCalls.Record(nameof(SubmitPartiesEndpoint));
        return Task.FromResult(TypedResults.Ok(new Echo
        {
            Summary = string.Join(";",
                $"sender={Describe(request.Sender.Name, request.Sender.Address.City, request.Sender.Address.Zip)}",
                $"recipient={Describe(request.Recipient.Name, request.Recipient.Address.City, request.Recipient.Address.Zip)}",
                $"helpers={SubmitAllEndpoint.Show(request.MinimalOpenApiGeneratedEndpointRouteBuilderExtensions)}",
                $"labels={SubmitAllEndpoint.List(request.Labels)}"),
        }));
    }

    private static string Describe(string? name, string city, int? zip)
        => $"{SubmitAllEndpoint.Show(name)}@{city}/{SubmitAllEndpoint.Show(zip?.ToString(CultureInfo.InvariantCulture))}";
}

public sealed class SubmitPartiesEndpointConfiguration : SubmitPartiesEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => FormEndpoints.Configure(endpoint);
}

// Ordinary handlers written against the public handler-facing request records: they must compile and behave
// the same whatever the endpoint mapping binds.

public sealed class SubmitAllEndpoint : SubmitAllEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Request request, CancellationToken cancellationToken)
    {
        HandlerCalls.Record(nameof(SubmitAllEndpoint));
        return Task.FromResult(TypedResults.Ok(new Echo { Summary = Describe(request) }));
    }

    internal static string Describe(Request r) => string.Join(";",
        $"title={r.Title}",
        $"display-name={Show(r.DisplayName)}",
        $"count={r.Count}",
        $"ratio={Show(r.Ratio?.ToString(CultureInfo.InvariantCulture))}",
        $"enabled={Show(r.Enabled?.ToString())}",
        $"day={Show(r.Day?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))}",
        $"id={Show(r.Id?.ToString())}",
        $"state={Show(r.State?.ToString())}",
        $"tags={List(r.Tags)}",
        $"scores={List(r.Scores?.Select(static s => s.ToString(CultureInfo.InvariantCulture)))}",
        $"states={List(r.States?.Select(static s => s.ToString()))}",
        $"document={Show(r.Document?.FileName)}",
        $"attachments={List(r.Attachments?.Select(static f => f.FileName))}",
        $"details={(r.Details is null ? "null" : $"{r.Details.Name}/{Show(r.Details.Level?.ToString(CultureInfo.InvariantCulture))}/{Show(r.Details.Kind?.ToString())}")}",
        $"extra={(r.Extra is null ? "null" : $"{Show(r.Extra.Note)}/{Show(r.Extra.Priority?.ToString(CultureInfo.InvariantCulture))}")}");

    internal static string Show(string? value) => value is null ? "null" : $"'{value}'";

    internal static string List(IEnumerable<string?>? values) => values is null ? "null" : $"[{string.Join(",", values.Select(Show))}]";
}

public sealed class SubmitOptionalEndpoint : SubmitOptionalEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Request request, CancellationToken cancellationToken)
    {
        HandlerCalls.Record(nameof(SubmitOptionalEndpoint));
        return Task.FromResult(TypedResults.Ok(new Echo
        {
            Summary = request is null
                ? "request=null"
                : $"note={SubmitAllEndpoint.Show(request.Note)};size={SubmitAllEndpoint.Show(request.Size?.ToString(CultureInfo.InvariantCulture))}",
        }));
    }
}

public sealed class SubmitEnumsEndpoint : SubmitEnumsEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Request request, CancellationToken cancellationToken)
    {
        HandlerCalls.Record(nameof(SubmitEnumsEndpoint));
        return Task.FromResult(TypedResults.Ok(new Echo
        {
            Summary = string.Join(";",
                $"state={request.State}",
                $"mark={request.Mark}",
                $"optional-mark={SubmitAllEndpoint.Show(request.OptionalMark?.ToString())}",
                $"marks={SubmitAllEndpoint.List(request.Marks?.Select(static m => m.ToString()))}"),
        }));
    }
}

public sealed class SubmitEnumsEndpointConfiguration : SubmitEnumsEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => FormEndpoints.Configure(endpoint);
}

/// <summary>Counts handler invocations, so tests can assert that rejected requests never reach a handler.</summary>
internal static class HandlerCalls
{
    private static readonly ConcurrentDictionary<string, int> Calls = new();

    public static void Record(string handler) => Calls.AddOrUpdate(handler, 1, static (_, count) => count + 1);

    public static int Count(string handler) => Calls.TryGetValue(handler, out var count) ? count : 0;
}

public sealed class SubmitAllEndpointConfiguration : SubmitAllEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => FormEndpoints.Configure(endpoint);
}

public sealed class SubmitOptionalEndpointConfiguration : SubmitOptionalEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => FormEndpoints.Configure(endpoint);
}

/// <summary>Per-host endpoint configuration: antiforgery is disabled unless a test asks for it.</summary>
internal static class FormEndpoints
{
    public static bool RequireAntiforgery { get; set; }

    public static void Configure(RouteHandlerBuilder endpoint)
    {
        if (!RequireAntiforgery)
            endpoint.DisableAntiforgery();
    }
}

/// <summary>
/// An immutable mapped type created by its factory (#128): a private constructor and an explicit static
/// implementation, which MinimalOpenAPI calls with the generated <see cref="PlaceFactoryInput"/>.
/// </summary>
public sealed class Place : IMinimalOpenApiFactory<Place, PlaceFactoryInput>
{
    public static int Created;

    private Place(string name, string city, int visits, ShipmentState? state)
        => (Name, City, Visits, State) = (name, city, visits, state);

    public string Name { get; }

    public string City { get; }

    public int Visits { get; }

    public ShipmentState? State { get; }

    // The factory owns the defaults of absent values.
    static Place IMinimalOpenApiFactory<Place, PlaceFactoryInput>.Create(PlaceFactoryInput input)
    {
        Interlocked.Increment(ref Created);
        return new Place(input.Name, input.City ?? "Stockholm", input.Visits ?? 0, input.State);
    }

    public override string ToString() => $"{Name}/{City}/{Visits}/{State?.ToString() ?? "null"}";
}

/// <summary>A mapped primitive collection created by its factory from the posted items.</summary>
public sealed class Tally : IMinimalOpenApiFactory<Tally, int[]>
{
    private Tally(int total) => Total = total;

    public int Total { get; }

    public static Tally Create(int[] input) => new(input.Sum());
}

public sealed class SubmitFactoryEndpoint : SubmitFactoryEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Request request, CancellationToken cancellationToken)
    {
        HandlerCalls.Record(nameof(SubmitFactoryEndpoint));
        return Task.FromResult(TypedResults.Ok(new Echo
        {
            Summary = $"place={request.Place};tally={request.Tally?.Total.ToString(CultureInfo.InvariantCulture) ?? "null"}",
        }));
    }
}

public sealed class SubmitFactoryEndpointConfiguration : SubmitFactoryEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => FormEndpoints.Configure(endpoint);
}
/// <summary>A conventionally constructed mapped type whose schema requires <c>id</c> and <c>home</c> (#128).</summary>
public sealed class MemberCard
{
    public static int Constructed;

    public MemberCard() => Interlocked.Increment(ref Constructed);

    public int Id { get; set; }

    public string? Nickname { get; set; }

    public PostalAddress? Home { get; set; }

    public override string ToString() => $"{Id}/{Nickname ?? "null"}/{Home?.City ?? "null"}";
}

public sealed class SubmitMemberEndpoint : SubmitMemberEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Request request, CancellationToken cancellationToken)
    {
        HandlerCalls.Record(nameof(SubmitMemberEndpoint));
        return Task.FromResult(TypedResults.Ok(new Echo { Summary = $"member={request.Member?.ToString() ?? "null"}" }));
    }
}

public sealed class SubmitMemberEndpointConfiguration : SubmitMemberEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => FormEndpoints.Configure(endpoint);
}
/// <summary>
/// A mapped type created by its factory whose schema requires <c>id</c> and has an optional <c>venue</c> (#128): the
/// factory throws for a value the required-field filter would reject, and counts its calls.
/// </summary>
public sealed class VisitCard : IMinimalOpenApiFactory<VisitCard, VisitFactoryInput>
{
    public static int Created;

    private VisitCard(int id, VenueCard? venue) => (Id, Venue) = (id, venue);

    public int Id { get; }

    public VenueCard? Venue { get; }

    public static VisitCard Create(VisitFactoryInput input)
    {
        Interlocked.Increment(ref Created);
        if (input.Id <= 0)
            throw new InvalidOperationException("The factory was called with an invalid id.");
        return new VisitCard(input.Id, input.Venue);
    }

    public override string ToString() => $"{Id}/{Venue?.Street ?? "null"}/{Venue?.Zip?.ToString(CultureInfo.InvariantCulture) ?? "null"}";
}

/// <summary>A conventionally constructed mapped type whose schema requires <c>street</c>.</summary>
public sealed class VenueCard
{
    public string? Street { get; set; }

    public int? Zip { get; set; }
}

public sealed class SubmitVisitEndpoint : SubmitVisitEndpointBase
{
    public override Task<Ok<Echo>> HandleAsync(Request request, CancellationToken cancellationToken)
    {
        HandlerCalls.Record(nameof(SubmitVisitEndpoint));
        return Task.FromResult(TypedResults.Ok(new Echo { Summary = $"visit={request.Visit}" }));
    }
}

public sealed class SubmitVisitEndpointConfiguration : SubmitVisitEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => FormEndpoints.Configure(endpoint);
}