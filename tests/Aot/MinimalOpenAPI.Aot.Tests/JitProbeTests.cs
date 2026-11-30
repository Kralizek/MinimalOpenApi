using Microsoft.AspNetCore.Builder;

using NUnit.Framework;

namespace AotProbe.Tests;

/// <summary>Every check of the Native AOT probe must pass on JIT, in both phases of the self-test.</summary>
[TestFixture]
public sealed class JitProbeTests
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    private static IEnumerable<ProbeChecks.Check> Checks => ProbeChecks.All;

    [OneTimeSetUp]
    public async Task StartAsync() => (_app, _client) = await ProbeApp.StartAsync();

    [OneTimeTearDown]
    public async Task StopAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [TestCaseSource(nameof(Checks))]
    public Task Combined(ProbeChecks.Check check) => check.Run(_client);

    [TestCaseSource(nameof(Checks))]
    public async Task Isolated(ProbeChecks.Check check)
    {
        var area = ProbeApp.Areas.Single(area => area.Name == check.Area);
        var (app, client) = await ProbeApp.StartAsync(area);
        await using (app)
        using (client)
        {
            await check.Run(client);
        }
    }
}