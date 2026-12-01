using System.Text;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using MinimalOpenAPI.Samples.ResponseResults;
using MinimalOpenAPI.Samples.ResponseResults.Openapi.Contracts;
using MinimalOpenAPI.Samples.ResponseResults.Openapi.Endpoints;

namespace MinimalOpenAPI.ConsumerTests.Handlers;

/// <summary>
/// Several typed results per handler, and the generated problem and file result wrappers: a test constructs
/// them and inspects them through their public properties and the ASP.NET Core result interfaces.
/// </summary>
[TestFixture]
public sealed class ResponseResultsHandlerTests
{
    private InMemoryOrderStore _store = null!;

    [SetUp]
    public void SetUp() => _store = new InMemoryOrderStore();

    [Test]
    public async Task CreateOrder_ReturnsCreated()
    {
        var result = await new CreateOrderHandler(_store).HandleAsync(NewOrder("ref-1", 10), CancellationToken.None);

        Assert.That(result.Result, Is.TypeOf<Created<Order>>());
        var created = (Created<Order>)result.Result;
        Assert.That(created.Value!.ExternalReference, Is.EqualTo("ref-1"));
    }

    [Test]
    public async Task CreateOrder_ReturnsConflictForADuplicateReference()
    {
        var handler = new CreateOrderHandler(_store);
        await handler.HandleAsync(NewOrder("ref-1", 10), CancellationToken.None);

        var result = await handler.HandleAsync(NewOrder("ref-1", 20), CancellationToken.None);

        Assert.That(result.Result, Is.TypeOf<Conflict<string>>());
        Assert.That(((Conflict<string>)result.Result).Value, Does.Contain("ref-1"));
    }

    [Test]
    public async Task CreateOrder_ReturnsTheSchemaLessBadRequestProblem()
    {
        var result = await new CreateOrderHandler(_store).HandleAsync(NewOrder("ref-1", -1), CancellationToken.None);

        Assert.That(result.Result, Is.TypeOf<CreateOrderEndpointBase.BadRequestProblem>());
        var problem = (CreateOrderEndpointBase.BadRequestProblem)result.Result;
        Assert.Multiple(() =>
        {
            Assert.That(problem.StatusCode, Is.EqualTo(StatusCodes.Status400BadRequest));
            Assert.That(problem.Value.Title, Is.EqualTo("Invalid amount"));
            Assert.That(problem.Value.Status, Is.EqualTo(StatusCodes.Status400BadRequest), "The wrapper fills in the status.");
        });
    }

    [Test]
    public async Task GetOrder_ReturnsTheSchemaBackedNotFoundProblem()
    {
        var id = Guid.NewGuid();

        var result = await new GetOrderHandler(_store).HandleAsync(id, CancellationToken.None);

        Assert.That(result.Result, Is.TypeOf<GetOrderEndpointBase.NotFoundProblem>());
        var problem = (GetOrderEndpointBase.NotFoundProblem)result.Result;
        Assert.Multiple(() =>
        {
            Assert.That(problem.Value.OrderId, Is.EqualTo(id));
            Assert.That(((IStatusCodeHttpResult)problem).StatusCode, Is.EqualTo(StatusCodes.Status404NotFound));
            Assert.That(((IValueHttpResult<GetOrderEndpointBase.NotFoundResponse>)problem).Value, Is.SameAs(problem.Value));
        });
    }

    [Test]
    public async Task GetOrder_ReturnsOkForAKnownOrder()
    {
        var order = _store.TryAdd("ref-1", "Ada", 10)!;

        var result = await new GetOrderHandler(_store).HandleAsync(order.Id, CancellationToken.None);

        Assert.That(result.Result, Is.TypeOf<Ok<Order>>());
        Assert.That(((Ok<Order>)result.Result).Value, Is.EqualTo(order));
    }

    [Test]
    public async Task CancelOrder_ReturnsNoContentOrNotFoundProblem()
    {
        var order = _store.TryAdd("ref-1", "Ada", 10)!;
        var handler = new CancelOrderHandler(_store);

        var cancelled = await handler.HandleAsync(order.Id, CancellationToken.None);
        var missing = await handler.HandleAsync(order.Id, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(cancelled.Result, Is.TypeOf<NoContent>());
            Assert.That(missing.Result, Is.TypeOf<CancelOrderEndpointBase.NotFoundProblem>());
            Assert.That(((CancelOrderEndpointBase.NotFoundProblem)missing.Result).Value.Title, Is.EqualTo("Order not found"));
        });
    }

    [Test]
    public async Task GetOrderBadge_ReturnsTheFileResultWrapper()
    {
        var order = _store.TryAdd("ref-1", "Ada", 10)!;

        var result = await new GetOrderBadgeHandler(_store).HandleAsync(order.Id, CancellationToken.None);

        Assert.That(result.Result, Is.TypeOf<GetOrderBadgeEndpointBase.OkFile>());
        var file = (GetOrderBadgeEndpointBase.OkFile)result.Result;
        Assert.Multiple(() =>
        {
            Assert.That(file.StatusCode, Is.EqualTo(StatusCodes.Status200OK));
            Assert.That(file.ContentType, Is.EqualTo("image/svg+xml"));
            Assert.That(Encoding.UTF8.GetString(file.FileContents!), Does.Contain("ref-1"));
        });
    }

    [Test]
    public void ProblemWrappers_CanBeConstructedByTests()
    {
        var problem = new GetOrderBadgeEndpointBase.NotFoundProblem(new ProblemDetails { Title = "Gone" });

        Assert.Multiple(() =>
        {
            Assert.That(problem.Value.Status, Is.EqualTo(StatusCodes.Status404NotFound));
            Assert.That(problem, Is.InstanceOf<IResult>());
        });
    }

    private static CreateOrderEndpointBase.Request NewOrder(string reference, double amount)
        => new() { ExternalReference = reference, CustomerName = "Ada", Amount = amount };
}