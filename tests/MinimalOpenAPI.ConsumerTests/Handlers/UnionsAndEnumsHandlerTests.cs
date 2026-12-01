using Microsoft.AspNetCore.Http;

using MinimalOpenAPI.Samples.UnionsAndEnums;
using MinimalOpenAPI.Samples.UnionsAndEnums.Openapi.Contracts;
using MinimalOpenAPI.Samples.UnionsAndEnums.Openapi.Endpoints;

using NSubstitute;

namespace MinimalOpenAPI.ConsumerTests.Handlers;

/// <summary>
/// Native schema unions and generated enums from a separate assembly, on net10.0 (where the union marker
/// types are supplied by MinimalOpenAPI) and net11.0. Unions are constructed by conversion from a case and
/// inspected with pattern matching; enum inputs are passed as enum values, not as binding adapters. The
/// handlers' dependency is mocked with NSubstitute.
/// </summary>
[TestFixture]
public sealed class UnionsAndEnumsHandlerTests
{
    private IPetRepository _pets = null!;

    [SetUp]
    public void SetUp() => _pets = Substitute.For<IPetRepository>();

    [Test]
    public void Union_IsConstructedFromACaseAndInspectedWithPatternMatching()
    {
        Pet dog = new Dog { Name = "Rex", Breed = "Husky" };
        Pet cat = new Cat { Name = "Mog", Lives = 9 };

        Assert.Multiple(() =>
        {
            Assert.That(Describe(dog), Is.EqualTo("dog Rex (Husky)"));
            Assert.That(Describe(cat), Is.EqualTo("cat Mog (9 lives)"));
            Assert.That(dog.Value, Is.EqualTo(new Dog { Name = "Rex", Breed = "Husky" }));
        });

        static string Describe(Pet pet) => pet switch
        {
            Dog d => $"dog {d.Name} ({d.Breed})",
            Cat c => $"cat {c.Name} ({c.Lives} lives)",
        };
    }

    [Test]
    public async Task ListPets_FiltersByTheEnumQueryArrayAndSortsByTheEnumHeader()
    {
        _pets.List(Region.NorthEast).Returns(
        [
            Record(1, PetStatus.Available, new Dog { Name = "Rex", Breed = "Husky" }),
            Record(2, PetStatus.Adopted, new Cat { Name = "Mog", Lives = 9 }),
            Record(3, PetStatus.OnHold, new Cat { Name = "Ash", Lives = 7 }),
        ]);
        var parameters = new ListPetsEndpointBase.Parameters
        {
            Status = [PetStatus.Available, PetStatus.OnHold],
            XSort = SortOrder.Name,
        };

        var result = await new ListPetsHandler(_pets).HandleAsync(Region.NorthEast, parameters, CancellationToken.None);

        Assert.That(
            result.Value!.Select(pet => pet switch { Dog d => d.Name, Cat c => c.Name }),
            Is.EqualTo(new[] { "Ash", "Rex" }));
    }

    [Test]
    public async Task RegisterPet_AcceptsAUnionRequestBody()
    {
        Pet pet = new Cat { Name = "Mog", Lives = 9 };
        _pets.Add(Region.SouthWest, pet).Returns(Record(7, PetStatus.Available, pet));

        var result = await new RegisterPetHandler(_pets).HandleAsync(Region.SouthWest, pet, CancellationToken.None);

        Assert.That(result.Result, Is.TypeOf<Created<PetRecord>>());
        var created = (Created<PetRecord>)result.Result;
        Assert.Multiple(() =>
        {
            Assert.That(created.Location, Is.EqualTo("/pets/7"));
            Assert.That(created.Value!.Pet.Value, Is.TypeOf<Cat>());
        });
        _pets.Received(1).Add(Region.SouthWest, pet);
    }

    [Test]
    public async Task RegisterPet_ReturnsTheBadRequestProblemForANamelessPet()
    {
        var result = await new RegisterPetHandler(_pets).HandleAsync(
            Region.SouthWest,
            new Dog { Name = " ", Breed = "Husky" },
            CancellationToken.None);

        Assert.That(result.Result, Is.TypeOf<RegisterPetEndpointBase.BadRequestProblem>());
        Assert.That(((RegisterPetEndpointBase.BadRequestProblem)result.Result).Value.Status, Is.EqualTo(StatusCodes.Status400BadRequest));
        _pets.DidNotReceiveWithAnyArgs().Add(default, default);
    }

    [Test]
    public async Task AdoptPet_ReturnsTheObjectCaseOfTheResponseUnion()
    {
        var pet = Record(5, PetStatus.Available, new Dog { Name = "Rex", Breed = "Husky" });
        _pets.Find(5).Returns(pet);

        var result = await new AdoptPetHandler(_pets).HandleAsync(5, new AdoptPetEndpointBase.Request { Adopter = "Ada" }, CancellationToken.None);

        Assert.That(result.Result, Is.TypeOf<Ok<AdoptionOutcome>>());
        var outcome = ((Ok<AdoptionOutcome>)result.Result).Value;
        Assert.That(outcome is Adoption { PetId: 5, Adopter: "Ada" }, Is.True);
        _pets.Received(1).Update(pet with { Status = PetStatus.Adopted });
    }

    [Test]
    public async Task AdoptPet_ReturnsTheEnumCaseOfTheResponseUnion()
    {
        _pets.Find(5).Returns(Record(5, PetStatus.OnHold, new Dog { Name = "Rex", Breed = "Husky" }));

        var result = await new AdoptPetHandler(_pets).HandleAsync(5, new AdoptPetEndpointBase.Request { Adopter = "Ada" }, CancellationToken.None);

        var outcome = ((Ok<AdoptionOutcome>)result.Result).Value;
        Assert.That(outcome switch
        {
            PetStatus status => status.ToString(),
            Adoption adoption => adoption.Adopter,
        }, Is.EqualTo(nameof(PetStatus.OnHold)));
        _pets.DidNotReceiveWithAnyArgs().Update(default!);
    }

    [Test]
    public async Task AdoptPet_ReturnsTheSchemaBackedNotFoundProblem()
    {
        _pets.Find(5).Returns((PetRecord?)null);

        var result = await new AdoptPetHandler(_pets).HandleAsync(5, new AdoptPetEndpointBase.Request { Adopter = "Ada" }, CancellationToken.None);

        Assert.That(result.Result, Is.TypeOf<AdoptPetEndpointBase.NotFoundProblem>());
        Assert.That(((AdoptPetEndpointBase.NotFoundProblem)result.Result).Value.PetId, Is.EqualTo(5));
    }

    [Test]
    public async Task UploadPhoto_ReadsTheFileTheEnumFieldAndTheNestedRecord()
    {
        var request = new UploadPhotoEndpointBase.Request
        {
            Photo = TestFiles.Create("photo", "rex.jpg", "jpeg bytes", "image/jpeg"),
            Status = PetStatus.OnHold,
            Caption = "Rex at the park",
            Details = new UploadPhotoEndpointBase.RequestDetails { TakenBy = "Ada", Sort = SortOrder.Newest },
        };

        var result = await new UploadPhotoHandler().HandleAsync(5, request, CancellationToken.None);

        Assert.That(result.Value, Is.EqualTo(new UploadPhotoEndpointBase.OkResponse
        {
            FileName = "rex.jpg",
            Length = "jpeg bytes".Length,
            Status = PetStatus.OnHold,
            Caption = "Rex at the park",
            TakenBy = "Ada",
        }));
    }

    private static PetRecord Record(int id, PetStatus status, Pet pet) => new() { Id = id, Status = status, Pet = pet };
}