using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Reflection.PortableExecutable;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace AotProbe.DecompositionSpike;

/// <summary>
/// Runs the production MinimalOpenAPI generator in memory, with the item metadata its MSBuild targets
/// would pass, so the spike compares prototypes against real generator output.
/// </summary>
internal static class MoaHarness
{
    /// <summary>C# preview with the target framework symbols the SDK defines (MinimalOpenAPI's union polyfill is <c>#if NET10_0</c>).</summary>
    public static readonly CSharpParseOptions ParseOptions = new(
        LanguageVersion.Preview,
        preprocessorSymbols: ["NET", $"NET{Environment.Version.Major}_0", .. Enumerable.Range(5, Environment.Version.Major - 4).Select(static v => $"NET{v}_0_OR_GREATER")]);

    /// <summary>The .NET and ASP.NET Core shared frameworks, System.Text.Json and the MinimalOpenAPI runtime.</summary>
    public static readonly Lazy<ImmutableArray<MetadataReference>> FrameworkReferences = new(static () =>
    {
        var aspNetCore = Path.GetDirectoryName(typeof(Microsoft.AspNetCore.Http.IResult).Assembly.Location)!;
        return ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Concat(Directory.GetFiles(aspNetCore, "*.dll"))
            .Append(typeof(MinimalOpenAPI.ServiceCollectionExtensions).Assembly.Location)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(IsManagedAssembly)
            .GroupBy(static path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
            .Select(static group => (MetadataReference)MetadataReference.CreateFromFile(group.First()))
            .ToImmutableArray();
    });

    public static CSharpCompilation Compilation(string assemblyName, IEnumerable<MetadataReference>? references, params string[] sources)
        => CSharpCompilation.Create(
            assemblyName,
            sources.Select(static source => CSharpSyntaxTree.ParseText(source, ParseOptions)),
            FrameworkReferences.Value.AddRange(references ?? []),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    /// <summary>An <c>&lt;OpenApi&gt;</c> item.</summary>
    public static Item OpenApi(string path, string content, string specName, string? generate = null)
        => new(path, content, new Dictionary<string, string>
        {
            ["build_metadata.AdditionalFiles.MinimalOpenApiFile"] = "true",
            ["build_metadata.AdditionalFiles.MinimalOpenApiFileIdentity"] = path,
            ["build_metadata.AdditionalFiles.MinimalOpenApiNamespace"] = specName,
            ["build_metadata.AdditionalFiles.MinimalOpenApiSchemaId"] = "1",
            ["build_metadata.AdditionalFiles.MinimalOpenApiGenerate"] = generate ?? string.Empty,
        });

    /// <summary>A <c>&lt;MinimalOpenApiType&gt;</c> item.</summary>
    public static Item TypeMapping(string openApiFile, string include, string clrType)
        => new($"/types/{include}-{Guid.NewGuid():N}.txt", string.Empty, new Dictionary<string, string>
        {
            ["build_metadata.AdditionalFiles.MinimalOpenApiType"] = "true",
            ["build_metadata.AdditionalFiles.MinimalOpenApiTypeOpenApiFile"] = openApiFile,
            ["build_metadata.AdditionalFiles.MinimalOpenApiTypeInclude"] = include,
            ["build_metadata.AdditionalFiles.MinimalOpenApiTypeClrType"] = clrType,
        });

    /// <summary>A driver over the production generator plus <paramref name="extra"/> generators.</summary>
    public static GeneratorDriver Driver(IEnumerable<Item> items, string rootNamespace, string outputType = "Library", params IIncrementalGenerator[] extra)
        => CSharpGeneratorDriver.Create(
            new[] { new MinimalOpenAPI.Generator.MinimalOpenApiGenerator().AsSourceGenerator() }
                .Concat(extra.Select(static g => g.AsSourceGenerator())),
            items,
            ParseOptions,
            new OptionsProvider(rootNamespace, outputType),
            new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

    /// <summary>Runs the production generator and returns the output compilation and diagnostics.</summary>
    public static (Compilation Output, ImmutableArray<Diagnostic> Diagnostics, GeneratorDriverRunResult Result) Run(
        CSharpCompilation compilation, IEnumerable<Item> items, string outputType = "Library", params IIncrementalGenerator[] extra)
    {
        var driver = Driver(items, compilation.AssemblyName!, outputType, extra)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        return (output, diagnostics, driver.GetRunResult());
    }

    public static IEnumerable<string> Errors(Compilation compilation)
        => compilation.GetDiagnostics()
            .Where(static d => d.Severity == DiagnosticSeverity.Error)
            .Select(static d => d.ToString());

    /// <summary>The generated sources of the production generator, keyed by hint name.</summary>
    public static IReadOnlyDictionary<string, string> MoaSources(GeneratorDriverRunResult result)
        => result.Results
            .Single(static r => r.Generator.GetGeneratorType() == typeof(MinimalOpenAPI.Generator.MinimalOpenApiGenerator))
            .GeneratedSources
            .ToDictionary(static s => s.HintName, static s => s.SourceText.ToString(), StringComparer.Ordinal);

    private static bool IsManagedAssembly(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new PEReader(stream);
        return reader.HasMetadata;
    }

    public sealed class Item(string path, string content, IReadOnlyDictionary<string, string> metadata) : AdditionalText
    {
        public override string Path { get; } = path;

        public IReadOnlyDictionary<string, string> Metadata { get; } = metadata;

        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(content);
    }

    private sealed class OptionsProvider(string rootNamespace, string outputType) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new Options(new Dictionary<string, string>
        {
            ["build_property.RootNamespace"] = rootNamespace,
            ["build_property.OutputType"] = outputType,
        });

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => Options.Empty;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile)
            => textFile is Item item ? new Options(item.Metadata) : Options.Empty;
    }

    private sealed class Options(IReadOnlyDictionary<string, string> values) : AnalyzerConfigOptions
    {
        public static readonly Options Empty = new(new Dictionary<string, string>());

        public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value)
        {
            if (values.TryGetValue(key, out var found))
            {
                value = found;
                return true;
            }

            value = null;
            return false;
        }

        public override IEnumerable<string> Keys => values.Keys;
    }
}