using System.Collections.Immutable;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using NUnit.Framework;

namespace AotProbe.DecompositionSpike;

/// <summary>
/// Establishes how a generator split into a pre-compilation phase and a regular phase behaves, as the
/// basis for decomposing MinimalOpenAPI's generator (#128). Each test pins down one compiler behavior.
/// </summary>
[TestFixture]
[NonParallelizable] // The spike generator counts its runs in static fields.
public sealed class DecompositionSpikeTests
{
    private const string Handler = """
        namespace App;
        public sealed class PingHandler : App.Shop.Endpoints.PingEndpointBase
        {
            public override App.Shop.Contracts.Pong Handle() => new() { Message = "pong" };
        }
        """;

    [SetUp]
    public void ResetCounters() => SpikeGenerator.ResetCounters();

    /// <summary>Which incremental inputs a pre-compilation output may depend on.</summary>
    [TestCase("AdditionalTexts", true)]
    [TestCase("AnalyzerConfigOptions", true)]
    [TestCase("ParseOptions", true)]
    [TestCase("MetadataReferences", true)]
    [TestCase("Compilation", false)]
    public void Pre_compilation_inputs(string input, bool allowed)
    {
        var generator = new InputProbeGenerator(input);
        var driver = Harness.Driver([generator], [Harness.Spec("Shop", "", "Ping Pong")], "App")
            .RunGeneratorsAndUpdateCompilation(Harness.Compilation("App"), out var output, out var diagnostics);

        var result = driver.GetRunResult().Results.Single();
        TestContext.Out.WriteLine($"{input}: exception={result.Exception?.GetType().Name} {result.Exception?.Message}; sources={result.GeneratedSources.Length}; diagnostics={string.Join(" | ", diagnostics)}");
        Assert.That(output.GetTypeByMetadataName("Probe.Input") is not null, Is.EqualTo(allowed));
    }

    /// <summary>
    /// One generator, both phases: handler bases come from the pre-compilation phase, so user handlers
    /// derive from real symbols of this assembly, and the regular phase discovers and registers them.
    /// </summary>
    [Test]
    public void Regular_phase_discovers_handlers_of_pre_compilation_bases()
    {
        Harness.Driver([new SpikeGenerator(), Harness.JsonSourceGenerator()], [Harness.Spec("Shop", "", "Ping Pong")], "App")
            .RunGeneratorsAndUpdateCompilation(Harness.Compilation("App", null, Handler), out var output, out var diagnostics);

        Assert.Multiple(() =>
        {
            Assert.That(Errors(output), Is.Empty);
            Assert.That(diagnostics.Select(static d => d.GetMessage()), Has.One.EqualTo("Document 'Shop' has 1 handler(s); base resolved as Class in this assembly"));
            Assert.That(output.SyntaxTrees.Any(static t => t.ToString().Contains("\"App.PingHandler\"", StringComparison.Ordinal)), "registration lists the handler");
        });
    }

    /// <summary>
    /// Generate="Endpoints": the pre-compilation phase cannot use the compilation, but it can read the
    /// contracts assembly attribute from a referenced file (as on the command line).
    /// </summary>
    [Test]
    public void Endpoints_layer_reads_referenced_contracts_from_the_reference_file()
    {
        var contractsPath = EmitContracts();

        Harness.Driver([new SpikeGenerator(), Harness.JsonSourceGenerator()], [Harness.Spec("Shop", "Endpoints", "Ping Pong")], "App")
            .RunGeneratorsAndUpdateCompilation(
                Harness.Compilation("App", [MetadataReference.CreateFromFile(contractsPath)], Handler.Replace("App.Shop.Contracts", "Lib.Shop.Contracts", StringComparison.Ordinal)),
                out var output,
                out var diagnostics);

        Assert.Multiple(() =>
        {
            Assert.That(Errors(output), Is.Empty);
            Assert.That(diagnostics.Select(static d => d.Id), Does.Not.Contain("SPK002"));
            Assert.That(output.GetTypeByMetadataName("App.Shop.Endpoints.PingEndpointBase"), Is.Not.Null);
        });
    }

    /// <summary>
    /// An in-memory project reference (how IDEs pass project-to-project references) has no file, so the
    /// pre-compilation phase cannot see its contracts.
    /// </summary>
    [Test]
    public void Endpoints_layer_cannot_read_a_compilation_reference()
    {
        var contracts = ContractsCompilation(out _);

        Harness.Driver([new SpikeGenerator()], [Harness.Spec("Shop", "Endpoints", "Ping Pong")], "App")
            .RunGeneratorsAndUpdateCompilation(
                Harness.Compilation("App", [contracts.ToMetadataReference()]),
                out var output,
                out var diagnostics);

        Assert.Multiple(() =>
        {
            Assert.That(diagnostics.Select(static d => d.Id), Does.Contain("SPK002"));
            Assert.That(output.GetTypeByMetadataName("App.Shop.Endpoints.PingEndpointBase"), Is.Null);
        });
    }

    /// <summary>Editing user code reruns neither parsing nor the pre-compilation phase; editing the document does.</summary>
    [Test]
    public void Pre_compilation_phase_is_incremental()
    {
        var spec = Harness.Spec("Shop", "", "Ping Pong");
        var compilation = Harness.Compilation("App", null, Handler);
        var driver = Harness.Driver([new SpikeGenerator()], [spec], "App").RunGenerators(compilation);
        var (parses, preCompilation, regular) = (SpikeGenerator.ParseRuns, SpikeGenerator.PreCompilationRuns, SpikeGenerator.RegularRuns);

        // User code changes: a new class (so the discovered classes change).
        driver = driver.RunGenerators(compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText("namespace App; public sealed class Other : System.Exception;", Harness.ParseOptions)));
        Assert.Multiple(() =>
        {
            Assert.That(SpikeGenerator.ParseRuns, Is.EqualTo(parses), "parsing");
            Assert.That(SpikeGenerator.PreCompilationRuns, Is.EqualTo(preCompilation), "pre-compilation phase");
            Assert.That(SpikeGenerator.RegularRuns, Is.EqualTo(regular + 1), "regular phase");
        });

        // The document changes.
        driver.ReplaceAdditionalText(spec, Harness.Spec("Shop", "", "Ping Pong\nPeek Pong"))
            .RunGenerators(compilation);
        Assert.That(SpikeGenerator.PreCompilationRuns, Is.EqualTo(preCompilation + 1));
    }

    /// <summary>A pre-compilation action cannot report diagnostics; an exception in it surfaces as CS8785.</summary>
    [Test]
    public void Pre_compilation_failure_is_reported_by_the_compiler()
    {
        Harness.Driver([new InputProbeGenerator("Throw")], [Harness.Spec("Shop", "", "Ping Pong")], "App")
            .RunGeneratorsAndUpdateCompilation(Harness.Compilation("App"), out _, out var diagnostics);

        TestContext.Out.WriteLine(string.Join(Environment.NewLine, diagnostics));
        Assert.That(diagnostics.Select(static d => d.Id), Does.Contain("CS8785"));
    }

    /// <summary>
    /// Automatic JSON metadata: the System.Text.Json generator implements a context that only the
    /// pre-compilation phase declares, and the metadata serializes the generated contract.
    /// </summary>
    [Test]
    public void Json_source_generator_implements_a_pre_compilation_context()
    {
        var driver = Harness.Driver([new SpikeGenerator(), Harness.JsonSourceGenerator()], [Harness.Spec("Shop", "", "Ping Pong")], "App")
            .RunGeneratorsAndUpdateCompilation(Harness.Compilation("App", null, Handler), out var output, out var diagnostics);

        var jsonSources = driver.GetRunResult().Results.Single(static r => r.Generator.GetGeneratorType().Name == "JsonSourceGenerator").GeneratedSources;
        TestContext.Out.WriteLine(string.Join(", ", jsonSources.Select(static s => s.HintName)));
        Assert.Multiple(() =>
        {
            Assert.That(Errors(output), Is.Empty);
            Assert.That(diagnostics.Where(static d => d.Id.StartsWith("SYSLIB", StringComparison.Ordinal)), Is.Empty);
            Assert.That(jsonSources.Select(static s => s.HintName), Does.Contain("ShopJsonContext.Pong.g.cs"));
        });

        using var stream = new MemoryStream();
        Assert.That(output.Emit(stream).Success);
        var assembly = Assembly.Load(stream.ToArray());
        var context = assembly.GetType("App.Shop.Endpoints.ShopJsonContext")!.GetProperty("Default")!.GetValue(null)!;
        var typeInfo = (JsonTypeInfo)context.GetType().GetProperty("Pong")!.GetValue(context)!;
        var pong = Activator.CreateInstance(assembly.GetType("App.Shop.Contracts.Pong")!)!;
        pong.GetType().GetProperty("Message")!.SetValue(pong, "hi");
        Assert.That(JsonSerializer.Serialize(pong, typeInfo), Is.EqualTo("""{"message":"hi"}"""));
    }

    private static CSharpCompilation ContractsCompilation(out ImmutableArray<Diagnostic> diagnostics)
    {
        Harness.Driver([new SpikeGenerator()], [Harness.Spec("Shop", "Contracts", "Ping Pong")], "Lib")
            .RunGeneratorsAndUpdateCompilation(Harness.Compilation("Lib"), out var output, out diagnostics);
        Assert.That(Errors(output), Is.Empty);
        return (CSharpCompilation)output;
    }

    private static string EmitContracts()
    {
        var contracts = ContractsCompilation(out _);
        var path = Path.Combine(Path.GetTempPath(), $"spike-contracts-{Guid.NewGuid():N}.dll");
        using (var file = File.Create(path))
        {
            Assert.That(contracts.Emit(file).Success);
        }

        return path;
    }

    private static IEnumerable<string> Errors(Compilation compilation)
        => compilation.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).Select(static d => d.ToString());

    /// <summary>A pre-compilation output that depends on one kind of input.</summary>
    private sealed class InputProbeGenerator(string input) : IIncrementalGenerator
    {
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            IncrementalValueProvider<string> value = input switch
            {
                "AdditionalTexts" or "Throw" => context.AdditionalTextsProvider.Collect().Select(static (files, _) => files.Length.ToString()),
                "AnalyzerConfigOptions" => context.AnalyzerConfigOptionsProvider.Select(static (o, _) => o.GlobalOptions.Keys.Count().ToString()),
                "ParseOptions" => context.ParseOptionsProvider.Select(static (o, _) => o.Language),
                "MetadataReferences" => context.MetadataReferencesProvider.Collect().Select(static (r, _) => r.Length.ToString()),
                "Compilation" => context.CompilationProvider.Select(static (c, _) => c.AssemblyName ?? string.Empty),
                _ => throw new ArgumentOutOfRangeException(nameof(input)),
            };

            var shouldThrow = input == "Throw";
            context.RegisterPreCompilationSourceOutput(value, (spc, v) =>
            {
                if (shouldThrow)
                {
                    throw new InvalidOperationException("pre-compilation failure");
                }

                spc.AddSource("Input.g.cs", $"namespace Probe; public static class Input {{ public const string Value = \"{v}\"; }}");
            });
        }
    }
}