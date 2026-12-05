using Microsoft.CodeAnalysis;

using MinimalOpenAPI.Generator.Tests;

namespace MinimalOpenAPI.Generator.PreCompilationTests;

/// <summary>
/// The JSON context the two-phase orchestration generates per document that generates endpoints (#128 step 3): the
/// System.Text.Json source generator sees it before compilation and adds metadata for every JSON request and
/// response payload, and the generated DI registration adds it to the HTTP JSON options.
/// </summary>
[TestFixture]
public class JsonContextTests
{
    private const string Payloads = """
        openapi: "3.0.3"
        info:
          title: Payloads
          version: "1.0.0"
        paths:
          /orders:
            post:
              operationId: createOrder
              requestBody:
                required: true
                content:
                  application/json:
                    schema:
                      type: object
                      required: [sku]
                      properties:
                        sku:
                          type: string
              responses:
                "201":
                  description: Created
                  content:
                    application/json:
                      schema:
                        type: object
                        properties:
                          id:
                            type: string
                            format: uuid
                "404":
                  description: Not found
                  content:
                    application/problem+json:
                      schema:
                        type: object
                        properties:
                          detail:
                            type: string
                "409":
                  description: Conflict
                  content:
                    application/problem+json: {}
            get:
              operationId: listOrders
              responses:
                "200":
                  description: OK
                  content:
                    application/json:
                      schema:
                        type: array
                        items:
                          $ref: '#/components/schemas/Order'
          /orders/status:
            put:
              operationId: setStatus
              requestBody:
                required: false
                content:
                  application/json:
                    schema:
                      $ref: '#/components/schemas/Status'
              responses:
                "204":
                  description: No content
          /notes:
            put:
              operationId: setNote
              requestBody:
                required: false
                content:
                  application/json:
                    schema:
                      type: string
              responses:
                "200":
                  description: OK
                  content:
                    application/pdf:
                      schema:
                        type: string
                        format: binary
          /count:
            get:
              operationId: getCount
              responses:
                "200":
                  description: OK
                  content:
                    application/json:
                      schema:
                        type: integer
                        format: int32
                        nullable: true
          /uploads:
            post:
              operationId: upload
              requestBody:
                content:
                  multipart/form-data:
                    schema:
                      type: object
                      required: [file]
                      properties:
                        file:
                          type: string
                          format: binary
              responses:
                "204":
                  description: No content
        components:
          schemas:
            Order:
              type: object
              properties:
                id:
                  type: string
            Status:
              type: string
              enum: [open, closed]
        """;

    private static readonly IReadOnlyDictionary<string, string> SinglePhase =
        new Dictionary<string, string> { ["MinimalOpenApiPreCompilation"] = "false" };

    [Test]
    public void TwoPhaseOrchestrationGeneratesAndRegistersAContextOfEveryJsonPayload()
    {
        var (result, output) = Run(includeJsonReference: true);
        var context = GeneratorTestHelper.GetGeneratedSource(result, "Payloads.JsonContext.g.cs");

        Assert.Multiple(() =>
        {
            Assert.That(Serializable(context), Is.EquivalentTo(new[]
            {
                "global::TestProject.Payloads.Endpoints.CreateOrderEndpointBase.Request",
                "global::TestProject.Payloads.Endpoints.CreateOrderEndpointBase.CreatedResponse",
                "global::TestProject.Payloads.Endpoints.CreateOrderEndpointBase.NotFoundResponse",
                "global::Microsoft.AspNetCore.Mvc.ProblemDetails",
                "global::TestProject.Payloads.Contracts.Order[]",
                "global::TestProject.Payloads.Contracts.Status",
                // A nullable value type keeps Nullable<T> metadata; a nullable reference type (the optional string
                // body, string?) is named without the annotation, which typeof rejects.
                "int?",
                "string",
                // Both framework validation and multipart required-field checks write validation problems.
                "global::Microsoft.AspNetCore.Http.HttpValidationProblemDetails",
            }));
            Assert.That(context, Does.Match(@"internal sealed partial class PayloadsMinimalOpenApiJsonContext_[0-9a-f]{8} : global::System\.Text\.Json\.Serialization\.JsonSerializerContext"));
            Assert.That(PropertyNames(context), Is.Unique);
            // Valid, non-keyword identifiers derived from the full type name.
            Assert.That(PropertyNames(context), Does.Contain("TestProject_Payloads_Contracts_OrderArray")
                .And.Contain("Int32Nullable")
                .And.Contain("String"));
            Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "Payloads.DependencyInjection.g.cs"),
                Does.Match(@"global::MinimalOpenAPI\.ServiceCollectionExtensions\.AddGeneratedJsonTypeInfoResolver\(services, global::TestProject\.Payloads\.Endpoints\.PayloadsMinimalOpenApiJsonContext_[0-9a-f]{8}\.Default\);"));
            // Compiled with the System.Text.Json source generator, as in a build.
            Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
        });
    }

    [Test]
    public void NoContextWithoutSystemTextJsonOrInTheSinglePhaseOrchestration()
    {
        var (withoutJson, _) = Run(includeJsonReference: false);
        var (singlePhase, _) = Run(includeJsonReference: true, SinglePhase);

        Assert.Multiple(() =>
        {
            foreach (var result in new[] { withoutJson, singlePhase })
            {
                Assert.That(result.GeneratedTrees.Select(t => t.FilePath), Has.None.EndsWith("JsonContext.g.cs"));
                Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "Payloads.DependencyInjection.g.cs"), Does.Not.Contain("AddGeneratedJsonTypeInfoResolver"));
            }
        });
    }

    [Test]
    public void EveryDocumentOfAProjectGetsAContextWithAUniqueName()
    {
        var (result, output) = GeneratorTestHelper.RunGenerator(
            "",
            [("first.yaml", OpenApiFixtures.GetClientYaml), ("second.yaml", OpenApiFixtures.GetClientYaml)],
            specNameOverridesByFilePath: new Dictionary<string, string> { ["first.yaml"] = "First", ["second.yaml"] = "Second" },
            includeJsonUnionReference: true);

        Assert.Multiple(() =>
        {
            Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "First.JsonContext.g.cs"), Does.Match("class FirstMinimalOpenApiJsonContext_[0-9a-f]{8} "));
            Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "Second.JsonContext.g.cs"), Does.Match("class SecondMinimalOpenApiJsonContext_[0-9a-f]{8} "));
            // These JSON-only documents must not rely on another document's multipart context for validation errors.
            Assert.That(Serializable(GeneratorTestHelper.GetGeneratedSource(result, "First.JsonContext.g.cs")),
                Does.Contain("global::Microsoft.AspNetCore.Http.HttpValidationProblemDetails"));
            Assert.That(Serializable(GeneratorTestHelper.GetGeneratedSource(result, "Second.JsonContext.g.cs")),
                Does.Contain("global::Microsoft.AspNetCore.Http.HttpValidationProblemDetails"));
            Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
        });
    }

    /// <summary>
    /// The System.Text.Json generator names its files after a context's simple name, and a duplicate fails it for
    /// every context of the compilation (CS8785). An application context named like the generated one (without the
    /// hash suffix), in another namespace, compiles alongside it.
    /// </summary>
    [Test]
    public void AnApplicationContextNamedLikeTheGeneratedOneDoesNotCollide()
    {
        const string application = """
            namespace TestProject.Application;

            [System.Text.Json.Serialization.JsonSerializable(typeof(string))]
            internal sealed partial class PayloadsMinimalOpenApiJsonContext : System.Text.Json.Serialization.JsonSerializerContext
            {
            }
            """;

        var (result, output) = GeneratorTestHelper.RunGenerator(application, [("openapi.yaml", Payloads)], specNameOverride: "Payloads", includeJsonUnionReference: true);

        Assert.Multiple(() =>
        {
            Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "Payloads.JsonContext.g.cs"), Does.Not.Contain("class PayloadsMinimalOpenApiJsonContext :"));
            Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
        });
    }

    /// <summary>
    /// The System.Text.Json generator names the converter of a built-in type after its TypeInfoPropertyName
    /// (<c>JsonMetadataServices.GuidConverter</c>), so built-in types keep their simple names; their arrays and
    /// nullable forms keep derived names.
    /// </summary>
    [Test]
    public void BuiltInTypesKeepTheirSimpleNames()
    {
        const string builtIns = """
            openapi: "3.0.3"
            info: { title: B, version: "1" }
            paths:
              /id: { get: { operationId: getId, responses: { "200": { description: OK, content: { application/json: { schema: { type: string, format: uuid } } } } } } }
              /when: { get: { operationId: getWhen, responses: { "200": { description: OK, content: { application/json: { schema: { type: string, format: date-time } } } } } } }
              /date: { get: { operationId: getDate, responses: { "200": { description: OK, content: { application/json: { schema: { type: string, format: date, nullable: true } } } } } } }
              /ids: { get: { operationId: getIds, responses: { "200": { description: OK, content: { application/json: { schema: { type: array, items: { type: string, format: uuid } } } } } } } }
            """;

        var (result, output) = GeneratorTestHelper.RunGenerator("", [("openapi.yaml", builtIns)], specNameOverride: "B", includeJsonUnionReference: true);

        Assert.Multiple(() =>
        {
            Assert.That(PropertyNames(GeneratorTestHelper.GetGeneratedSource(result, "B.JsonContext.g.cs")),
                Is.SupersetOf(new[] { "Guid", "DateTimeOffset", "System_DateOnlyNullable", "System_GuidArray" }));
            Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
        });
    }

    /// <summary>
    /// The context belongs to the project that generates the endpoints. With <c>Generate="Contracts"</c> /
    /// <c>"Endpoints"</c>, it lists the referenced contracts and compiles against them.
    /// </summary>
    [Test]
    public void ContractsAndEndpointsSplitGeneratesTheContextWithTheEndpoints()
    {
        var runtime = MetadataReference.CreateFromFile(typeof(MinimalOpenApiContractsAttribute).Assembly.Location);
        var library = new Dictionary<string, string> { ["OutputType"] = "Library" };
        var (contracts, contractsOutput) = GeneratorTestHelper.RunGenerator(
            "", [("openapi.yaml", Payloads)], rootNamespace: "Lib", specNameOverride: "Payloads",
            additionalReferences: [runtime], globalProperties: library, includeJsonUnionReference: true,
            itemMetadata: new Dictionary<string, string> { ["MinimalOpenApiGenerate"] = "Contracts" });
        var contractsReference = GeneratorTestHelper.WithFrameworkReferences(contractsOutput, runtime).ToMetadataReference();

        var (endpoints, endpointsOutput) = GeneratorTestHelper.RunGenerator(
            "", [("openapi.yaml", Payloads)], rootNamespace: "App", specNameOverride: "Payloads",
            additionalReferences: [runtime, contractsReference], includeJsonUnionReference: true,
            itemMetadata: new Dictionary<string, string> { ["MinimalOpenApiGenerate"] = "Endpoints" });

        Assert.Multiple(() =>
        {
            Assert.That(contracts.GeneratedTrees.Select(t => t.FilePath), Has.None.EndsWith("JsonContext.g.cs"));
            Assert.That(Serializable(GeneratorTestHelper.GetGeneratedSource(endpoints, "Payloads.JsonContext.g.cs")),
                Does.Contain("global::Lib.Payloads.Contracts.Order[]"));
            Assert.That(GeneratorTestHelper.WithFrameworkReferences(endpointsOutput, runtime, contractsReference).GetDiagnostics()
                .Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
        });
    }

    private static (GeneratorDriverRunResult Result, Compilation Output) Run(bool includeJsonReference, IReadOnlyDictionary<string, string>? globalProperties = null)
        => GeneratorTestHelper.RunGenerator(
            "", [("openapi.yaml", Payloads)], specNameOverride: "Payloads",
            globalProperties: globalProperties, includeJsonUnionReference: includeJsonReference);

    private static List<string> Serializable(string context)
        => context.Split('\n')
            .Where(line => line.StartsWith("[global::System.Text.Json.Serialization.JsonSerializable(typeof(", StringComparison.Ordinal))
            .Select(line => line["[global::System.Text.Json.Serialization.JsonSerializable(typeof(".Length..line.IndexOf("), TypeInfoPropertyName", StringComparison.Ordinal)])
            .ToList();

    private static List<string> PropertyNames(string context)
        => context.Split('\n')
            .Where(line => line.Contains("TypeInfoPropertyName = \"", StringComparison.Ordinal))
            .Select(line => line.Split("TypeInfoPropertyName = \"")[1].Split('"')[0])
            .ToList();
}