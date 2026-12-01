using MinimalOpenAPI.Samples.SchemaShapes;
using MinimalOpenAPI.Samples.SchemaShapes.Openapi.Contracts;

namespace MinimalOpenAPI.ConsumerTests.Handlers;

/// <summary>
/// Shared (component) JSON request types, generated enums, nested inline objects, dictionaries and
/// request/response variants, constructed directly in a test.
/// </summary>
[TestFixture]
public sealed class SchemaShapesHandlerTests
{
    [Test]
    public async Task CreateAccount_MapsTheRequestVariantToTheResponseVariant()
    {
        var request = new AccountRequest
        {
            Email = "ada@example.com",
            Password = "secret",
            Role = AccountRole.Admin,
            ProfileUrl = "https://example.com/ada",
        };

        var result = await new CreateAccountHandler().HandleAsync(request, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value!.Email, Is.EqualTo("ada@example.com"));
            Assert.That(result.Value.Role, Is.EqualTo(AccountRole.Admin));
            Assert.That(result.Value.ProfileUrl, Is.EqualTo("https://example.com/ada"));
            Assert.That(result.Location, Is.EqualTo($"/accounts/{result.Value.Id}"));
        });
    }

    [Test]
    public async Task CreateProduct_AcceptsEnumsNestedObjectsAndDictionaries()
    {
        var product = new Product
        {
            Name = "Lamp",
            Status = ProductStatus.Discontinued,
            AvailableFrom = new DateOnly(2026, 1, 1),
            Dimensions = new ProductDimensions { Width = 10, Height = 20 },
            Tags = new() { ["room"] = "office" },
            Attributes = new() { ["power"] = new ProductAttributesValue { Value = "40", Unit = "W" } },
        };

        var result = await new CreateProductHandler().HandleAsync(product, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value, Is.SameAs(product));
            Assert.That(result.Value!.Status, Is.EqualTo(ProductStatus.Discontinued));
            Assert.That(result.Value.Attributes!["power"].Unit, Is.EqualTo("W"));
        });
    }

    [Test]
    public async Task GetCatalog_ReturnsTheFlattenedAllOfRecord()
    {
        var id = Guid.NewGuid();

        var result = await new GetCatalogHandler().HandleAsync(id, CancellationToken.None);

        Assert.That(result.Result, Is.TypeOf<Ok<CatalogDetail>>());
        var catalog = ((Ok<CatalogDetail>)result.Result).Value!;
        Assert.Multiple(() =>
        {
            Assert.That(catalog.Id, Is.EqualTo(id));
            Assert.That(catalog.ProductCount, Is.EqualTo(42));
        });
    }
}