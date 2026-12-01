using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace AotProbe.DecompositionSpike;

/// <summary>Builds compilations and generator drivers in memory.</summary>
internal static class Harness
{
    public static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Preview);

    private static readonly Lazy<ImmutableArray<MetadataReference>> FrameworkReferences = new(static () =>
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(static path => Path.GetFileName(path).StartsWith("System.", StringComparison.Ordinal)
                                  || Path.GetFileName(path) is "netstandard.dll" or "mscorlib.dll")
            .Select(static path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToImmutableArray());

    public static CSharpCompilation Compilation(string assemblyName, IEnumerable<MetadataReference>? references = null, params string[] sources)
        => CSharpCompilation.Create(
            assemblyName,
            sources.Select(static source => CSharpSyntaxTree.ParseText(source, ParseOptions)),
            FrameworkReferences.Value.AddRange(references ?? []),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    public static GeneratorDriver Driver(IEnumerable<IIncrementalGenerator> generators, IEnumerable<AdditionalText> additionalTexts, string rootNamespace)
        => CSharpGeneratorDriver.Create(
            generators.Select(static g => g.AsSourceGenerator()),
            additionalTexts,
            ParseOptions,
            new OptionsProvider(rootNamespace),
            new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

    public static SpecFile Spec(string name, string generate, string content) => new($"/specs/{name}.spec", generate, content);

    /// <summary>System.Text.Json's source generator, as shipped in the .NET 11 targeting pack.</summary>
    public static IIncrementalGenerator JsonSourceGenerator()
    {
        var dotnetRoot = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(typeof(object).Assembly.Location))))!;
        var path = Directory.GetFiles(Path.Combine(dotnetRoot, "packs", "Microsoft.NETCore.App.Ref"), "System.Text.Json.SourceGeneration.dll", SearchOption.AllDirectories)
            .Where(static p => p.Contains($"{Path.DirectorySeparatorChar}11.", StringComparison.Ordinal) && !p.Contains("roslyn3", StringComparison.Ordinal))
            .OrderByDescending(static p => p, StringComparer.Ordinal)
            .First();
        var type = LoadGeneratorTypes(Assembly.LoadFrom(path)).Single(static t => t.Name == "JsonSourceGenerator");
        return (IIncrementalGenerator)Activator.CreateInstance(type)!;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Test-only reflection over a generator assembly.")]
    private static IEnumerable<Type> LoadGeneratorTypes(Assembly assembly)
        => assembly.GetTypes().Where(static t => typeof(IIncrementalGenerator).IsAssignableFrom(t) && !t.IsAbstract);

    public sealed class SpecFile(string path, string generate, string content) : AdditionalText
    {
        public override string Path { get; } = path;

        public string Generate { get; } = generate;

        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(content);
    }

    private sealed class OptionsProvider(string rootNamespace) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new Options(new() { ["build_property.RootNamespace"] = rootNamespace });

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => new Options([]);

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile)
            => new Options(textFile is SpecFile spec ? new() { ["build_metadata.AdditionalFiles.SpikeGenerate"] = spec.Generate } : []);
    }

    private sealed class Options(Dictionary<string, string> values) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value) => values.TryGetValue(key, out value);

        public override IEnumerable<string> Keys => values.Keys;
    }
}