using Microsoft.CodeAnalysis;

namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// A dotted <c>Namespace</c> item metadata value (#216) is a namespace path: the generated code goes under
/// <c>{RootNamespace}.Admin.OpenAPI</c>, and the class names built from the spec name drop the dots.
/// </summary>
[TestFixture]
public class DottedSpecNameTests
{
    private const string SpecName = "Admin.OpenAPI";

    private const string Document = """
        openapi: "3.0.3"
        info: { title: Admin, version: "1" }
        paths:
          /todos:
            post:
              operationId: createTodo
              requestBody:
                required: true
                content:
                  application/json:
                    schema: { $ref: "#/components/schemas/Todo" }
              responses:
                "201":
                  description: Created.
                  content:
                    application/json:
                      schema: { $ref: "#/components/schemas/Todo" }
        components:
          schemas:
            Todo:
              type: object
              required: [title]
              properties:
                title: { type: string }
        """;

    private static readonly MetadataReference Runtime =
        MetadataReference.CreateFromFile(typeof(MinimalOpenAPI.MinimalOpenApiDocumentAttribute).Assembly.Location);

    private static readonly Dictionary<string, string> Library = new() { ["OutputType"] = "Library" };

    [Test]
    public void SingleProject_KeepsTheDottedNamespace_AndCompiles()
    {
        var (result, output) = Run("Company.Product", generate: null);

        Assert.That(result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error || d.Id == "CS8785"), Is.Empty);
        Assert.That(GeneratorTestHelper.GetCompilationErrors(GeneratorTestHelper.WithFrameworkReferences(output)), Is.Empty);

        var entryPoint = GeneratorTestHelper.GetGeneratedSource(result, "Admin.OpenAPI.EntryPoint.g.cs");
        Assert.That(entryPoint, Does.Contain("namespace Company.Product.Admin.OpenAPI;"));
        Assert.That(entryPoint, Does.Contain("public static class AdminOpenAPIMinimalOpenApi"));
        Assert.That(entryPoint, Does.Contain("typeof(global::Company.Product.Admin.OpenAPI.AdminOpenAPIMinimalOpenApi)"));

        // The JSON context is emitted by two-phase generation only (MinimalOpenAPI.Generator.PreCompilationTests).
        var jsonContext = result.GeneratedTrees.FirstOrDefault(t => t.FilePath.EndsWith("Admin.OpenAPI.JsonContext.g.cs", StringComparison.Ordinal));
        if (jsonContext is not null)
        {
            Assert.That(jsonContext.ToString(), Does.Contain("namespace Company.Product.Admin.OpenAPI.Endpoints;"));
            Assert.That(jsonContext.ToString(), Does.Match(@"internal sealed partial class AdminOpenAPIMinimalOpenApiJsonContext_[0-9a-f]{8} "));
        }

        Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "Admin.OpenAPI.Dtos.g.cs"),
            Does.Contain("namespace Company.Product.Admin.OpenAPI.Contracts;"));
    }

    [Test]
    public void SplitProjects_MatchOnTheDottedSpecName_AndCompile()
    {
        var (contractsResult, contractsOutput) = Run("Company.Dto", generate: "Contracts");
        Assert.That(contractsResult.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error || d.Id == "CS8785"), Is.Empty);
        Assert.That(GeneratorTestHelper.GetGeneratedSource(contractsResult, "Admin.OpenAPI.Contracts.g.cs"),
            Does.Contain("MinimalOpenApiContracts(\"Admin.OpenAPI\", \"Company.Dto.Admin.OpenAPI.Contracts\""));

        var contractsCompilation = GeneratorTestHelper.WithFrameworkReferences(contractsOutput);
        Assert.That(contractsCompilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
        var contractsReference = contractsCompilation.ToMetadataReference();

        var (endpointsResult, endpointsOutput) = Run("Company.Api", generate: "Endpoints", contractsReference);
        Assert.That(endpointsResult.Diagnostics, Is.Empty, "the endpoints find the contracts (no MOA020-MOA022)");
        var endpointsErrors = GeneratorTestHelper.WithFrameworkReferences(endpointsOutput, contractsReference)
            .GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
        Assert.That(endpointsErrors, Is.Empty);

        var entryPoint = GeneratorTestHelper.GetGeneratedSource(endpointsResult, "Admin.OpenAPI.EntryPoint.g.cs");
        Assert.That(entryPoint, Does.Contain("public static class AdminOpenAPIMinimalOpenApi"));
        Assert.That(GeneratorTestHelper.GetGeneratedSource(endpointsResult, "Admin.OpenAPI.CreateTodoEndpointBase.g.cs"),
            Does.Contain("global::Company.Dto.Admin.OpenAPI.Contracts.Todo"));
    }

    private static (GeneratorDriverRunResult Result, Compilation Output) Run(
        string rootNamespace, string? generate, MetadataReference? contracts = null)
    {
        var metadata = new Dictionary<string, string>();
        if (generate is not null)
            metadata["MinimalOpenApiGenerate"] = generate;

        return GeneratorTestHelper.RunGenerator(
            "",
            [("openapi.yaml", Document)],
            rootNamespace: rootNamespace,
            specNameOverride: SpecName,
            schemaId: "42",
            additionalReferences: contracts is null ? [Runtime] : [Runtime, contracts],
            globalProperties: Library,
            itemMetadata: metadata);
    }
}