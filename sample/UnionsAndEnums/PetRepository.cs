using System.Collections.Concurrent;

using MinimalOpenAPI.Samples.UnionsAndEnums.Openapi.Contracts;

namespace MinimalOpenAPI.Samples.UnionsAndEnums;

/// <summary>
/// The pets of the shelters. Handlers depend on this interface, so unit tests can supply a fake or a mock.
/// </summary>
public interface IPetRepository
{
    IReadOnlyList<PetRecord> List(Region region);

    PetRecord? Find(int id);

    PetRecord Add(Region region, Pet pet);

    void Update(PetRecord pet);
}

/// <summary>In-memory <see cref="IPetRepository"/> used when the sample runs.</summary>
public sealed class InMemoryPetRepository : IPetRepository
{
    private readonly ConcurrentDictionary<int, (Region Region, PetRecord Pet)> _pets = new();
    private int _nextId;

    public IReadOnlyList<PetRecord> List(Region region)
        => _pets.Values.Where(entry => entry.Region == region).Select(entry => entry.Pet).OrderBy(pet => pet.Id).ToList();

    public PetRecord? Find(int id) => _pets.TryGetValue(id, out var entry) ? entry.Pet : null;

    public PetRecord Add(Region region, Pet pet)
    {
        var record = new PetRecord { Id = Interlocked.Increment(ref _nextId), Status = PetStatus.Available, Pet = pet };
        _pets[record.Id] = (region, record);
        return record;
    }

    public void Update(PetRecord pet)
        => _pets.AddOrUpdate(pet.Id, _ => throw new KeyNotFoundException(), (_, entry) => (entry.Region, pet));
}