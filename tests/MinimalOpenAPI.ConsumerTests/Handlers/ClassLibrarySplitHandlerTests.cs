using Inventory;
using Inventory.Api.Stock.Endpoints;
using Inventory.Stock.Contracts;

using MinimalOpenAPI.Samples.ClassLibrary.Host.Inventory;

namespace MinimalOpenAPI.ConsumerTests.Handlers;

/// <summary>
/// A document split into a Contracts library (DTOs, with the <c>Sku</c> schema mapped to an existing type) and
/// an Endpoints library (handler bases), with the handler implemented in the host: a test references the
/// three as ordinary projects and uses the types from each.
/// </summary>
[TestFixture]
public sealed class ClassLibrarySplitHandlerTests
{
    [Test]
    public async Task HostHandler_ReturnsTheContractsLibraryDto()
    {
        GetStockEndpointBase handler = new GetStockHandler();

        var result = await handler.HandleAsync(Sku.Parse("abc", null), CancellationToken.None);

        Assert.That(result.Result, Is.TypeOf<Ok<StockLevel>>());
        Assert.That(((Ok<StockLevel>)result.Result).Value, Is.EqualTo(new StockLevel { Sku = Sku.Parse("abc", null), Quantity = 3 }));
    }

    [Test]
    public async Task HostHandler_ReturnsNotFound()
    {
        var result = await new GetStockHandler().HandleAsync(Sku.Parse("unknown", null), CancellationToken.None);

        Assert.That(result.Result, Is.TypeOf<NotFound>());
    }
}