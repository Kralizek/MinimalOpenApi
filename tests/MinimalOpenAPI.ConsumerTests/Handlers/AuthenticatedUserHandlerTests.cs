using System.Security.Claims;

using Microsoft.AspNetCore.Http;

using MinimalOpenAPI.Samples.AuthenticatedUser;
using MinimalOpenAPI.Samples.AuthenticatedUser.Openapi.Contracts;
using MinimalOpenAPI.Samples.AuthenticatedUser.Openapi.Endpoints;

namespace MinimalOpenAPI.ConsumerTests.Handlers;

/// <summary>
/// Handlers that need the authenticated caller receive it through constructor-injected services
/// (<see cref="IHttpContextAccessor"/> or an application-owned abstraction). Tests supply the principal with a
/// <see cref="DefaultHttpContext"/> or replace the abstraction with a fake; no host or authentication handler runs.
/// </summary>
[TestFixture]
public sealed class AuthenticatedUserHandlerTests
{
    private static IHttpContextAccessor AccessorFor(string userId) => new HttpContextAccessor
    {
        HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId), new Claim(ClaimTypes.Name, userId)],
                authenticationType: "Test")),
        },
    };

    private sealed class FakeCurrentUser(string id) : ICurrentUser
    {
        public string Id => id;
    }

    [Test]
    public async Task GetMe_ReadsThePrincipalFromTheHttpContextAccessor()
    {
        Ok<UserInfo> result = await new GetMeHandler(AccessorFor("ada")).HandleAsync(CancellationToken.None);

        Assert.That(result.Value!.Name, Is.EqualTo("ada"));
    }

    [Test]
    public void GetMe_OutsideAnHttpRequest_Throws()
    {
        var handler = new GetMeHandler(new HttpContextAccessor());

        Assert.ThrowsAsync<InvalidOperationException>(() => handler.HandleAsync(CancellationToken.None));
    }

    [Test]
    public async Task CreateNote_IsOwnedByTheCurrentUser()
    {
        var store = new NoteStore();

        Created<Note> result = await new CreateNoteHandler(store, new FakeCurrentUser("ada"))
            .HandleAsync(new CreateNoteEndpointBase.Request { Text = "Buy milk" }, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value!.Owner, Is.EqualTo("ada"));
            Assert.That(store.ListByOwner("ada"), Is.EqualTo(new[] { result.Value }));
        });
    }

    [Test]
    public async Task ListMyNotes_ReturnsOnlyTheCurrentUsersNotes()
    {
        var store = new NoteStore();
        var mine = store.Add("ada", "mine");
        store.Add("grace", "not mine");

        Ok<Note[]> result = await new ListMyNotesHandler(store, new HttpContextCurrentUser(AccessorFor("ada")))
            .HandleAsync(CancellationToken.None);

        Assert.That(result.Value, Is.EqualTo(new[] { mine }));
    }

    [Test]
    public void HttpContextCurrentUser_WithAnAnonymousCaller_Throws()
    {
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };

        Assert.Throws<InvalidOperationException>(() => _ = new HttpContextCurrentUser(accessor).Id);
    }
}