using System.Reflection;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using MinimalOpenAPI.Generator.Tests;

namespace MinimalOpenAPI.Generator.PreCompilationTests;

/// <summary>
/// The two-phase orchestration (#128): selected on a compiler with pre-compilation source output, it emits the
/// contract-driven sources where other generators see them, and keeps discovery, registration and diagnostics in
/// the regular phase. <c>MinimalOpenApiPreCompilation=false</c> selects the single-phase orchestration on the
/// same compiler, which every test here uses as the reference.
/// </summary>
[TestFixture]
public class TwoPhaseOrchestrationTests
{
    private static readonly IReadOnlyDictionary<string, string> SinglePhase =
        new Dictionary<string, string> { ["MinimalOpenApiPreCompilation"] = "false" };

    private const string HandlerSource = """
        namespace TestProject;

        using Microsoft.AspNetCore.Http.HttpResults;
        using TestProject.Clients.Contracts;
        using TestProject.Clients.Endpoints;

        public class GetClientHandler : GetClientEndpointBase
        {
            public override System.Threading.Tasks.Task<Results<Ok<Client>, NotFound>> HandleAsync(
                System.Guid tenantId,
                System.Guid clientId,
                Parameters parameters,
                System.Threading.CancellationToken cancellationToken) => throw new System.NotImplementedException();
        }
        """;

    [Test]
    public void ContractSourcesAreVisibleToOtherGeneratorsOnlyInTheTwoPhaseOrchestration()
    {
        var twoPhase = new VisibilityProbe();
        RunWithProbe(twoPhase, globalProperties: null);
        var singlePhase = new VisibilityProbe();
        RunWithProbe(singlePhase, SinglePhase);

        Assert.Multiple(() =>
        {
            // Contract-driven: DTOs, handler bases, endpoint mapping.
            Assert.That(twoPhase.Seen, Is.SupersetOf(new[]
            {
                "TestProject.Clients.Contracts.Client",
                "TestProject.Clients.Endpoints.GetClientEndpointBase",
                "TestProject.Clients.Endpoints.MinimalOpenApiGeneratedEndpointRouteBuilderExtensions",
            }));
            // Registration depends on the consumer's code and stays in the regular phase.
            Assert.That(twoPhase.Seen, Has.None.EqualTo("TestProject.Clients.ClientsMinimalOpenApi"));
            Assert.That(singlePhase.Seen, Is.Empty);
        });
    }

    [Test]
    public void EditingAHandlerDoesNotRerunContractDrivenGeneration()
    {
        var (driver, compilation) = GeneratorTestHelper.CreateDriver(
            HandlerSource,
            [("openapi.yaml", OpenApiFixtures.GetClientYaml)],
            specNameOverride: "Clients",
            trackIncrementalSteps: true);
        driver = driver.RunGenerators(compilation);

        var handlerTree = compilation.SyntaxTrees.Single();
        var edited = compilation.ReplaceSyntaxTree(
            handlerTree,
            CSharpSyntaxTree.ParseText(HandlerSource.Replace("throw new System.NotImplementedException()", "throw new System.InvalidOperationException()")));
        driver = driver.RunGenerators(edited);

        var steps = driver.GetRunResult().Results.Single(r => r.Generator.GetGeneratorType() == typeof(MinimalOpenApiGenerator)).TrackedOutputSteps;
        var preCompilation = steps.Where(s => s.Key.Contains("PreCompilation", StringComparison.Ordinal)).ToList();

        Assert.That(preCompilation, Is.Not.Empty, "pre-compilation output steps: " + string.Join(", ", steps.Keys));
        Assert.That(
            preCompilation.SelectMany(s => s.Value).SelectMany(step => step.Outputs).Select(o => o.Reason),
            Is.All.EqualTo(IncrementalStepRunReason.Cached).Or.EqualTo(IncrementalStepRunReason.Unchanged));
    }

    /// <summary>
    /// Every shared fixture, with no handler implementations, generates the same sources and diagnostics in both
    /// orchestrations.
    /// </summary>
    [TestCaseSource(nameof(Fixtures))]
    public void BothOrchestrationsGenerateTheSameOutput(string fixtureName)
    {
        var content = (string)typeof(OpenApiFixtures).GetField(fixtureName, BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;
        var fileName = fixtureName.EndsWith("Json", StringComparison.Ordinal) ? "openapi.json" : "openapi.yaml";

        var (twoPhase, _) = GeneratorTestHelper.RunGenerator("", [(fileName, content)], includeJsonUnionReference: true);
        var (singlePhase, _) = GeneratorTestHelper.RunGenerator("", [(fileName, content)], includeJsonUnionReference: true, globalProperties: SinglePhase);

        Assert.Multiple(() =>
        {
            Assert.That(Sources(twoPhase), Is.EqualTo(Sources(singlePhase)));
            Assert.That(Diagnostics(twoPhase), Is.EqualTo(Diagnostics(singlePhase)));
        });
    }

    public static IEnumerable<string> Fixtures()
        => typeof(OpenApiFixtures).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => f.Name);

    [Test]
    public void ConsumerDeclaredMappedTypeGeneratesTheSameOutput()
    {
        const string source = """
            namespace App.Models;

            public sealed class ExistingClient
            {
                public System.Guid Id { get; init; }
            }
            """;
        IReadOnlyList<(string?, string?, string?)> mappings = [(null, "Client", "App.Models.ExistingClient")];

        var (twoPhase, twoPhaseOutput) = GeneratorTestHelper.RunGenerator(source, [("openapi.yaml", OpenApiFixtures.GetClientYaml)], typeMappings: mappings);
        var (singlePhase, _) = GeneratorTestHelper.RunGenerator(source, [("openapi.yaml", OpenApiFixtures.GetClientYaml)], typeMappings: mappings, globalProperties: SinglePhase);

        Assert.Multiple(() =>
        {
            Assert.That(Sources(twoPhase), Is.EqualTo(Sources(singlePhase)));
            Assert.That(Diagnostics(twoPhase), Is.EqualTo(Diagnostics(singlePhase)));
            Assert.That(GeneratorTestHelper.GetGeneratedSource(twoPhase, "Contracts.g.cs"), Does.Contain("typeof(global::App.Models.ExistingClient)"));
            Assert.That(GeneratorTestHelper.GetCompilationErrors(twoPhaseOutput), Is.Empty);
        });
    }

    /// <summary>
    /// An unresolvable consumer-declared type: before compilation the generator cannot tell, so it generates
    /// optimistically; the regular phase reports MOA024 as before. Unlike the single-phase orchestration, the
    /// generated code then also names the missing type, so compiler errors accompany MOA024.
    /// </summary>
    [Test]
    public void UnresolvedMappedTypeStillReportsMoa024()
    {
        IReadOnlyList<(string?, string?, string?)> mappings = [(null, "Client", "App.Models.Missing")];

        var (twoPhase, twoPhaseOutput) = GeneratorTestHelper.RunGenerator("", [("openapi.yaml", OpenApiFixtures.GetClientYaml)], typeMappings: mappings);
        var (singlePhase, singlePhaseOutput) = GeneratorTestHelper.RunGenerator("", [("openapi.yaml", OpenApiFixtures.GetClientYaml)], typeMappings: mappings, globalProperties: SinglePhase);

        Assert.Multiple(() =>
        {
            Assert.That(Diagnostics(twoPhase), Is.EqualTo(Diagnostics(singlePhase)));
            Assert.That(twoPhase.Diagnostics.Select(d => d.Id), Does.Contain("MOA024"));
            Assert.That(GeneratorTestHelper.GetCompilationErrors(singlePhaseOutput), Is.Empty);
            Assert.That(GeneratorTestHelper.GetCompilationErrors(twoPhaseOutput).Select(d => d.Id), Does.Contain("CS0400"));
        });
    }

    /// <summary>A malformed or generic <c>ClrType</c> maps nothing in either phase, so the output is unchanged.</summary>
    [TestCase("App.Models.Box`1")]
    [TestCase("not a type")]
    public void MalformedMappedTypeGeneratesTheSameOutput(string clrType)
    {
        IReadOnlyList<(string?, string?, string?)> mappings = [(null, "Client", clrType)];

        var (twoPhase, twoPhaseOutput) = GeneratorTestHelper.RunGenerator("", [("openapi.yaml", OpenApiFixtures.GetClientYaml)], typeMappings: mappings);
        var (singlePhase, _) = GeneratorTestHelper.RunGenerator("", [("openapi.yaml", OpenApiFixtures.GetClientYaml)], typeMappings: mappings, globalProperties: SinglePhase);

        Assert.Multiple(() =>
        {
            Assert.That(Sources(twoPhase), Is.EqualTo(Sources(singlePhase)));
            Assert.That(Diagnostics(twoPhase), Is.EqualTo(Diagnostics(singlePhase)));
            Assert.That(twoPhase.Diagnostics.Select(d => d.Id), Does.Contain("MOA024"));
            Assert.That(GeneratorTestHelper.GetCompilationErrors(twoPhaseOutput), Is.Empty);
        });
    }

    /// <summary>
    /// A type MinimalOpenAPI generates for the same project is not a mapping target. With pre-compilation output it
    /// is part of the compilation, but MOA024 is still reported, as in the single-phase orchestration.
    /// </summary>
    [Test]
    public void MappingToATypeGeneratedForTheSameProjectStillReportsMoa024()
    {
        IReadOnlyList<(string?, string?, string?)> mappings = [(null, "Client", "TestProject.Clients.Endpoints.GetClientEndpointBase")];

        var (twoPhase, _) = GeneratorTestHelper.RunGenerator(HandlerSource, [("openapi.yaml", OpenApiFixtures.GetClientYaml)], specNameOverride: "Clients", typeMappings: mappings);
        var (singlePhase, _) = GeneratorTestHelper.RunGenerator(HandlerSource, [("openapi.yaml", OpenApiFixtures.GetClientYaml)], specNameOverride: "Clients", typeMappings: mappings, globalProperties: SinglePhase);

        Assert.Multiple(() =>
        {
            Assert.That(singlePhase.Diagnostics.Select(d => d.Id), Does.Contain("MOA024"));
            Assert.That(Diagnostics(twoPhase), Is.EqualTo(Diagnostics(singlePhase)));
        });
    }

    /// <summary>
    /// <c>Generate="Endpoints"</c> against contracts in a referenced library, whose <c>Client</c> schema is mapped
    /// to a type of a third assembly. Before compilation the contracts are read from metadata: through
    /// System.Reflection.Metadata for a PE image, through symbols for a compilation reference (as IDEs pass
    /// project references). Every combination generates what the single-phase orchestration generates.
    /// </summary>
    [Test]
    public void EndpointsAgainstReferencedContractsGenerateTheSameOutputForEveryReferenceKind()
    {
        var runtime = MetadataReference.CreateFromFile(typeof(MinimalOpenApiContractsAttribute).Assembly.Location);
        var domain = Emit(GeneratorTestHelper.WithFrameworkReferences(CSharpCompilation.Create(
            "Domain",
            [CSharpSyntaxTree.ParseText("namespace Domain; public sealed class ExistingClient { public System.Guid Id { get; init; } }")],
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))));

        var (contractsRun, contractsOutput) = GeneratorTestHelper.RunGenerator(
            "",
            [("openapi.yaml", OpenApiFixtures.GetClientYaml)],
            rootNamespace: "Lib",
            specNameOverride: "Clients",
            additionalReferences: [runtime, domain],
            globalProperties: new Dictionary<string, string> { ["OutputType"] = "Library" },
            itemMetadata: new Dictionary<string, string> { ["MinimalOpenApiGenerate"] = "Contracts" },
            typeMappings: [(null, "Client", "Domain.ExistingClient")]);
        Assert.That(contractsRun.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
        var contractsCompilation = GeneratorTestHelper.WithFrameworkReferences(contractsOutput, runtime, domain);

        var references = new Dictionary<string, MetadataReference>
        {
            ["compilation reference"] = contractsCompilation.ToMetadataReference(),
            ["PE image"] = Emit(contractsCompilation),
        };
        var outputs = new Dictionary<string, (List<string> Sources, List<string> Diagnostics)>();
        foreach (var (kind, contracts) in references)
        {
            foreach (var (mode, properties) in new[] { ("two-phase", (IReadOnlyDictionary<string, string>?)null), ("single-phase", SinglePhase) })
            {
                var (result, _) = GeneratorTestHelper.RunGenerator(
                    "",
                    [("openapi.yaml", OpenApiFixtures.GetClientYaml)],
                    rootNamespace: "App",
                    specNameOverride: "Clients",
                    additionalReferences: [runtime, domain, contracts],
                    globalProperties: properties,
                    itemMetadata: new Dictionary<string, string> { ["MinimalOpenApiGenerate"] = "Endpoints" });
                outputs[$"{kind}, {mode}"] = (Sources(result), Diagnostics(result));
            }
        }

        var reference = outputs["PE image, single-phase"];
        Assert.Multiple(() =>
        {
            Assert.That(reference.Diagnostics, Has.None.Contains("MOA020").And.None.Contains("MOA021"));
            Assert.That(string.Join("\n", reference.Sources), Does.Contain("global::Domain.ExistingClient"), "the mapping applies");
            foreach (var (name, output) in outputs)
            {
                Assert.That(output.Sources, Is.EqualTo(reference.Sources), name);
                Assert.That(output.Diagnostics, Is.EqualTo(reference.Diagnostics), name);
            }
        });

        static MetadataReference Emit(Compilation compilation)
        {
            using var stream = new MemoryStream();
            var result = compilation.Emit(stream);
            Assert.That(result.Success, Is.True, string.Join("\n", result.Diagnostics));
            return MetadataReference.CreateFromImage(stream.ToArray());
        }
    }

    // Native publishing that the single phase cannot support fails the build; an explicit Request Delegate
    // Generator request in a JIT build, which still runs, is a warning.
    [TestCase("PublishAot", DiagnosticSeverity.Error)]
    [TestCase("PublishTrimmed", DiagnosticSeverity.Error)]
    [TestCase("EnableRequestDelegateGenerator", DiagnosticSeverity.Warning)]
    public void SinglePhaseAotBuildReportsMoa027(string property, DiagnosticSeverity severity)
    {
        var properties = new Dictionary<string, string>(SinglePhase) { [property] = "true" };
        var (singlePhase, _) = GeneratorTestHelper.RunGenerator(HandlerSource, [("openapi.yaml", OpenApiFixtures.GetClientYaml)], specNameOverride: "Clients", globalProperties: properties);
        var (twoPhase, _) = GeneratorTestHelper.RunGenerator(HandlerSource, [("openapi.yaml", OpenApiFixtures.GetClientYaml)], specNameOverride: "Clients", globalProperties: new Dictionary<string, string> { [property] = "true" });
        var (designTime, _) = GeneratorTestHelper.RunGenerator(HandlerSource, [("openapi.yaml", OpenApiFixtures.GetClientYaml)], specNameOverride: "Clients",
            globalProperties: new Dictionary<string, string>(properties) { ["DesignTimeBuild"] = "true" });

        Assert.Multiple(() =>
        {
            var moa027 = singlePhase.Diagnostics.Where(d => d.Id == "MOA027").ToList();
            Assert.That(moa027, Has.Count.EqualTo(1));
            Assert.That(moa027[0].Severity, Is.EqualTo(severity));
            Assert.That(moa027[0].GetMessage(), Does.Contain("MinimalOpenApiPreCompilation is set to false"));
            Assert.That(twoPhase.Diagnostics.Select(d => d.Id), Has.None.EqualTo("MOA027"));
            Assert.That(designTime.Diagnostics.Select(d => d.Id), Has.None.EqualTo("MOA027"));
        });
    }

    [Test]
    public void AnOrdinarySinglePhaseJitBuildReportsNoMoa027()
    {
        var (singlePhase, _) = GeneratorTestHelper.RunGenerator(HandlerSource, [("openapi.yaml", OpenApiFixtures.GetClientYaml)], specNameOverride: "Clients", globalProperties: SinglePhase);

        Assert.That(singlePhase.Diagnostics.Select(d => d.Id), Has.None.EqualTo("MOA027"));
    }

    private static void RunWithProbe(VisibilityProbe probe, IReadOnlyDictionary<string, string>? globalProperties)
    {
        var (driver, compilation) = GeneratorTestHelper.CreateDriver(
            HandlerSource,
            [("openapi.yaml", OpenApiFixtures.GetClientYaml)],
            specNameOverride: "Clients",
            globalProperties: globalProperties,
            additionalGenerators: [probe]);
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
        Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
    }

    /// <summary>
    /// The generated sources, without what only the two-phase orchestration adds: the JSON context of each
    /// document and its registration in the DI source (<see cref="JsonContextTests"/> covers both).
    /// </summary>
    private static List<string> Sources(GeneratorDriverRunResult result)
        => result.Results
            .Where(r => r.Generator.GetGeneratorType() == typeof(MinimalOpenApiGenerator))
            .SelectMany(r => r.GeneratedSources)
            // Two-phase only: the JSON contexts and the .NET 11 validation registration (ValidationRegistrationTests).
            .Where(s => !s.HintName.EndsWith(".JsonContext.g.cs", StringComparison.Ordinal)
                && s.HintName != "MinimalOpenApi/ValidationRegistration.g.cs")
            .Select(s => s.HintName + "\n" + string.Join("\n", s.SourceText.ToString().Split('\n')
                .Where(line => !line.Contains("AddGeneratedJsonTypeInfoResolver", StringComparison.Ordinal))))
            .Order(StringComparer.Ordinal)
            .ToList();

    private static List<string> Diagnostics(GeneratorDriverRunResult result)
        => result.Diagnostics
            .Select(d => $"{d.Id} {d.Severity} {d.GetMessage(System.Globalization.CultureInfo.InvariantCulture)} {d.Location}")
            .Order(StringComparer.Ordinal)
            .ToList();

    /// <summary>A generator that records which generated MinimalOpenAPI types its compilation contains.</summary>
    private sealed class VisibilityProbe : IIncrementalGenerator
    {
        private static readonly string[] Candidates =
        [
            "TestProject.Clients.Contracts.Client",
            "TestProject.Clients.Endpoints.GetClientEndpointBase",
            "TestProject.Clients.Endpoints.MinimalOpenApiGeneratedEndpointRouteBuilderExtensions",
            "TestProject.Clients.ClientsMinimalOpenApi",
        ];

        public List<string> Seen { get; } = [];

        public void Initialize(IncrementalGeneratorInitializationContext context)
            => context.RegisterSourceOutput(context.CompilationProvider, (_, compilation) =>
                Seen.AddRange(Candidates.Where(name => compilation.GetTypeByMetadataName(name) is not null)));
    }
}