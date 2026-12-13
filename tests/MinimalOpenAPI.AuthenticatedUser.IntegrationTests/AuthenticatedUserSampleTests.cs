using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;

using MinimalOpenAPI.Samples.AuthenticatedUser;

using NUnit.Framework;

namespace MinimalOpenAPI.AuthenticatedUser.IntegrationTests;

/// <summary>
/// End-to-end coverage of <c>sample/AuthenticatedUser</c> (#204): the authentication middleware sets the principal,
/// and handlers read it during the request through constructor-injected <c>IHttpContextAccessor</c>-based services.
/// </summary>
[TestFixture]
public sealed class AuthenticatedUserSampleTests
{
    private WebApplicationFactory<Program> _factory = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp() => _factory = new WebApplicationFactory<Program>();

    [OneTimeTearDown]
    public void OneTimeTearDown() => _factory.Dispose();

    private HttpClient ClientFor(string? user)
    {
        var client = _factory.CreateClient();
        if (user is not null)
            client.DefaultRequestHeaders.Add("X-Demo-User", user);
        return client;
    }

    [TestCase("/me")]
    [TestCase("/notes")]
    public async Task AnonymousCallers_AreRejectedBeforeTheHandlerRuns(string path)
    {
        using var client = ClientFor(null);

        using var response = await client.GetAsync(path);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task GetMe_ReturnsTheAuthenticatedPrincipal()
    {
        using var client = ClientFor("ada");

        using var json = JsonDocument.Parse(await client.GetStringAsync("/me"));

        Assert.That(json.RootElement.GetProperty("name").GetString(), Is.EqualTo("ada"));
    }

    [Test]
    public async Task Notes_AreOwnedByAndVisibleToTheirAuthenticatedCallerOnly()
    {
        using var ada = ClientFor("ada-notes");
        using var grace = ClientFor("grace-notes");

        using var created = await ada.PostAsJsonAsync("/notes", new { text = "Buy milk" });
        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        using var note = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.That(note.RootElement.GetProperty("owner").GetString(), Is.EqualTo("ada-notes"));

        using var adaNotes = JsonDocument.Parse(await ada.GetStringAsync("/notes"));
        using var graceNotes = JsonDocument.Parse(await grace.GetStringAsync("/notes"));
        Assert.Multiple(() =>
        {
            Assert.That(adaNotes.RootElement.GetArrayLength(), Is.EqualTo(1));
            Assert.That(graceNotes.RootElement.GetArrayLength(), Is.Zero);
        });
    }

    [Test]
    public async Task ContractValidation_StillRunsForAuthenticatedCallers()
    {
        using var client = ClientFor("ada-validation");

        using var response = await client.PostAsJsonAsync("/notes", new { text = "" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }
}