using MinimalOpenAPI.Samples.BasicTodo;
using MinimalOpenAPI.Samples.BasicTodo.Openapi.Contracts;
using MinimalOpenAPI.Samples.BasicTodo.Openapi.Endpoints;

namespace MinimalOpenAPI.ConsumerTests.Handlers;

/// <summary>
/// The BasicTodo handlers, tested like ordinary services: the dependency is supplied directly, the inline
/// JSON request type is constructed with an object initializer and the typed results are inspected with
/// pattern matching. No HTTP host is involved.
/// </summary>
[TestFixture]
public sealed class BasicTodoHandlerTests
{
    private InMemoryTodoStore _store = null!;

    [SetUp]
    public void SetUp() => _store = new InMemoryTodoStore();

    [Test]
    public async Task CreateTodo_ReturnsCreatedWithTheStoredTodo()
    {
        var handler = new CreateTodoHandler(_store);

        Created<Todo> result = await handler.HandleAsync(
            new CreateTodoEndpointBase.Request { Title = "Write tests", Description = null },
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value, Is.Not.Null);
            Assert.That(result.Value!.Title, Is.EqualTo("Write tests"));
            Assert.That(result.Value.IsComplete, Is.False);
            Assert.That(result.Location, Is.EqualTo($"/todos/{result.Value.Id}"));
            Assert.That(_store.Get(result.Value.Id), Is.EqualTo(result.Value));
        });
    }

    [Test]
    public async Task GetTodo_ReturnsOkForAKnownTodo()
    {
        var todo = _store.Add("Known", "with a description");

        var result = await new GetTodoHandler(_store).HandleAsync(todo.Id, CancellationToken.None);

        Assert.That(result.Result, Is.TypeOf<Ok<Todo>>());
        Assert.That(((Ok<Todo>)result.Result).Value, Is.EqualTo(todo));
    }

    [Test]
    public async Task GetTodo_ReturnsNotFoundForAnUnknownTodo()
    {
        var result = await new GetTodoHandler(_store).HandleAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.That(result.Result, Is.TypeOf<NotFound>());
    }

    [Test]
    public async Task DeleteTodo_ReturnsNoContentOnceAndNotFoundAfterwards()
    {
        var todo = _store.Add("Delete me", null);
        var handler = new DeleteTodoHandler(_store);

        var first = await handler.HandleAsync(todo.Id, CancellationToken.None);
        var second = await handler.HandleAsync(todo.Id, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(first.Result, Is.TypeOf<NoContent>());
            Assert.That(second.Result, Is.TypeOf<NotFound>());
        });
    }

    [Test]
    public async Task ListTodos_ReturnsEveryTodo()
    {
        _store.Add("One", null);
        _store.Add("Two", null);

        var result = await new ListTodosHandler(_store).HandleAsync(CancellationToken.None);

        Assert.That(result.Value!.Select(todo => todo.Title), Is.EquivalentTo(new[] { "One", "Two" }));
    }
}