using MinimalOpenAPI.Samples.TypeReuse;
using MinimalOpenAPI.Samples.TypeReuse.Domain;
using MinimalOpenAPI.Samples.TypeReuse.Openapi.Contracts;

namespace MinimalOpenAPI.ConsumerTests.Handlers;

/// <summary>
/// Components mapped to existing CLR types with <c>&lt;MinimalOpenApiType&gt;</c> appear in handler signatures
/// and generated contracts as the consumer's own types.
/// </summary>
[TestFixture]
public sealed class TypeReuseHandlerTests
{
    [Test]
    public async Task CreateCharacter_UsesTheMappedDomainTypes()
    {
        var store = new CharacterStore();
        var request = new NewCharacter
        {
            Name = "Cyra",
            Region = Realm.Americas,
            Home = new PostalAddress("3 Hill Street", "Westbury"),
        };

        var result = await new CreateCharacterHandler(store).HandleAsync(GameContext.Classic, request, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value!.GameContext, Is.SameAs(GameContext.Classic));
            Assert.That(result.Value.Region, Is.EqualTo(Realm.Americas));
            Assert.That(result.Value.Home, Is.EqualTo(new PostalAddress("3 Hill Street", "Westbury")));
            Assert.That(result.Location, Is.EqualTo("/games/classic/characters"));
        });
    }

    [Test]
    public async Task ListCharacters_FiltersByTheMappedRouteValue()
    {
        var result = await new ListCharactersHandler(new CharacterStore()).HandleAsync(GameContext.Retail, CancellationToken.None);

        Assert.That(result.Value!.Select(character => character.Name), Is.EqualTo(new[] { "Ayla" }));
    }
}