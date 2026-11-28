using System.Collections.Concurrent;

using Microsoft.AspNetCore.Http.HttpResults;

using MinimalOpenAPI.Samples.TypeReuse.Domain;
using MinimalOpenAPI.Samples.TypeReuse.Openapi.Contracts;
using MinimalOpenAPI.Samples.TypeReuse.Openapi.Endpoints;

namespace MinimalOpenAPI.Samples.TypeReuse;

/// <summary>In-memory characters, seeded with one per game context.</summary>
public sealed class CharacterStore
{
    private readonly ConcurrentDictionary<int, Character> _characters = new();
    private int _nextId;

    public CharacterStore()
    {
        Add(GameContext.Retail, "Ayla", Realm.Europe, new PostalAddress("1 Harbour Road", "Northport"));
        Add(GameContext.Classic, "Borin", Realm.Americas, new PostalAddress("2 Mill Lane", "Eastfield"));
    }

    public IEnumerable<Character> All => _characters.Values.OrderBy(c => c.Id);

    public Character Add(GameContext gameContext, string name, Realm region, PostalAddress home)
    {
        var character = new Character
        {
            Id = Interlocked.Increment(ref _nextId),
            GameContext = gameContext,
            Name = name,
            Region = region,
            Home = home,
        };
        _characters[character.Id] = character;
        return character;
    }
}

/// <summary>The handler receives the existing domain type: <c>gameContext</c> was parsed by ASP.NET Core.</summary>
public sealed class ListCharactersHandler(CharacterStore store) : ListCharactersEndpointBase
{
    public override Task<Ok<Character[]>> HandleAsync(GameContext gameContext, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(store.All.Where(c => c.GameContext == gameContext).ToArray()));
}

public sealed class CreateCharacterHandler(CharacterStore store) : CreateCharacterEndpointBase
{
    public override Task<Created<Character>> HandleAsync(GameContext gameContext, NewCharacter request, CancellationToken cancellationToken)
    {
        var character = store.Add(gameContext, request.Name, request.Region, request.Home);
        return Task.FromResult(TypedResults.Created($"/games/{gameContext}/characters", character));
    }
}