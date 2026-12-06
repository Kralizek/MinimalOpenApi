using System.Collections.Immutable;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using MinimalOpenAPI.Generator;

namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// Helpers for running the source generator in tests.
/// </summary>
internal static class GeneratorTestHelper
{
    private static readonly string AdditionalFilesMetadataKey = "build_metadata.AdditionalFiles.MinimalOpenApiFile";
    private static readonly string NamespaceMetadataKey = "build_metadata.AdditionalFiles.MinimalOpenApiNamespace";
    private static readonly string SchemaIdMetadataKey = "build_metadata.AdditionalFiles.MinimalOpenApiSchemaId";
    private static readonly string PublishAsMetadataKey = "build_metadata.AdditionalFiles.MinimalOpenApiPublishAs";
    private static readonly string DisplayNameMetadataKey = "build_metadata.AdditionalFiles.MinimalOpenApiDisplayName";
    private static readonly string DisplayVersionMetadataKey = "build_metadata.AdditionalFiles.MinimalOpenApiDisplayVersion";
    private static readonly string ReadWriteSchemaHandlingMetadataKey = "build_metadata.AdditionalFiles.MinimalOpenApiReadWriteSchemaHandling";
    private static readonly string RootNamespaceKey = "build_property.RootNamespace";

    /// <summary>
    /// Runs the generator with the given user source and additional files.
    /// </summary>
    /// <param name="userSource">C# source code representing user-written handler implementations.</param>
    /// <param name="additionalFiles">OpenAPI spec files to pass as AdditionalTexts.</param>
    /// <param name="rootNamespace">The root namespace to use (defaults to "TestProject").</param>
    /// <param name="specNameOverride">
    /// When non-null, simulates the <c>Namespace</c> MSBuild metadata attribute on all provided
    /// OpenAPI files, so the generator uses this value as the spec name instead of deriving it
    /// from the file name.
    /// </param>
    /// <param name="schemaId">
    /// When non-null, simulates the <c>MinimalOpenApiSchemaId</c> MSBuild metadata on all provided
    /// OpenAPI files (the stable hash of the source file's full path computed by the targets).
    /// </param>
    /// <param name="publishAs">Optional explicit HTTP path metadata.</param>
    /// <param name="displayName">Optional display name metadata.</param>
    /// <param name="displayVersion">Optional display version metadata.</param>
    /// <param name="globalProperties">
    /// MSBuild properties exposed to the generator, keyed by property name (e.g. <c>OutputType</c>).
    /// </param>
    /// <param name="itemMetadata">
    /// Compiler-visible metadata applied to every OpenAPI file, keyed by metadata name
    /// (e.g. <c>MinimalOpenApiGenerate</c>).
    /// </param>
    /// <param name="includeJsonUnionReference">Whether the consumer compilation references the System.Text.Json union API.</param>
    /// <param name="preprocessorSymbols">The target framework's preprocessor symbols (for example <c>NET11_0_OR_GREATER</c>).</param>
    public static (GeneratorDriverRunResult Result, Compilation OutputCompilation) RunGenerator(
        string userSource,
        IEnumerable<(string FileName, string Content)> additionalFiles,
        string rootNamespace = "TestProject",
        string? specNameOverride = null,
        IReadOnlyDictionary<string, string>? specNameOverridesByFilePath = null,
        string? schemaId = null,
        string? publishAs = null,
        string? displayName = null,
        string? displayVersion = null,
        string? readWriteSchemaHandling = null,
        IReadOnlyDictionary<string, string>? globalExclusionsByFile = null,
        IReadOnlyList<(string? OpenApiFile, string? Include, string? IncludeStatusCodes, string? ExcludeStatusCodes)>? handlers = null,
        IEnumerable<MetadataReference>? additionalReferences = null,
        IReadOnlyDictionary<string, string>? globalProperties = null,
        IReadOnlyDictionary<string, string>? itemMetadata = null,
        IReadOnlyList<(string? OpenApiFile, string? Include, string? ClrType)>? typeMappings = null,
        bool includeJsonUnionReference = false,
        IEnumerable<string>? preprocessorSymbols = null)
    {
        var (driver, compilation) = CreateDriver(
            userSource, additionalFiles, rootNamespace, specNameOverride, specNameOverridesByFilePath, schemaId, publishAs,
            displayName, displayVersion, readWriteSchemaHandling, globalExclusionsByFile, handlers, additionalReferences,
            globalProperties, itemMetadata, typeMappings, includeJsonUnionReference, preprocessorSymbols: preprocessorSymbols);

        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out _);
        return (driver.GetRunResult(), outputCompilation);
    }

    /// <summary>
    /// Creates the generator driver and input compilation that <see cref="RunGenerator"/> runs, for tests that
    /// run it themselves: with other generators, step tracking or several runs.
    /// </summary>
    public static (GeneratorDriver Driver, Compilation Compilation) CreateDriver(
        string userSource,
        IEnumerable<(string FileName, string Content)> additionalFiles,
        string rootNamespace = "TestProject",
        string? specNameOverride = null,
        IReadOnlyDictionary<string, string>? specNameOverridesByFilePath = null,
        string? schemaId = null,
        string? publishAs = null,
        string? displayName = null,
        string? displayVersion = null,
        string? readWriteSchemaHandling = null,
        IReadOnlyDictionary<string, string>? globalExclusionsByFile = null,
        IReadOnlyList<(string? OpenApiFile, string? Include, string? IncludeStatusCodes, string? ExcludeStatusCodes)>? handlers = null,
        IEnumerable<MetadataReference>? additionalReferences = null,
        IReadOnlyDictionary<string, string>? globalProperties = null,
        IReadOnlyDictionary<string, string>? itemMetadata = null,
        IReadOnlyList<(string? OpenApiFile, string? Include, string? ClrType)>? typeMappings = null,
        bool includeJsonUnionReference = false,
        IEnumerable<IIncrementalGenerator>? additionalGenerators = null,
        bool trackIncrementalSteps = false,
        IEnumerable<string>? preprocessorSymbols = null)
    {
        // The target framework's symbols (for example NET10_0_OR_GREATER), as the SDK defines them.
        var parseOptions = CSharpParseOptions.Default.WithPreprocessorSymbols(preprocessorSymbols ?? []);
        // Create a minimal compilation for the generator
        var references = new List<MetadataReference>
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Task).Assembly.Location),
        };

        // Add System.Runtime
        var systemRuntime = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(a => a.GetName().Name == "System.Runtime");
        if (systemRuntime is not null)
            references.Add(MetadataReference.CreateFromFile(systemRuntime.Location));

        if (additionalReferences is not null)
            references.AddRange(additionalReferences);
        if (includeJsonUnionReference)
            references.Add(MetadataReference.CreateFromFile(typeof(System.Text.Json.Serialization.JsonUnionAttribute).Assembly.Location));

        var compilation = CSharpCompilation.Create(
            assemblyName: rootNamespace,
            syntaxTrees: [CSharpSyntaxTree.ParseText(userSource, parseOptions)],
            references: references,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var generator = new MinimalOpenApiGenerator();

        var additionalTexts = additionalFiles
            .Select(f => (AdditionalText)new TestAdditionalText(f.FileName, f.Content))
            .Concat((handlers ?? []).Select((_, i) => (AdditionalText)new TestAdditionalText($"handler-{i}.txt", "")))
            .ToImmutableArray();

        // <MinimalOpenApiType> items, forwarded by the targets as empty additional files with metadata.
        var typeTexts = (typeMappings ?? [])
            .Select((mapping, i) => (Text: (AdditionalText)new TestAdditionalText($"type-{i}.txt", ""), Mapping: mapping))
            .ToList();
        var extraMetadata = typeTexts.ToDictionary(
            t => t.Text,
            t => (IReadOnlyDictionary<string, string>)new Dictionary<string, string>
            {
                ["build_metadata.AdditionalFiles.MinimalOpenApiType"] = "true",
                ["build_metadata.AdditionalFiles.MinimalOpenApiTypeOpenApiFile"] = t.Mapping.OpenApiFile ?? "",
                ["build_metadata.AdditionalFiles.MinimalOpenApiTypeInclude"] = t.Mapping.Include ?? "",
                ["build_metadata.AdditionalFiles.MinimalOpenApiTypeClrType"] = t.Mapping.ClrType ?? "",
            });

        var optionsProvider = new TestAnalyzerConfigOptionsProvider(
            additionalTexts.ToArray(),
            rootNamespace,
            AdditionalFilesMetadataKey,
            NamespaceMetadataKey,
            SchemaIdMetadataKey,
            PublishAsMetadataKey,
            DisplayNameMetadataKey,
            DisplayVersionMetadataKey,
            ReadWriteSchemaHandlingMetadataKey,
            RootNamespaceKey,
            specNameOverride,
            specNameOverridesByFilePath,
            schemaId,
            publishAs,
            displayName,
            displayVersion,
            readWriteSchemaHandling,
            globalExclusionsByFile,
            handlers,
            globalProperties,
            itemMetadata,
            extraMetadata);

        var generators = new[] { generator.AsSourceGenerator() }
            .Concat((additionalGenerators ?? []).Select(g => g.AsSourceGenerator()));
        var driver = CSharpGeneratorDriver
            .Create(
                generators,
                parseOptions: parseOptions,
                driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalSteps))
            .AddAdditionalTexts(additionalTexts.AddRange(typeTexts.Select(t => t.Text)))
            .WithUpdatedAnalyzerConfigOptions(optionsProvider);

        return (driver, compilation);
    }

    /// <summary>
    /// Compiles <paramref name="outputCompilation"/> (user source plus generated sources) against the
    /// .NET and ASP.NET Core shared frameworks and returns its errors. The compilation has no global
    /// or implicit usings, so generated sources must be self-contained, as in a class library.
    /// </summary>
    public static IReadOnlyList<Diagnostic> GetCompilationErrors(Compilation outputCompilation)
        => WithFrameworkReferences(outputCompilation)
            .GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();

    /// <summary>The .NET and ASP.NET Core shared frameworks of the test run, as metadata references.</summary>
    public static IReadOnlyList<MetadataReference> FrameworkReferences => FrameworkReferenceList.Value;

    private static readonly Lazy<MetadataReference[]> FrameworkReferenceList = new(() =>
    {
        var frameworkPath = Path.GetDirectoryName(typeof(Microsoft.AspNetCore.Http.IResult).Assembly.Location)!;
        return ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Concat(Directory.GetFiles(frameworkPath, "*.dll"))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(IsManagedAssembly)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToArray();
    });

    /// <summary>
    /// Replaces the references of <paramref name="compilation"/> with the .NET and ASP.NET Core
    /// shared frameworks, so generated sources can be compiled and emitted.
    /// </summary>
    public static Compilation WithFrameworkReferences(Compilation compilation, params MetadataReference[] additionalReferences)
        => WithFrameworkReferences(compilation, (IEnumerable<MetadataReference>)additionalReferences);

    /// <summary>
    /// Replaces the references of <paramref name="compilation"/> with the .NET and ASP.NET Core shared frameworks
    /// plus <paramref name="additionalReferences"/>, so generated sources can be compiled and emitted.
    /// </summary>
    public static Compilation WithFrameworkReferences(Compilation compilation, IEnumerable<MetadataReference> additionalReferences)
    {
        var references = FrameworkReferences.Concat(additionalReferences);

#if PRECOMPILATION
        // The two-phase orchestration emits a JsonSerializerContext per document for the System.Text.Json source
        // generator, which a real build runs on the same compilation. Run it here too, so the generated contexts
        // are implemented as in a build.
        var withReferences = compilation.WithReferences(references);
        CSharpGeneratorDriver.Create(SystemTextJsonSourceGenerator.Value)
            .WithUpdatedParseOptions((CSharpParseOptions)withReferences.SyntaxTrees.FirstOrDefault()?.Options! ?? CSharpParseOptions.Default)
            .RunGeneratorsAndUpdateCompilation(withReferences, out var withJsonMetadata, out _);
        return withJsonMetadata;
#else
        return compilation.WithReferences(references);
#endif
    }

#if PRECOMPILATION
    /// <summary>
    /// The System.Text.Json source generator of the newest installed .NET targeting pack (the runtime's own
    /// directory is <c>shared/Microsoft.NETCore.App/{version}</c> under the dotnet root).
    /// </summary>
    private static readonly Lazy<ISourceGenerator> SystemTextJsonSourceGenerator = new(() =>
    {
        var dotnetRoot = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "..", "..", ".."));
        var path = Directory.GetDirectories(Path.Combine(dotnetRoot, "packs", "Microsoft.NETCore.App.Ref"))
            .Select(directory => Path.Combine(directory, "analyzers", "dotnet", "cs", "System.Text.Json.SourceGeneration.dll"))
            .Where(File.Exists)
            .OrderByDescending(file => Version.TryParse(Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(file))))!)?.Split('-')[0], out var v) ? v : new Version())
            .FirstOrDefault()
            ?? throw new InvalidOperationException($"No System.Text.Json source generator found under {dotnetRoot}/packs/Microsoft.NETCore.App.Ref.");
        var generatorType = System.Reflection.Assembly.LoadFrom(path).GetTypes()
            .Single(t => typeof(IIncrementalGenerator).IsAssignableFrom(t) && t.GetCustomAttributes(typeof(GeneratorAttribute), false).Length > 0);
        return ((IIncrementalGenerator)Activator.CreateInstance(generatorType)!).AsSourceGenerator();
    });
#endif

    // The shared framework folder can contain native libraries (for example the Windows-only
    // aspnetcorev2_inprocess.dll IIS module) that cannot be used as metadata references.
    private static bool IsManagedAssembly(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new System.Reflection.PortableExecutable.PEReader(stream);
        return reader.HasMetadata;
    }

    public static string GetGeneratedSource(GeneratorDriverRunResult result, string hintNameSuffix)
    {
        var source = result.GeneratedTrees
            .FirstOrDefault(t => t.FilePath.EndsWith(hintNameSuffix, StringComparison.OrdinalIgnoreCase));

        Assert.That(source, Is.Not.Null, $"Generated file ending with '{hintNameSuffix}' should exist");
        return source!.GetText().ToString();
    }
}