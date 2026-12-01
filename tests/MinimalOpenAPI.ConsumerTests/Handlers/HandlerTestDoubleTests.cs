using Inventory;
using Inventory.Api.Stock.Endpoints;
using Inventory.Stock.Contracts;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;

using MinimalOpenAPI.ConsumerTests.ApiBaseline;
using MinimalOpenAPI.Samples.UnionsAndEnums;
using MinimalOpenAPI.Samples.UnionsAndEnums.Openapi.Contracts;
using MinimalOpenAPI.Samples.UnionsAndEnums.Openapi.Endpoints;

using NSubstitute;

namespace MinimalOpenAPI.ConsumerTests.Handlers;

/// <summary>
/// Generated handler bases are public, non-sealed classes with public virtual <c>HandleAsync</c> methods, so
/// application code that depends on a handler can be tested with a hand-written subclass or a mocking
/// library, and endpoint configurations can be exercised without a host.
/// </summary>
[TestFixture]
public sealed class HandlerTestDoubleTests
{
    [Test]
    public async Task HandlerBase_CanBeMocked()
    {
        var handler = Substitute.For<GetStockEndpointBase>();
        var sku = Sku.Parse("abc", null);
        handler.HandleAsync(sku, Arg.Any<CancellationToken>())
            .Returns(TypedResults.Ok(new StockLevel { Sku = sku, Quantity = 12 }));

        var report = await new StockReport(handler).DescribeAsync(sku);

        Assert.That(report, Is.EqualTo("abc: 12"));
        await handler.Received(1).HandleAsync(sku, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task HandlerBase_CanBeSubclassedByATest()
    {
        var report = await new StockReport(new NotStockedHandler()).DescribeAsync(Sku.Parse("abc", null));

        Assert.That(report, Is.EqualTo("abc: not stocked"));
    }

    [Test]
    public async Task HandlerWithAMockedDependency_CanItselfBeReplacedByASubclass()
    {
        var pets = Substitute.For<IPetRepository>();
        ListPetsEndpointBase handler = new EmptyShelterHandler(new ListPetsHandler(pets));

        var result = await handler.HandleAsync(Region.NorthEast, new ListPetsEndpointBase.Parameters(), CancellationToken.None);

        Assert.That(result.Value, Is.Empty);
        pets.Received(1).List(Region.NorthEast);
    }

    [Test]
    public void HandlerBase_WithoutAnOverride_ThrowsNotImplementedException()
    {
        var handler = new GetStockEndpointBase();

        Assert.That(
            () => handler.HandleAsync(Sku.Parse("abc", null), CancellationToken.None),
            Throws.TypeOf<NotImplementedException>().With.Message.Contains("getStock"));
    }

    [Test]
    public void EveryGeneratedHandlerAndConfigurationBase_CanBeMocked()
    {
        var bases = HandlerFacingApi.GetHandlerFacingTypes(SampleAssemblies.All)
            .Where(type => type.Name.EndsWith("EndpointBase", StringComparison.Ordinal)
                || type.Name.EndsWith("EndpointConfigurationBase", StringComparison.Ordinal))
            .ToArray();

        Assert.That(bases, Is.Not.Empty);
        Assert.Multiple(() =>
        {
            foreach (var type in bases)
                Assert.That(() => Substitute.For([type], []), Throws.Nothing, type.FullName);
        });
    }

    [Test]
    public void EndpointConfiguration_AppliesItsConventionsWithoutAHost()
    {
        var conventions = new RecordingConventionBuilder();

        new UploadPhotoEndpointConfiguration().Configure(new RouteHandlerBuilder([conventions]));

        var endpoint = new RouteEndpointBuilder(_ => Task.CompletedTask, RoutePatternFactory.Parse("/pets/{id}/photos"), order: 0);
        conventions.Apply(endpoint);
        Assert.That(endpoint.Metadata.OfType<IAntiforgeryMetadata>().Single().RequiresValidation, Is.False);
    }

    /// <summary>Application code that depends on a generated handler base.</summary>
    private sealed class StockReport(GetStockEndpointBase handler)
    {
        public async Task<string> DescribeAsync(Sku sku)
        {
            var result = await handler.HandleAsync(sku, CancellationToken.None);
            return result.Result switch
            {
                Ok<StockLevel> { Value: { } level } => $"{level.Sku}: {level.Quantity}",
                NotFound => $"{sku}: not stocked",
                _ => throw new InvalidOperationException(),
            };
        }
    }

    private sealed class NotStockedHandler : GetStockEndpointBase
    {
        public override Task<Results<Ok<StockLevel>, NotFound>> HandleAsync(Sku sku, CancellationToken cancellationToken)
            => Task.FromResult<Results<Ok<StockLevel>, NotFound>>(TypedResults.NotFound());
    }

    private sealed class EmptyShelterHandler(ListPetsEndpointBase inner) : ListPetsEndpointBase
    {
        public override Task<Ok<Pet[]>> HandleAsync(Region region, Parameters parameters, CancellationToken cancellationToken)
            => inner.HandleAsync(region, parameters, cancellationToken);
    }

    private sealed class RecordingConventionBuilder : IEndpointConventionBuilder
    {
        private readonly List<Action<EndpointBuilder>> _conventions = [];
        private readonly List<Action<EndpointBuilder>> _finallyConventions = [];

        public void Add(Action<EndpointBuilder> convention) => _conventions.Add(convention);

        public void Finally(Action<EndpointBuilder> finallyConvention) => _finallyConventions.Add(finallyConvention);

        public void Apply(EndpointBuilder endpoint)
        {
            _conventions.ForEach(convention => convention(endpoint));
            _finallyConventions.ForEach(convention => convention(endpoint));
        }
    }
}