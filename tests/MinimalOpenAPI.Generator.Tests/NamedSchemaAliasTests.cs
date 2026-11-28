namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// A <c>$ref</c> to a named component that generates no C# type (a scalar, array or pure dictionary
/// schema) maps to the C# type of that component's schema, everywhere a schema is mapped. Previously
/// it mapped to the component name, a type that was never generated, so the output did not compile.
/// </summary>
[TestFixture]
public class NamedSchemaAliasTests
{
    private const string Contract = """
        openapi: "3.0.3"
        info: { title: Aliases, version: "1" }
        paths:
          /contexts/{gameContext}/customers:
            post:
              operationId: createCustomer
              parameters:
                - { name: gameContext, in: path, required: true, schema: { $ref: "#/components/schemas/GameContextId" } }
                - { name: pageSize, in: query, schema: { $ref: "#/components/schemas/PageSize" } }
                - { name: X-Tenant, in: header, required: true, schema: { $ref: "#/components/schemas/TenantId" } }
                - { name: tags, in: query, schema: { $ref: "#/components/schemas/TagList" } }
              requestBody:
                required: true
                content:
                  application/json:
                    schema: { $ref: "#/components/schemas/Customer" }
              responses:
                "200":
                  description: Customers.
                  content:
                    application/json:
                      schema: { $ref: "#/components/schemas/CustomerList" }
          /lookups:
            get:
              operationId: getLookups
              responses:
                "200":
                  description: Lookups.
                  content:
                    application/json:
                      schema: { $ref: "#/components/schemas/AddressBook" }
          /avatars:
            post:
              operationId: uploadAvatar
              requestBody:
                required: true
                content:
                  multipart/form-data:
                    schema:
                      type: object
                      required: [file, context]
                      properties:
                        file: { type: string, format: binary }
                        context: { $ref: "#/components/schemas/GameContextId" }
              responses:
                "204": { description: Uploaded. }
        components:
          schemas:
            GameContextId: { type: string, example: retail }
            ContextAlias: { $ref: "#/components/schemas/GameContextId" }
            TenantId: { type: string, format: uuid }
            PageSize: { type: integer, format: int32, minimum: 1 }
            Nickname: { type: string, nullable: true }
            Tag: { type: string, minLength: 1 }
            TagList: { type: array, items: { $ref: "#/components/schemas/Tag" } }
            Nested: { type: array, items: { $ref: "#/components/schemas/Nested" } }
            Address:
              type: object
              required: [city]
              properties:
                city: { type: string }
            AddressBook:
              type: object
              additionalProperties: { $ref: "#/components/schemas/Address" }
            Customer:
              type: object
              required: [context, tenant, tags, book, nickname]
              properties:
                id: { type: integer, format: int64, readOnly: true }
                context: { $ref: "#/components/schemas/GameContextId" }
                previous: { $ref: "#/components/schemas/ContextAlias" }
                tenant: { $ref: "#/components/schemas/TenantId" }
                tags: { $ref: "#/components/schemas/TagList" }
                book: { $ref: "#/components/schemas/AddressBook" }
                nickname: { $ref: "#/components/schemas/Nickname" }
                nested: { $ref: "#/components/schemas/Nested" }
            CustomerList:
              type: array
              items: { $ref: "#/components/schemas/Customer" }
        """;

    private static (Microsoft.CodeAnalysis.GeneratorDriverRunResult Result, Microsoft.CodeAnalysis.Compilation Output) Run(string readWriteSchemaHandling = "Auto")
        => GeneratorTestHelper.RunGenerator("", [("openapi.yaml", Contract)], rootNamespace: "App", specNameOverride: "Aliases",
            readWriteSchemaHandling: readWriteSchemaHandling);

    [TestCase("Auto")]
    [TestCase("Split")]
    [TestCase("Ignore")]
    public void GeneratedOutput_Compiles(string readWriteSchemaHandling)
    {
        var (_, output) = Run(readWriteSchemaHandling);

        var errors = GeneratorTestHelper.GetCompilationErrors(output);
        Assert.That(errors, Is.Empty, string.Join(Environment.NewLine, errors));
    }

    [Test]
    public void AliasComponents_GenerateNoTypes()
    {
        var (result, _) = Run();
        var dtos = GeneratorTestHelper.GetGeneratedSource(result, "Aliases.Dtos.g.cs");

        Assert.Multiple(() =>
        {
            foreach (var alias in new[] { "GameContextId", "ContextAlias", "TenantId", "PageSize", "Nickname", "Tag", "TagList", "Nested", "AddressBook", "CustomerList" })
                Assert.That(dtos, Does.Not.Match($@"\b(record|enum|class) {alias}\b"), alias);
            Assert.That(dtos, Does.Contain("record Customer"));
            Assert.That(dtos, Does.Contain("record Address"));
        });
    }

    [Test]
    public void PropertyReferences_MapToTheAliasedType()
    {
        var (result, _) = Run();
        var dtos = GeneratorTestHelper.GetGeneratedSource(result, "Aliases.Dtos.g.cs");

        Assert.Multiple(() =>
        {
            Assert.That(dtos, Does.Contain("public required string Context { get; init; }"));
            Assert.That(dtos, Does.Contain("public string? Previous { get; init; }"), "alias of an alias, optional");
            Assert.That(dtos, Does.Contain("public required global::System.Guid Tenant { get; init; }"));
            Assert.That(dtos, Does.Contain("public required string[] Tags { get; init; }"));
            Assert.That(dtos, Does.Contain("public required global::System.Collections.Generic.Dictionary<string, Address> Book { get; init; }"));
            Assert.That(dtos, Does.Contain("public string? Nickname { get; init; }"), "a nullable alias stays nullable (#107)");
            Assert.That(dtos, Does.Contain(" Nested { get; init; }"), "a self-referencing alias terminates");
        });
    }

    [Test]
    public void ParametersBodiesAndResults_MapToTheAliasedType()
    {
        var (result, _) = Run();
        var handler = GeneratorTestHelper.GetGeneratedSource(result, "Aliases.CreateCustomerEndpointBase.g.cs");
        var lookups = GeneratorTestHelper.GetGeneratedSource(result, "Aliases.GetLookupsEndpointBase.g.cs");
        var upload = GeneratorTestHelper.GetGeneratedSource(result, "Aliases.UploadAvatarEndpointBase.g.cs");

        Assert.Multiple(() =>
        {
            Assert.That(handler, Does.Contain("string gameContext"), "path parameter");
            Assert.That(handler, Does.Contain("int? PageSize"), "optional query parameter");
            Assert.That(handler, Does.Contain("global::System.Guid XTenant"), "header parameter");
            Assert.That(handler, Does.Contain("string[]? Tags"), "array alias query parameter");
            Assert.That(handler, Does.Match(@"Ok<global::App\.Aliases\.Contracts\.Customer(Response)?\[\]>"), "array alias response, element in response scope");
            Assert.That(lookups, Does.Contain("Ok<global::System.Collections.Generic.Dictionary<string, global::App.Aliases.Contracts.Address>>"), "dictionary alias response");
            Assert.That(upload, Does.Contain("public required string Context { get; init; }"), "multipart field");
        });
    }
}