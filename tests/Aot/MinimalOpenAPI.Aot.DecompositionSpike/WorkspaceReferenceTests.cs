using System.Collections.Immutable;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

using NUnit.Framework;

namespace AotProbe.DecompositionSpike;

/// <summary>
/// Experiment 1, IDE side: how Roslyn's workspace layer (Microsoft.CodeAnalysis.Workspaces, the layer
/// Visual Studio hosts) passes a C# project reference to a generator of the referencing project. This
/// observes the workspace layer in process; it is not an observation of Visual Studio or Rider.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class WorkspaceReferenceTests
{
    [SetUp]
    public void Reset() => ReferenceKindRecorder.Reset();

    [Test]
    public async Task Workspace_passes_a_project_reference_that_the_pre_compilation_phase_can_read()
    {
        using var workspace = new AdhocWorkspace();
        var root = Path.Combine(Path.GetTempPath(), "moa-spike-workspace");
        var yamlPath = Path.Combine(root, "Lib", "shop.yaml").Replace('\\', '/');

        var lib = workspace.AddProject(ProjectInfo.Create(
            ProjectId.CreateNewId(), VersionStamp.Create(), "Lib", "Lib", LanguageNames.CSharp,
            filePath: Path.Combine(root, "Lib", "Lib.csproj"),
            compilationOptions: new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
            parseOptions: MoaHarness.ParseOptions,
            metadataReferences: MoaHarness.FrameworkReferences.Value,
            analyzerReferences: [new InMemoryGeneratorReference(new MinimalOpenAPI.Generator.MinimalOpenApiGenerator())]));
        var solution = lib.Solution
            .AddDocument(DocumentId.CreateNewId(lib.Id), "Model.cs", SourceText.From(ReferencedContractsTests.ModelSource), filePath: Path.Combine(root, "Lib", "Model.cs"))
            .AddAdditionalDocument(DocumentId.CreateNewId(lib.Id), "shop.yaml", SourceText.From(ReferencedContractsTests.ShopYaml), filePath: yamlPath)
            .AddAdditionalDocument(DocumentId.CreateNewId(lib.Id), "money.type", SourceText.From(string.Empty), filePath: Path.Combine(root, "Lib", "money.type").Replace('\\', '/'))
            .AddAnalyzerConfigDocument(DocumentId.CreateNewId(lib.Id), ".globalconfig", SourceText.From($"""
                is_global = true
                build_property.RootNamespace = Lib
                build_property.OutputType = Library

                [{yamlPath}]
                build_metadata.AdditionalFiles.MinimalOpenApiFile = true
                build_metadata.AdditionalFiles.MinimalOpenApiFileIdentity = shop.yaml
                build_metadata.AdditionalFiles.MinimalOpenApiNamespace = Shop
                build_metadata.AdditionalFiles.MinimalOpenApiSchemaId = 1
                build_metadata.AdditionalFiles.MinimalOpenApiGenerate = Contracts

                [{Path.Combine(root, "Lib", "money.type").Replace('\\', '/')}]
                build_metadata.AdditionalFiles.MinimalOpenApiType = true
                build_metadata.AdditionalFiles.MinimalOpenApiTypeOpenApiFile = shop.yaml
                build_metadata.AdditionalFiles.MinimalOpenApiTypeInclude = Money
                build_metadata.AdditionalFiles.MinimalOpenApiTypeClrType = Model.Money
                """), filePath: Path.Combine(root, "Lib", ".globalconfig"));

        var appId = ProjectId.CreateNewId();
        solution = solution.AddProject(ProjectInfo.Create(
            appId, VersionStamp.Create(), "App", "App", LanguageNames.CSharp,
            filePath: Path.Combine(root, "App", "App.csproj"),
            compilationOptions: new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
            parseOptions: MoaHarness.ParseOptions,
            metadataReferences: MoaHarness.FrameworkReferences.Value,
            projectReferences: [new ProjectReference(lib.Id)],
            analyzerReferences: [new InMemoryGeneratorReference(new ReferenceKindRecorder())]));
        Assert.That(workspace.TryApplyChanges(solution));

        var libCompilation = await workspace.CurrentSolution.GetProject(lib.Id)!.GetCompilationAsync();
        Assert.That(libCompilation!.Assembly.GetAttributes().Select(static a => a.AttributeClass?.Name), Does.Contain("MinimalOpenApiContractsAttribute"), "the library's generator ran");

        var appCompilation = await workspace.CurrentSolution.GetProject(appId)!.GetCompilationAsync();
        var libReference = appCompilation!.References.Single(IsLib);

        TestContext.Out.WriteLine($"App compilation references Lib as: {libReference.GetType().Name} (Display '{libReference.Display}', FilePath '{(libReference as PortableExecutableReference)?.FilePath}')");
        TestContext.Out.WriteLine("The pre-compilation phase saw: " + string.Join(" | ", ReferenceKindRecorder.Seen));
        TestContext.Out.WriteLine("It read: " + string.Join(" | ", ReferenceKindRecorder.Contracts.Select(static c => $"{c.SpecName} {c.ContractsNamespace} [{string.Join(", ", c.MappedTypes.Select(static m => $"{m.Schema}={m.Facts.TypeName}"))}] via {c.ReferenceKind}")));

        Assert.That(ReferenceKindRecorder.Contracts.Select(static c => (c.SpecName, c.ContractsNamespace)), Is.EqualTo(new[] { ("Shop", "Lib.Shop.Contracts") }));
        Assert.That(ReferenceKindRecorder.Contracts.Single().MappedTypes.Single().Facts.TypeName, Is.EqualTo("global::Model.Money"));
    }

    /// <summary>The reference to the Lib project, whatever its kind (not framework assemblies such as System.Private.CoreLib).</summary>
    private static bool IsLib(MetadataReference reference)
        => reference switch
        {
            CompilationReference compilation => compilation.Compilation.AssemblyName == "Lib",
            PortableExecutableReference pe => Path.GetFileNameWithoutExtension(pe.FilePath ?? pe.Display ?? string.Empty) == "Lib" || pe.Display == "Lib",
            _ => false,
        };

    /// <summary>Records which kind of reference the pre-compilation phase receives for <c>Lib</c>, and what it read.</summary>
    [Generator(LanguageNames.CSharp)]
    private sealed class ReferenceKindRecorder : IIncrementalGenerator
    {
        public static List<string> Seen = [];
        public static List<ReferencedContractsFacts> Contracts = [];

        public static void Reset()
        {
            Seen = [];
            Contracts = [];
        }

        public void Initialize(IncrementalGeneratorInitializationContext context)
            => context.RegisterPreCompilationSourceOutput(context.MetadataReferencesProvider.Collect(), static (spc, all) =>
            {
                foreach (var reference in all.Where(IsLib))
                {
                    Seen.Add($"{reference.GetType().Name}: Display='{reference.Display}', FilePath='{(reference as PortableExecutableReference)?.FilePath}'");
                }

                Contracts.AddRange(all.SelectMany(reference => PreCompilationMetadata.ReadContracts(reference, all)));
                spc.AddSource("Recorded.g.cs", "// recorded");
            });
    }

    /// <summary>An analyzer reference over generator instances, for an in-memory workspace.</summary>
    private sealed class InMemoryGeneratorReference(IIncrementalGenerator generator) : AnalyzerReference
    {
        public override string? FullPath => null;

        public override object Id => generator.GetType();

        public override string Display => generator.GetType().Name;

        public override ImmutableArray<DiagnosticAnalyzer> GetAnalyzersForAllLanguages() => [];

        public override ImmutableArray<DiagnosticAnalyzer> GetAnalyzers(string language) => [];

        public override ImmutableArray<ISourceGenerator> GetGeneratorsForAllLanguages() => [generator.AsSourceGenerator()];

        public override ImmutableArray<ISourceGenerator> GetGenerators(string language) => [generator.AsSourceGenerator()];
    }
}