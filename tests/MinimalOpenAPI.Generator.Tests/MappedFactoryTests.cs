using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// Mapped types implementing <c>IMinimalOpenApiFactory&lt;TSelf, TInput&gt;</c> (#128, phase 5): the project declaring
/// the mapping generates the contract-derived input, and multipart forms create the type with the factory.
/// </summary>
[TestFixture]
public class MappedFactoryTests
{
    private const string Contract = """
        openapi: "3.0.0"
        info: { title: Places, version: "1" }
        paths:
          /places:
            post:
              operationId: uploadPlace
              requestBody:
                required: true
                content:
                  multipart/form-data:
                    schema:
                      type: object
                      required: [place]
                      properties:
                        place: { $ref: "#/components/schemas/Place" }
                        tally: { $ref: "#/components/schemas/Tally" }
              responses:
                "204": { description: Uploaded. }
        components:
          schemas:
            Place:
              type: object
              required: [name]
              properties:
                name: { type: string }
                city: { type: string }
                visits: { type: integer, format: int32 }
            Tally: { type: array, items: { type: integer, format: int32 } }
        """;

    private static string Domain(string inputNamespace) => $$"""
        namespace Domain
        {
            public sealed class Place : MinimalOpenAPI.IMinimalOpenApiFactory<Place, {{inputNamespace}}.PlaceFactoryInput>
            {
                private Place(string name, string city) => (Name, City) = (name, city);
                public string Name { get; }
                public string City { get; }
                static Place MinimalOpenAPI.IMinimalOpenApiFactory<Place, {{inputNamespace}}.PlaceFactoryInput>.Create({{inputNamespace}}.PlaceFactoryInput input)
                    => new(input.Name, input.City ?? "Stockholm");
            }

            public sealed class Tally : MinimalOpenAPI.IMinimalOpenApiFactory<Tally, int[]>
            {
                public int Total { get; private init; }
                public static Tally Create(int[] input) => new() { Total = input.Length };
            }
        }
        """;

    private const string Conventional = """
        namespace Domain
        {
            public sealed class Place
            {
                public required string Name { get; init; }
                public string? City { get; set; }
                public int Visits { get; set; }
            }

            public sealed class Tally : System.Collections.Generic.List<int> { }
        }
        """;

    private static readonly MetadataReference Runtime =
        MetadataReference.CreateFromFile(typeof(MinimalOpenAPI.MinimalOpenApiDocumentAttribute).Assembly.Location);

    private static readonly IReadOnlyList<(string?, string?, string?)> Mappings =
        [(null, "Place", "Domain.Place"), (null, "Tally", "Domain.Tally")];

    private static (GeneratorDriverRunResult Result, Compilation Output) Run(
        string domain, string contract = Contract, string root = "App", string? generate = null, MetadataReference[]? references = null,
        IReadOnlyList<(string?, string?, string?)>? mappings = null)
        => GeneratorTestHelper.RunGenerator(
            domain, [("openapi.yaml", contract)], rootNamespace: root, specNameOverride: "Places",
            additionalReferences: [Runtime, .. references ?? []],
            globalProperties: new Dictionary<string, string> { ["OutputType"] = generate is null ? "Exe" : "Library" },
            itemMetadata: generate is null ? null : new Dictionary<string, string> { ["MinimalOpenApiGenerate"] = generate },
            typeMappings: mappings ?? Mappings);

    private static string? Source(GeneratorDriverRunResult result, string suffix)
        => result.GeneratedTrees.FirstOrDefault(t => t.FilePath.EndsWith(suffix, StringComparison.Ordinal))?.GetText().ToString();

    [Test]
    public void The_input_is_generated_and_the_form_calls_the_factory()
    {
        var (result, output) = Run(Domain("App.Places.Contracts"));
        var forms = Source(result, "Places.MappedForms.g.cs");

        Assert.Multiple(() =>
        {
            Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
            Assert.That(Source(result, "Places.FactoryInputs.g.cs"), Does.Contain("public sealed record PlaceFactoryInput")
                .And.Contain("public required string Name { get; init; }")
                .And.Contain("public string? City { get; init; }")
                .And.Contain("public int? Visits { get; init; }"));
            Assert.That(forms, Does.Contain("// uploadPlace: bound field by field."));
            Assert.That(forms, Does.Contain("CreateWithFactory<global::Domain.Place, global::App.Places.Contracts.PlaceFactoryInput>"));
            Assert.That(forms, Does.Contain("CreateWithFactory<global::Domain.Tally, int[]>"), "a collection's factory takes the items");
            Assert.That(forms, Does.Contain("static partial void CheckMappedUploadPlaceEndpointBinding"), "missing required input properties are reported");
        });
    }

    [Test]
    public void Conventional_mappings_generate_no_input()
    {
        var (result, output) = Run(Conventional);

        Assert.Multiple(() =>
        {
            Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
            Assert.That(Source(result, "Places.FactoryInputs.g.cs"), Is.Null);
            Assert.That(Source(result, "Places.MappedForms.g.cs"), Does.Not.Contain("CreateWithFactory").And.Not.Contain("static partial void CheckMapped"));
        });
    }

    [Test]
    public void An_input_of_another_name_falls_back_and_names_the_generated_input()
    {
        const string domain = """
            namespace Domain
            {
                public sealed record PlaceDto(string Name);
                public sealed class Place : MinimalOpenAPI.IMinimalOpenApiFactory<Place, PlaceDto>
                {
                    public static Place Create(PlaceDto input) => new();
                }
            }
            """;
        var (result, _) = Run(domain, mappings: [(null, "Place", "Domain.Place")]);

        Assert.Multiple(() =>
        {
            Assert.That(Source(result, "Places.FactoryInputs.g.cs"), Is.Null, "the type does not use the generated input");
            Assert.That(Source(result, "Places.MappedForms.g.cs"), Does.Contain(
                "it implements IMinimalOpenApiFactory with the input 'Domain.PlaceDto', but the generated input of schema 'Place' is 'App.Places.Contracts.PlaceFactoryInput'"));
        });
    }

    [Test]
    public void An_input_name_taken_by_a_schema_reports_MOA014()
    {
        var contract = Contract + """

                PlaceFactoryInput: { type: object, properties: { x: { type: string } } }
            """;
        var (result, _) = Run(Domain("App.Places.Contracts"), contract);

        Assert.Multiple(() =>
        {
            Assert.That(result.Diagnostics.Where(d => d.Id == "MOA014").Select(d => d.GetMessage()),
                Has.Some.Contains("'PlaceFactoryInput'"));
            Assert.That(Source(result, "Places.MappedForms.g.cs"), Does.Contain("a schema generates the type 'PlaceFactoryInput'"));
        });
    }

    [Test]
    public void An_Endpoints_layer_uses_the_input_generated_by_its_Contracts_layer()
    {
        var (contractsRun, contractsOutput) = Run(Domain("Dto.Places.Contracts"), root: "Dto", generate: "Contracts");
        var contracts = GeneratorTestHelper.WithFrameworkReferences(contractsOutput).ToMetadataReference();

        var (result, output) = Run("", root: "Api", generate: "Endpoints", references: [contracts], mappings: []);

        Assert.Multiple(() =>
        {
            Assert.That(Source(contractsRun, "Places.FactoryInputs.g.cs"), Does.Contain("namespace Dto.Places.Contracts;"));
            Assert.That(Source(result, "Places.FactoryInputs.g.cs"), Is.Null, "the Endpoints layer does not generate it again");
            Assert.That(Source(result, "Places.MappedForms.g.cs"), Does.Contain("CreateWithFactory<global::Domain.Place, global::Dto.Places.Contracts.PlaceFactoryInput>"));
            Assert.That(GeneratorTestHelper.WithFrameworkReferences(output, contracts).GetDiagnostics()
                .Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
        });
    }

    [Test]
    public void Adding_the_interface_regenerates_the_input_and_the_construction()
    {
        var (driver, compilation) = GeneratorTestHelper.CreateDriver(
            Conventional, [("openapi.yaml", Contract)], rootNamespace: "App", specNameOverride: "Places",
            additionalReferences: [Runtime], globalProperties: new Dictionary<string, string> { ["OutputType"] = "Exe" },
            typeMappings: Mappings);
        driver = driver.RunGenerators(compilation);
        Assert.That(Source(driver.GetRunResult(), "Places.FactoryInputs.g.cs"), Is.Null);

        var updated = compilation.ReplaceSyntaxTree(compilation.SyntaxTrees.First(), CSharpSyntaxTree.ParseText(Domain("App.Places.Contracts")));
        driver = driver.RunGenerators(updated);

        Assert.Multiple(() =>
        {
            Assert.That(Source(driver.GetRunResult(), "Places.FactoryInputs.g.cs"), Does.Contain("record PlaceFactoryInput"));
            Assert.That(Source(driver.GetRunResult(), "Places.MappedForms.g.cs"), Does.Contain("CreateWithFactory<global::Domain.Place"));
        });
    }
}