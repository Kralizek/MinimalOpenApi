using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// <c>&lt;MinimalOpenApiType&gt;</c> maps a named component schema to an existing CLR type (#111): the
/// component generates nothing, and every reference to it uses the existing type.
/// </summary>
[TestFixture]
public class TypeMappingTests
{
    private const string Contract = """
        openapi: "3.0.3"
        info: { title: Mapping, version: "1" }
        paths:
          /contexts/{gameContext}/tickets:
            post:
              operationId: createTicket
              parameters:
                - { name: gameContext, in: path, required: true, schema: { $ref: "#/components/schemas/GameContextId" } }
                - { name: region, in: query, schema: { $ref: "#/components/schemas/Region" } }
                - { name: X-Context, in: header, required: true, schema: { $ref: "#/components/schemas/GameContextId" } }
                - { name: when, in: query, schema: { $ref: "#/components/schemas/Moment" } }
              requestBody:
                required: true
                content:
                  application/json:
                    schema: { $ref: "#/components/schemas/Ticket" }
              responses:
                "200":
                  description: The context.
                  content:
                    application/json:
                      schema: { $ref: "#/components/schemas/GameContextId" }
                "201":
                  description: The ticket.
                  content:
                    application/json:
                      schema: { $ref: "#/components/schemas/Ticket" }
        components:
          schemas:
            GameContextId: { type: string, minLength: 3, pattern: "^[a-z]+$" }
            Region: { type: string, enum: [eu, us] }
            Priority: { type: string, enum: [low, high] }
            Moment: { type: string, format: date-time }
            Ticket:
              type: object
              required: [context, region, priority]
              properties:
                context: { $ref: "#/components/schemas/GameContextId" }
                region: { $ref: "#/components/schemas/Region" }
                priority: { $ref: "#/components/schemas/Priority" }
                previous: { $ref: "#/components/schemas/GameContextId" }
                when: { $ref: "#/components/schemas/Moment" }
                contexts: { type: array, items: { $ref: "#/components/schemas/GameContextId" } }
                byRegion: { type: object, additionalProperties: { $ref: "#/components/schemas/GameContextId" } }
        """;

    private const string DomainTypes = """
        namespace Domain
        {
            public sealed class GameContext
            {
                public static bool TryParse(string? value, out GameContext result) { result = new GameContext(); return value is not null; }
            }

            public enum RegionCode { Eu, Us }

            public readonly struct Moment
            {
                public static bool TryParse(string? value, out Moment result) { result = default; return value is not null; }
            }
        }

        """;

    private static readonly (string?, string?, string?)[] DomainMappings =
    [
        (null, "GameContextId", "Domain.GameContext"),
        (null, "Region", "Domain.RegionCode"),
        (null, "Moment", "Domain.Moment"),
    ];

    private static (GeneratorDriverRunResult Result, Compilation Output) Run(
        IReadOnlyList<(string?, string?, string?)> mappings,
        string userSource = DomainTypes,
        IEnumerable<(string FileName, string Content)>? files = null,
        IEnumerable<MetadataReference>? references = null)
        => GeneratorTestHelper.RunGenerator(
            userSource,
            files ?? [("openapi.yaml", Contract)],
            rootNamespace: "Test",
            specNameOverride: files is null ? "Mapping" : null,
            additionalReferences: references,
            typeMappings: mappings);

    private static List<Diagnostic> Diagnostics(GeneratorDriverRunResult result, string id)
        => result.Diagnostics.Where(d => d.Id == id).ToList();

    // ── Generated code ───────────────────────────────────────────────────

    [Test]
    public void MappedComponents_GenerateNoType_UnmappedOnesStillDo()
    {
        var (result, _) = Run(DomainMappings);
        var dtos = GeneratorTestHelper.GetGeneratedSource(result, "Mapping.Dtos.g.cs");

        Assert.Multiple(() =>
        {
            Assert.That(dtos, Does.Not.Match(@"\benum Region\b"));
            Assert.That(dtos, Does.Not.Contain("GameContextId"));
            Assert.That(dtos, Does.Match(@"\benum Priority\b"), "unmapped enum");
            Assert.That(dtos, Does.Contain("record Ticket"), "unmapped object");
        });
    }

    [Test]
    public void Properties_UseTheMappedTypes_WithUsageSiteRequirednessAndNullability()
    {
        var (result, _) = Run(DomainMappings);
        var dtos = GeneratorTestHelper.GetGeneratedSource(result, "Mapping.Dtos.g.cs");

        Assert.Multiple(() =>
        {
            Assert.That(dtos, Does.Contain("public required global::Domain.GameContext Context { get; init; }"));
            Assert.That(dtos, Does.Contain("public required global::Domain.RegionCode Region { get; init; }"));
            Assert.That(dtos, Does.Contain("public required Priority Priority { get; init; }"));
            Assert.That(dtos, Does.Contain("public global::Domain.GameContext? Previous { get; init; }"), "optional reference type");
            Assert.That(dtos, Does.Contain("public global::Domain.Moment? When { get; init; }"), "optional value type becomes Nullable<T>");
            Assert.That(dtos, Does.Contain("public global::Domain.GameContext[]? Contexts { get; init; }"), "array element");
            Assert.That(dtos, Does.Contain("public global::System.Collections.Generic.Dictionary<string, global::Domain.GameContext>? ByRegion { get; init; }"),
                "dictionary value");
        });
    }

    [Test]
    public void MappedValues_GetNoSchemaDerivedValidation()
    {
        var (result, _) = Run(DomainMappings);
        var dtos = GeneratorTestHelper.GetGeneratedSource(result, "Mapping.Dtos.g.cs");

        Assert.That(dtos, Does.Not.Contain("RegularExpression").And.Not.Contain("StringLength").And.Not.Contain("CollectionLength"));
    }

    [Test]
    public void ParametersBodiesAndResults_UseTheMappedTypes()
    {
        var (result, _) = Run(DomainMappings);
        var handler = GeneratorTestHelper.GetGeneratedSource(result, "Mapping.CreateTicketEndpointBase.g.cs");
        var mapping = GeneratorTestHelper.GetGeneratedSource(result, "Mapping.EndpointMapping.g.cs");

        Assert.Multiple(() =>
        {
            Assert.That(handler, Does.Contain("HandleAsync(global::Domain.GameContext gameContext,"), "path parameter");
            Assert.That(handler, Does.Contain("public global::Domain.RegionCode? Region { get; init; }"), "optional enum query parameter");
            Assert.That(handler, Does.Contain("public global::Domain.GameContext XContext { get; init; }"), "required header parameter");
            Assert.That(handler, Does.Contain("public global::Domain.Moment? When { get; init; }"), "optional value-type query parameter");
            Assert.That(handler, Does.Contain("Ok<global::Domain.GameContext>"), "typed result of a mapped scalar");
            Assert.That(handler, Does.Contain("Created<global::Test.Mapping.Contracts.Ticket>"));
            Assert.That(mapping, Does.Contain("global::Domain.GameContext gameContext"), "endpoint delegate");
            Assert.That(mapping, Does.Contain("{gameContext}"), "no route constraint for a consumer-parsed type");
        });
    }

    [Test]
    public void GeneratedCode_CompilesAgainstTheMappedTypes()
    {
        var (result, output) = Run(DomainMappings);

        Assert.That(result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
        var errors = GeneratorTestHelper.GetCompilationErrors(output);
        Assert.That(errors, Is.Empty, string.Join(Environment.NewLine, errors));
    }

    [Test]
    public void TypesFromReferencedAssemblies_AreResolved()
    {
        var domain = CompileLibrary("DomainLib", DomainTypes);

        var (result, output) = Run(DomainMappings, userSource: "", references: [domain]);

        Assert.Multiple(() =>
        {
            Assert.That(result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
            Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "Mapping.Dtos.g.cs"),
                Does.Contain("public required global::Domain.GameContext Context { get; init; }"));
        });
        var errors = GeneratorTestHelper.WithFrameworkReferences(output, domain)
            .GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.That(errors, Is.Empty, string.Join(Environment.NewLine, errors));
    }

    [Test]
    public void IdenticallyNamedSchemasInTwoDocuments_MapToDifferentTypes()
    {
        const string document = """
            openapi: "3.0.3"
            info: { title: Two, version: "1" }
            paths: {}
            components:
              schemas:
                Id: { type: string }
                Holder:
                  type: object
                  required: [id]
                  properties:
                    id: { $ref: "#/components/schemas/Id" }
            """;
        const string types = "namespace Domain { public sealed class PublicId { } public sealed class InternalId { } }";

        var (result, _) = Run(
            [("public.yaml", "Id", "Domain.PublicId"), ("internal.yaml", "Id", "Domain.InternalId")],
            userSource: types,
            files: [("public.yaml", document), ("internal.yaml", document)]);

        Assert.Multiple(() =>
        {
            Assert.That(result.Diagnostics.Where(d => d.Id is "MOA023" or "MOA024"), Is.Empty);
            Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "Public.Dtos.g.cs"), Does.Contain("global::Domain.PublicId Id"));
            Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "Internal.Dtos.g.cs"), Does.Contain("global::Domain.InternalId Id"));
        });
    }

    [Test]
    public void ExplicitOpenApiFile_IsAcceptedForASingleDocument()
    {
        var (result, _) = Run([("openapi.yaml", "Region", "Domain.RegionCode")]);

        Assert.That(result.Diagnostics.Where(d => d.Id is "MOA023" or "MOA024"), Is.Empty);
        Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "Mapping.Dtos.g.cs"), Does.Contain("global::Domain.RegionCode Region"));
    }

    [Test]
    public void NoMappings_LeaveGenerationUnchanged()
    {
        var (withMappings, _) = Run([]);
        var (without, _) = GeneratorTestHelper.RunGenerator(DomainTypes, [("openapi.yaml", Contract)], rootNamespace: "Test", specNameOverride: "Mapping");

        Assert.That(withMappings.GeneratedTrees.Select(t => t.ToString()), Is.EqualTo(without.GeneratedTrees.Select(t => t.ToString())));
    }

    // ── Configuration diagnostics ────────────────────────────────────────

    [TestCase(null, "Region", "", "MinimalOpenApiType 'Region' is missing ClrType.", TestName = "Missing ClrType")]
    [TestCase(null, "", "Domain.RegionCode", "MinimalOpenApiType is missing Include (the component schema name).", TestName = "Missing Include")]
    [TestCase(null, "Unknown", "Domain.RegionCode", "Include 'Unknown' (component schema) was not found in OpenAPI document 'openapi.yaml'.", TestName = "Unknown component schema")]
    [TestCase("other.yaml", "Region", "Domain.RegionCode", "OpenApiFile 'other.yaml' of MinimalOpenApiType 'Region' does not match a configured <OpenApi> item.", TestName = "Unknown OpenApiFile")]
    public void InvalidItems_ReportMoa023(string? openApiFile, string include, string clrType, string message)
    {
        var (result, _) = Run([(openApiFile, include, clrType)]);

        Assert.That(Diagnostics(result, "MOA023").Select(d => d.GetMessage()), Is.EqualTo(new[] { message }));
    }

    [Test]
    public void MissingOpenApiFile_WithSeveralDocuments_ReportsMoa023()
    {
        var (result, _) = Run(
            [(null, "Region", "Domain.RegionCode")],
            files: [("a.yaml", Contract), ("b.yaml", Contract)]);

        Assert.That(Diagnostics(result, "MOA023").Single().GetMessage(),
            Is.EqualTo("MinimalOpenApiType 'Region' requires OpenApiFile when multiple OpenAPI files are configured."));
    }

    [Test]
    public void DuplicateMappings_ReportMoa023_AndMapNothing()
    {
        var (result, _) = Run([(null, "Region", "Domain.RegionCode"), ("openapi.yaml", "Region", "Domain.RegionCode")]);

        Assert.Multiple(() =>
        {
            Assert.That(Diagnostics(result, "MOA023").Single().GetMessage(),
                Is.EqualTo("MinimalOpenApiType 'Region' is configured more than once for OpenAPI document 'openapi.yaml'."));
            Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "Mapping.Dtos.g.cs"), Does.Match(@"\benum Region\b"));
        });
    }

    [Test]
    public void UnknownClrType_ReportsMoa024()
    {
        var (result, _) = Run([(null, "Region", "Domain.Missing")]);

        Assert.That(Diagnostics(result, "MOA024").Single().GetMessage(), Does.StartWith(
            "MinimalOpenApiType 'Region' maps to ClrType 'Domain.Missing', which could not be found in this project or the assemblies it references"));
    }

    [Test]
    public void InaccessibleClrType_ReportsMoa024()
    {
        var library = CompileLibrary("Hidden", "namespace Domain { internal sealed class Secret { } }");

        var (result, _) = Run([(null, "GameContextId", "Domain.Secret")], userSource: "", references: [library]);

        Assert.That(Diagnostics(result, "MOA024").Single().GetMessage(), Does.EndWith("which is not accessible from this project"));
    }

    [Test]
    public void AmbiguousClrType_ReportsMoa024()
    {
        var first = CompileLibrary("First", "namespace Domain { public sealed class Shared { } }");
        var second = CompileLibrary("Second", "namespace Domain { public sealed class Shared { } }");

        var (result, _) = Run([(null, "GameContextId", "Domain.Shared")], userSource: "", references: [first, second]);

        Assert.That(Diagnostics(result, "MOA024").Single().GetMessage(), Does.EndWith("which is ambiguous: it is declared in 'First', 'Second'"));
    }

    [Test]
    public void ATypeDeclaredInThisProject_WinsOverAReferencedOne()
    {
        var referenced = CompileLibrary("Other", "namespace Domain { public sealed class GameContext { } }");

        var (result, _) = Run([(null, "GameContextId", "Domain.GameContext")], references: [referenced]);

        Assert.That(result.Diagnostics.Where(d => d.Id is "MOA023" or "MOA024"), Is.Empty);
    }

    [Test]
    public void GenericClrType_ReportsMoa024()
    {
        var (result, _) = Run([(null, "GameContextId", "Domain.Box`1")], userSource: "namespace Domain { public sealed class Box<T> { } }");

        Assert.That(Diagnostics(result, "MOA024").Single().GetMessage(), Does.EndWith("which is a generic type, which MinimalOpenApiType does not support"));
    }

    [Test]
    public void GlobalPrefixAndNestedTypes_AreAccepted()
    {
        var (result, _) = Run(
            [(null, "GameContextId", "global::Domain.Outer+Inner")],
            userSource: "namespace Domain { public static class Outer { public sealed class Inner { } } }");

        Assert.That(result.Diagnostics.Where(d => d.Id is "MOA023" or "MOA024"), Is.Empty);
        Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "Mapping.Dtos.g.cs"), Does.Contain("global::Domain.Outer.Inner Context"));
    }

    private static MetadataReference CompileLibrary(string name, string source)
    {
        var compilation = CSharpCompilation.Create(
            name,
            [CSharpSyntaxTree.ParseText(source)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        compilation = (CSharpCompilation)GeneratorTestHelper.WithFrameworkReferences(compilation);
        using var stream = new MemoryStream();
        var emit = compilation.Emit(stream);
        Assert.That(emit.Success, Is.True, string.Join(Environment.NewLine, emit.Diagnostics));
        return MetadataReference.CreateFromImage(stream.ToArray());
    }
}