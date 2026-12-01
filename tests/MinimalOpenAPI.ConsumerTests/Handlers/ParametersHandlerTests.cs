using MinimalOpenAPI.Samples.Parameters;
using MinimalOpenAPI.Samples.Parameters.Openapi.Endpoints;

namespace MinimalOpenAPI.ConsumerTests.Handlers;

/// <summary>
/// The grouped <c>Parameters</c> record (query, header and cookie parameters) is an ordinary record: a test
/// creates it with an object initializer, and the contract defaults apply to the properties it omits.
/// </summary>
[TestFixture]
public sealed class ParametersHandlerTests
{
    [Test]
    public void Parameters_DefaultsComeFromTheContract()
    {
        var parameters = new ListTenantItemsEndpointBase.Parameters { XRequestId = "request-1" };

        Assert.Multiple(() =>
        {
            Assert.That(parameters.ApiVersion, Is.EqualTo("1.0"));
            Assert.That(parameters.Page, Is.EqualTo(1));
            Assert.That(parameters.PageSize, Is.EqualTo(20));
            Assert.That(parameters.XCorrelationId, Is.Null);
            Assert.That(parameters.SessionId, Is.Null);
        });
    }

    [Test]
    public async Task ListTenantItems_ReadsThePathValueAndTheGroupedParameters()
    {
        var tenantId = Guid.NewGuid();
        var parameters = new ListTenantItemsEndpointBase.Parameters
        {
            XRequestId = "request-1",
            XCorrelationId = "correlation-1",
            Page = 3,
            PageSize = 50,
            SessionId = "session-1",
        };

        var result = await new ListTenantItemsHandler().HandleAsync(tenantId, parameters, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value!.TenantId, Is.EqualTo(tenantId));
            Assert.That(result.Value.Items, Is.EqualTo(new[] { "item-page3", "size50" }));
        });
    }

    [Test]
    public async Task CreateTenantItem_TakesThePathValueParametersAndRequestBody()
    {
        var tenantId = Guid.NewGuid();

        var result = await new CreateTenantItemHandler().HandleAsync(
            tenantId,
            new CreateTenantItemEndpointBase.Parameters { ApiVersion = "2.0" },
            new CreateTenantItemEndpointBase.Request { Name = "Widget" },
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(Guid.TryParse(result.Value, out _), Is.True);
            Assert.That(result.Location, Is.EqualTo($"/tenants/{tenantId}/items/{result.Value}"));
        });
    }
}