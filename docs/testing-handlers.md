# Unit-testing handlers

A generated handler is an ordinary C# class: test it like any other service. Construct it with its
dependencies, build the request and parameter records it receives, call `HandleAsync` and inspect the typed
result. No HTTP host, `WebApplicationFactory` or OpenAPI document is needed in the test project.

## Test project setup

Reference the project that contains the handlers as an ordinary project reference. The test project declares
no `<OpenApi>` item and does not run the generator; the generated contracts and handler bases come from the
referenced assembly.

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>

  <ItemGroup>
    <!-- Results, IFormFile and ProblemDetails come from ASP.NET Core. -->
    <FrameworkReference Include="Microsoft.AspNetCore.App" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="../Shelter.Api/Shelter.Api.csproj" />
  </ItemGroup>
</Project>
```

When the document is [split into a `Contracts` and an `Endpoints` library](class-libraries.md#splitting-contracts-and-endpoints),
reference the project with the handlers; the libraries arrive transitively. Every type a handler receives or
returns is public, so the test needs no `InternalsVisibleTo`.

## A representative test

For this operation:

```yaml
/pets/{id}/adoption:
  post:
    operationId: adoptPet
    parameters:
      - { name: id, in: path, required: true, schema: { type: integer, format: int32 } }
    requestBody:
      required: true
      content:
        application/json:
          schema:
            type: object
            required: [adopter]
            properties:
              adopter: { type: string }
    responses:
      "200":
        description: The adoption, or the pet's status when it cannot be adopted.
        content:
          application/json:
            schema: { $ref: '#/components/schemas/AdoptionOutcome' }   # oneOf: PetStatus | Adoption
      "404":
        description: Unknown pet.
        content:
          application/problem+json:
            schema:
              type: object
              required: [petId]
              properties:
                petId: { type: integer, format: int32 }
```

the handler implements
`Task<Results<Ok<AdoptionOutcome>, AdoptPetEndpointBase.NotFoundProblem>> HandleAsync(int id, AdoptPetEndpointBase.Request request, CancellationToken cancellationToken)`.
A test supplies the dependency (here the application's in-memory repository; a fake or a mocking library
works too), calls the handler and inspects the result:

```csharp
[Test]
public async Task AvailablePet_IsAdopted()
{
    var pets = new InMemoryPetRepository();
    var rex = pets.Add(Region.NorthEast, new Dog { Name = "Rex", Breed = "Husky" });
    var handler = new AdoptPetHandler(pets);

    var result = await handler.HandleAsync(
        rex.Id,
        new AdoptPetEndpointBase.Request { Adopter = "Ada" },
        CancellationToken.None);

    // Results<...>.Result is the result the handler returned.
    var ok = (Ok<AdoptionOutcome>)result.Result;
    // AdoptionOutcome is a native union: inspect it with pattern matching.
    Assert.That(ok.Value is Adoption { Adopter: "Ada" });
    Assert.That(pets.Find(rex.Id)!.Status, Is.EqualTo(PetStatus.Adopted));
}

[Test]
public async Task UnknownPet_IsNotFound()
{
    var result = await new AdoptPetHandler(new InMemoryPetRepository())
        .HandleAsync(5, new AdoptPetEndpointBase.Request { Adopter = "Ada" }, CancellationToken.None);

    var problem = (AdoptPetEndpointBase.NotFoundProblem)result.Result;
    Assert.That(problem.Value.PetId, Is.EqualTo(5));
    Assert.That(problem.StatusCode, Is.EqualTo(StatusCodes.Status404NotFound));
}
```

## Building inputs

- **Path parameters** are plain handler arguments of their C# type, including generated enums and types mapped
  with `<MinimalOpenApiType>`.
- **Query, header and cookie parameters** are grouped in the nested `Parameters` record. Create it with an
  object initializer; properties you omit keep the contract's defaults (`default: 20` is `20`).
- **JSON bodies** are the generated records: the nested `Request` record for an inline schema, the component
  record (or its `*Request` variant) for a shared schema, or a native union.
- **Unions** convert implicitly from each case: `Pet pet = new Dog { ... };`.
- **Generated enums** are ordinary C# enums: pass `PetStatus.OnHold`. The authored wire values (`on-hold`) only
  matter over HTTP.
- **Multipart bodies** are nested `Request` records whose file fields are `IFormFile`. Use ASP.NET Core's
  `FormFile`:

  ```csharp
  var bytes = "jpeg bytes"u8.ToArray();
  IFormFile photo = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "photo", "rex.jpg")
  {
      Headers = new HeaderDictionary(),
      ContentType = "image/jpeg",
  };
  ```

## Inspecting results

- A union is inspected through its own type: pattern-match on the cases (`pet switch { Dog d => ..., Cat c => ... }`,
  `outcome is Adoption { Adopter: "Ada" }`) or read `Value`. Don't cast to `IUnion`: on `net10.0` generated
  unions implement only an internal copy of it (see [Schema unions](unions.md)), so a test
  written against `IUnion` would compile on `net11.0` only.
- A single result type is returned directly (`Ok<Pet[]>`, `Created<PetRecord>`): read `Value`, `Location`
  or `StatusCode`.
- Several result types come back as `Results<...>`; its `Result` property holds the returned result. Use
  `Is.TypeOf<T>()`, a cast or a `switch` on it.
- Problem wrappers (`BadRequestProblem`, `NotFoundProblem`) expose `Value` (the `ProblemDetails` or the
  typed payload) and `StatusCode`; file wrappers (`OkFile`) expose `ContentType`, `FileContents` and
  `FileStream`. All of them are public and can also be constructed by tests.

## Handlers that use the authenticated user

MinimalOpenAPI does not pass the caller's identity to handlers. A handler that needs it injects
`IHttpContextAccessor` (registered with `builder.Services.AddHttpContextAccessor()`) or an application-owned service
built on it, and reads `HttpContext.User` while `HandleAsync` runs. Handlers are scoped, so the accessor returns the
context of the request being executed; don't read it in the constructor. Take the identity only from the authenticated
principal, never from an operation parameter or body field, and enforce access with ASP.NET Core authentication and
authorization (for example `app.MapMinimalOpenApiEndpoints().RequireAuthorization()`), not in the handler.

In a test, supply the principal through a `DefaultHttpContext`:

```csharp
var accessor = new HttpContextAccessor
{
    HttpContext = new DefaultHttpContext
    {
        User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "ada")], authenticationType: "Test")),
    },
};

Ok<UserInfo> result = await new GetMeHandler(accessor).HandleAsync(CancellationToken.None);
Assert.That(result.Value!.Name, Is.EqualTo("ada"));
```

An application-owned abstraction (`ICurrentUser`) keeps HTTP types out of the handler and is replaced by a fake in
tests. `new HttpContextAccessor()` without a context reproduces a call outside a request (`HttpContext` is `null`), and
`new DefaultHttpContext()` an anonymous caller (`User.Identity.IsAuthenticated` is `false`). See the
[`AuthenticatedUser`](../sample/AuthenticatedUser) sample.

## Test doubles for handlers

Generated handler bases are public, non-sealed classes whose `HandleAsync` is `public virtual`. Code that
depends on a handler base can be tested with a subclass or a mock:

```csharp
var handler = Substitute.For<GetStockEndpointBase>();
handler.HandleAsync(sku, Arg.Any<CancellationToken>())
    .Returns(TypedResults.Ok(new StockLevel { Sku = sku, Quantity = 12 }));
```

A base whose `HandleAsync` is not overridden throws `NotImplementedException`.

Endpoint configurations can be exercised without a host by passing a `RouteHandlerBuilder` built over your
own `IEndpointConventionBuilder` and applying the recorded conventions to a `RouteEndpointBuilder`.

## What handler tests must not need

Handler tests use only handler-facing types: handler and configuration bases, their nested records and result
wrappers, contracts, enums and unions. They must not need the generated infrastructure, even where it is
public for framework reasons:

- enum codecs (`MinimalOpenApiEnumCodecs`), union classifiers (`*JsonClassifier`), entry points and
  registration classes;
- the `MinimalOpenAPI.Enums` binding adapters (`EnumParameter<TEnum, TCodec>`) and the hidden binding
  models (public but `[EditorBrowsable(Never)]`) used for enum inputs and multipart bodies. They exist between ASP.NET Core binding and the handler; handlers always
  receive the enum values and the `Parameters`/`Request` records.

A handler-facing type that a test cannot construct or inspect through its public API is a MinimalOpenAPI
defect: please [report it](https://github.com/Kralizek/MinimalOpenApi/issues) rather than working around it
with reflection.

Over HTTP, binding, validation, JSON wire formats and endpoint metadata are covered by integration tests
(for example with `WebApplicationFactory`); direct handler tests complement them.

The [`UnionsAndEnums`](../sample/UnionsAndEnums) sample and the repository's
`tests/MinimalOpenAPI.ConsumerTests` project show these patterns for every kind of generated input and result.
