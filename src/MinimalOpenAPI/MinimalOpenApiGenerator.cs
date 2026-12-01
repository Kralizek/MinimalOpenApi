using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

using MinimalOpenAPI.Abstractions.Models;
using MinimalOpenAPI.Generator.CodeGen;
using MinimalOpenAPI.Generator.Engine;

namespace MinimalOpenAPI.Generator;

/// <summary>
/// Roslyn incremental source generator that reads OpenAPI specification files and emits
/// strongly-typed DTOs, abstract handler base classes, endpoint configuration bases,
/// DI registration extensions and endpoint mapping extensions for use with ASP.NET Core
/// Minimal APIs.
/// </summary>
[Generator]
public sealed class MinimalOpenApiGenerator : IIncrementalGenerator
{
    private const string MetadataKey = "build_metadata.AdditionalFiles.MinimalOpenApiFile";
    private const string NamespaceMetadataKey = "build_metadata.AdditionalFiles.MinimalOpenApiNamespace";
    private const string SchemaIdMetadataKey = "build_metadata.AdditionalFiles.MinimalOpenApiSchemaId";
    private const string PublishAsMetadataKey = "build_metadata.AdditionalFiles.MinimalOpenApiPublishAs";
    private const string DisplayNameMetadataKey = "build_metadata.AdditionalFiles.MinimalOpenApiDisplayName";
    private const string DisplayVersionMetadataKey = "build_metadata.AdditionalFiles.MinimalOpenApiDisplayVersion";
    private const string ReadWriteSchemaHandlingMetadataKey = "build_metadata.AdditionalFiles.MinimalOpenApiReadWriteSchemaHandling";
    private const string GlobalExcludeMetadataKey = "build_metadata.AdditionalFiles.MinimalOpenApiExcludeStatusCodesFromHandlers";
    private const string OpenApiIdentityMetadataKey = "build_metadata.AdditionalFiles.MinimalOpenApiFileIdentity";
    private const string HandlerMetadataKey = "build_metadata.AdditionalFiles.MinimalOpenApiHandler";
    private const string HandlerOpenApiFileKey = "build_metadata.AdditionalFiles.MinimalOpenApiHandlerOpenApiFile";
    private const string HandlerIncludeKey = "build_metadata.AdditionalFiles.MinimalOpenApiHandlerInclude";
    private const string HandlerIncludeStatusCodesKey = "build_metadata.AdditionalFiles.MinimalOpenApiHandlerIncludeStatusCodes";
    private const string HandlerExcludeStatusCodesKey = "build_metadata.AdditionalFiles.MinimalOpenApiHandlerExcludeStatusCodes";
    private const string TypeMetadataKey = "build_metadata.AdditionalFiles.MinimalOpenApiType";
    private const string TypeOpenApiFileKey = "build_metadata.AdditionalFiles.MinimalOpenApiTypeOpenApiFile";
    private const string TypeIncludeKey = "build_metadata.AdditionalFiles.MinimalOpenApiTypeInclude";
    private const string TypeClrTypeKey = "build_metadata.AdditionalFiles.MinimalOpenApiTypeClrType";
    private const string RootNamespaceKey = "build_property.RootNamespace";
    private const string GenerateMetadataKey = "build_metadata.AdditionalFiles.MinimalOpenApiGenerate";
    private const string OutputTypeKey = "build_property.OutputType";
    private const string IsTestProjectKey = "build_property.IsTestProject";
    private const string UnionPolyfillsSource = """
        #nullable enable
        #if NET10_0
        namespace System.Runtime.CompilerServices
        {
            [global::System.AttributeUsage(global::System.AttributeTargets.Class | global::System.AttributeTargets.Struct, Inherited = false)]
            internal sealed class UnionAttribute : global::System.Attribute
            {
            }

            internal interface IUnion
            {
                object? Value { get; }
            }
        }
        #endif
        """;

    /// <summary>
    /// Registers the incremental generation pipeline with Roslyn.
    /// This is called once by the compiler host; do not call it directly.
    /// </summary>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // 1. Collect OpenAPI additional files
        var openApiFiles = context.AdditionalTextsProvider
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Where(pair =>
            {
                pair.Right.GetOptions(pair.Left).TryGetValue(MetadataKey, out var flag);
                return string.Equals(flag, "true", StringComparison.OrdinalIgnoreCase);
            })
            .Select((pair, ct) =>
            {
                var options = pair.Right.GetOptions(pair.Left);
                var content = pair.Left.GetText(ct)?.ToString() ?? string.Empty;
                return CreateOpenApiFileInput(content, pair.Left.Path, options);
            });

        var handlers = context.AdditionalTextsProvider
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Where(pair =>
            {
                pair.Right.GetOptions(pair.Left).TryGetValue(HandlerMetadataKey, out var flag);
                return string.Equals(flag, "true", StringComparison.OrdinalIgnoreCase);
            })
            .Select((pair, _) =>
            {
                var options = pair.Right.GetOptions(pair.Left);
                options.TryGetValue(HandlerOpenApiFileKey, out var openApiFile);
                options.TryGetValue(HandlerIncludeKey, out var include);
                options.TryGetValue(HandlerIncludeStatusCodesKey, out var includeStatusCodes);
                options.TryGetValue(HandlerExcludeStatusCodesKey, out var excludeStatusCodes);
                return new HandlerCustomization(openApiFile, include, includeStatusCodes, excludeStatusCodes);
            });

        // 1b. <MinimalOpenApiType> items, with ClrType resolved against this compilation and its references.
        var typeMappings = context.AdditionalTextsProvider
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Where(pair =>
            {
                pair.Right.GetOptions(pair.Left).TryGetValue(TypeMetadataKey, out var flag);
                return string.Equals(flag, "true", StringComparison.OrdinalIgnoreCase);
            })
            .Select((pair, _) =>
            {
                var options = pair.Right.GetOptions(pair.Left);
                options.TryGetValue(TypeOpenApiFileKey, out var openApiFile);
                options.TryGetValue(TypeIncludeKey, out var include);
                options.TryGetValue(TypeClrTypeKey, out var clrType);
                return new TypeMappingItem(openApiFile, include, clrType);
            })
            .Collect()
            .Combine(context.CompilationProvider)
            .Select(static (pair, ct) => ClrTypeMappingResolver.Resolve(pair.Left, pair.Right, ct));

        // 2. Get root namespace
        var rootNamespace = context.AnalyzerConfigOptionsProvider
            .Select((provider, _) =>
            {
                provider.GlobalOptions.TryGetValue(RootNamespaceKey, out var ns);
                return ns ?? "MinimalOpenAPI.Generated";
            });

        // 2a. What kind of project this is: libraries defer MOA001 to the referencing application.
        var projectKind = context.AnalyzerConfigOptionsProvider
            .Select(static (provider, _) =>
            {
                provider.GlobalOptions.TryGetValue(OutputTypeKey, out var outputType);
                provider.GlobalOptions.TryGetValue(IsTestProjectKey, out var isTestProject);
                return ProjectKind.From(outputType, isTestProject);
            });

        // 2b. Register documents declared in referenced assemblies (e.g. contract class libraries).
        // Independent of this project's own <OpenApi> items, so it also runs in hosts without any.
        var referencedEntryPoints = context.CompilationProvider
            .Select(static (compilation, ct) => ReferencedDocumentsGenerator.Collect(compilation, ct));
        context.RegisterSourceOutput(referencedEntryPoints.Combine(rootNamespace), static (spc, input) =>
        {
            var source = ReferencedDocumentsGenerator.Generate(input.Left, input.Right);
            if (source is not null)
                spc.AddSource(ReferencedDocumentsGenerator.HintName, source);
        });

        // 3. Parse OpenAPI documents — parser is selected via CanParse (format + optional version check)
        var parsedDocuments = openApiFiles
            .Combine(rootNamespace)
            .Select((pair, _) => OpenApiDocumentReader.ParseOpenApiFile(pair.Left, pair.Right));

        var duplicateSpecNames = openApiFiles
            .Collect()
            .Select((files, _) => OpenApiDocumentReader.CreateDuplicateSpecNameMap(files));

        // 4. Discover concrete class declarations in user code
        var classDeclarations = context.SyntaxProvider
            .CreateSyntaxProvider(
                predicate: static (node, _) =>
                    node is ClassDeclarationSyntax cls &&
                    cls.BaseList?.Types.Count > 0 &&
                    !cls.Modifiers.Any(m => m.ValueText == "abstract"),
                transform: static (ctx, ct) =>
                {
                    var cls = (ClassDeclarationSyntax)ctx.Node;
                    var symbol = ctx.SemanticModel.GetDeclaredSymbol(cls, ct) as INamedTypeSymbol;
                    if (symbol is null || symbol.IsAbstract) return null;

                    var baseTypes = new List<string>();
                    var referencedBases = new List<ReferencedBase>();
                    var thisAssembly = ctx.SemanticModel.Compilation.Assembly;
                    var baseType = symbol.BaseType;
                    while (baseType is not null)
                    {
                        // This project's own generated bases are not part of the compilation the generator
                        // sees, so they appear as error types or types of this assembly and are matched by
                        // name. Bases generated in referenced assemblies are real symbols carrying a marker.
                        if (baseType.TypeKind == TypeKind.Error
                            || SymbolEqualityComparer.Default.Equals(baseType.ContainingAssembly, thisAssembly))
                        {
                            baseTypes.Add(baseType.Name);
                        }
                        else if (GetGeneratedBaseKind(baseType) is { } isConfiguration)
                        {
                            referencedBases.Add(new ReferencedBase(
                                baseType.ToDisplayString(),
                                isConfiguration,
                                baseType.ContainingAssembly?.Name ?? string.Empty));
                        }

                        baseType = baseType.BaseType;
                    }

                    return new ClassInfo(
                        FullName: symbol.ToDisplayString(),
                        Name: symbol.Name,
                        BaseTypeNames: baseTypes,
                        ReferencedBases: referencedBases);
                })
            .Where(c => c is not null)
            .Select((c, _) => c!);

        // 4b. Register this project's implementations of bases generated in referenced assemblies
        // and check missing / duplicate implementations across assemblies.
        context.RegisterSourceOutput(
            classDeclarations.Collect().Combine(referencedEntryPoints).Combine(rootNamespace).Combine(projectKind),
            static (spc, input) =>
            {
                var implementations = input.Left.Left.Left
                    .SelectMany(c => c.ReferencedBases.Select(b => new ReferencedBaseImplementation(c.FullName, b)))
                    .ToList();
                ImplementationsGenerator.Execute(
                    spc,
                    implementations,
                    input.Left.Left.Right,
                    input.Left.Right,
                    input.Right.ReportsReferencedMissingHandlers);
            });

        var hasJsonUnionSupport = context.CompilationProvider.Select(static (compilation, _) =>
            compilation.GetTypeByMetadataName("System.Text.Json.Serialization.JsonUnionAttribute")
                ?.ContainingAssembly.Identity.Name == "System.Text.Json");

        // 5. Combine parsed docs with discovered classes and consumer capabilities
        var combined = parsedDocuments.Collect()
            .Combine(classDeclarations.Collect())
            .Combine(duplicateSpecNames)
            .Combine(handlers.Collect())
            .Combine(projectKind.Combine(referencedEntryPoints).Combine(typeMappings));

        // 6. Generate source files
        context.RegisterSourceOutput(combined.Combine(hasJsonUnionSupport), (spc, pair) =>
        {
            var (input, supportsJsonUnions) = pair;
            var isLibrary = input.Right.Left.Left.IsLibrary;
            var referenced = input.Right.Left.Right;
            var pipeline = input.Left;
            var documents = pipeline.Left.Left.Left;
            var classes = pipeline.Left.Left.Right.ToArray();
            var duplicates = pipeline.Left.Right;
            var output = new GenerationOutput();
            var resolved = DocumentGenerationEngine.ResolveHandlerResponses(output, documents, pipeline.Right);
            var mappedTypes = DocumentGenerationEngine.ResolveTypeMappings(output, documents, input.Right.Right);
            var needsUnionPolyfills = false;
            foreach (var document in documents)
            {
                needsUnionPolyfills |= GenerateDocument(output, document, classes, duplicates, resolved, isLibrary, referenced,
                    mappedTypes.TryGetValue(document.Path, out var mapped) ? mapped : DocumentGenerationEngine.NoMappedTypes,
                    supportsJsonUnions);
            }

            if (needsUnionPolyfills)
                output.AddSource("MinimalOpenApi/UnionPolyfills.g.cs", UnionPolyfillsSource);

            output.ApplyTo(spc);
        });
    }

    /// <summary>
    /// Generates every source of one document through the shared engine, in the order of the original
    /// single-pass generator: contracts marker, DTOs, handler and configuration bases, DI registration, entry
    /// point, endpoint mapping. Returns whether the document's DTOs include schema unions.
    /// </summary>
    private static bool GenerateDocument(
        GenerationOutput output,
        ParsedOpenApiFile parsed,
        ClassInfo[] classes,
        IReadOnlyDictionary<string, string[]> duplicatesBySpecName,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, List<OpenApiResponse>>> handlerResponses,
        bool isLibrary,
        ReferencedMetadata referenced,
        IReadOnlyDictionary<string, MappedClrType> mappedTypes,
        bool supportsJsonUnions)
    {
        if (!DocumentGenerationEngine.TryCreateGenerationInput(output, parsed, duplicatesBySpecName, out var input))
            return false;

        DocumentGenerationEngine.ReportUnknownOpenApiVersionIfNeeded(output, input);

        var responses = handlerResponses.TryGetValue(input.Path, out var perOperation)
            ? perOperation
            : new Dictionary<string, List<OpenApiResponse>>();
        if (!DocumentGenerationEngine.TryAnalyze(output, input, responses, referenced, mappedTypes, supportsJsonUnions, out var plan))
            return false;

        var hasUnionTypes = DocumentGenerationEngine.EmitContracts(output, plan);
        if (!input.Layers.HasFlag(GenerationLayers.Endpoints))
            return hasUnionTypes;

        DocumentGenerationEngine.EmitOperations(output, plan);
        HandlerRegistration.Emit(output, plan, classes, isLibrary);
        DocumentGenerationEngine.EmitEndpointMapping(output, plan);
        return hasUnionTypes;
    }

    private static OpenApiFileInput CreateOpenApiFileInput(
        string content,
        string path,
        AnalyzerConfigOptions options)
    {
        options.TryGetValue(NamespaceMetadataKey, out var explicitNamespace);
        options.TryGetValue(SchemaIdMetadataKey, out var schemaId);
        options.TryGetValue(PublishAsMetadataKey, out var publishAs);
        options.TryGetValue(DisplayNameMetadataKey, out var displayName);
        options.TryGetValue(DisplayVersionMetadataKey, out var displayVersion);
        options.TryGetValue(ReadWriteSchemaHandlingMetadataKey, out var readWriteSchemaHandling);
        options.TryGetValue(GlobalExcludeMetadataKey, out var globalExclude);
        options.TryGetValue(OpenApiIdentityMetadataKey, out var itemIdentity);
        options.TryGetValue(GenerateMetadataKey, out var generate);
        var specName = OpenApiDocumentReader.DeriveSpecName(path, explicitNamespace);

        return new OpenApiFileInput(
            Content: content,
            Path: path,
            ItemIdentity: itemIdentity ?? path,
            SpecName: specName,
            SchemaId: schemaId ?? string.Empty,
            PublishAs: string.IsNullOrWhiteSpace(publishAs) ? null : publishAs,
            DisplayName: string.IsNullOrWhiteSpace(displayName) ? null : displayName,
            DisplayVersion: string.IsNullOrWhiteSpace(displayVersion) ? null : displayVersion,
            ReadWriteSchemaHandling: string.IsNullOrWhiteSpace(readWriteSchemaHandling) ? null : readWriteSchemaHandling,
            GlobalExclude: globalExclude,
            Generate: string.IsNullOrWhiteSpace(generate) ? null : generate,
            ContentHash: OpenApiDocumentReader.ComputeContentHash(content));
    }

    /// <summary>
    /// Whether <paramref name="type"/> is a handler (<see langword="false"/>) or endpoint configuration
    /// (<see langword="true"/>) base generated by MinimalOpenAPI, or <see langword="null"/> otherwise.
    /// </summary>
    private static bool? GetGeneratedBaseKind(INamedTypeSymbol type)
    {
        foreach (var attribute in type.GetAttributes())
        {
            switch (attribute.AttributeClass?.ToDisplayString())
            {
                case "MinimalOpenAPI.MinimalOpenApiHandlerBaseAttribute":
                    return false;
                case "MinimalOpenAPI.MinimalOpenApiEndpointConfigurationBaseAttribute":
                    return true;
            }
        }

        return null;
    }

    /// <summary>The MSBuild project kind, as far as MinimalOpenAPI diagnostics are concerned.</summary>
    private sealed record ProjectKind(bool IsLibrary, bool ReportsReferencedMissingHandlers)
    {
        public static ProjectKind From(string? outputType, string? isTestProject)
        {
            var isLibrary = string.Equals(outputType, "Library", StringComparison.OrdinalIgnoreCase)
                || string.Equals(outputType, "Module", StringComparison.OrdinalIgnoreCase);
            var isApplication = string.Equals(outputType, "Exe", StringComparison.OrdinalIgnoreCase)
                || string.Equals(outputType, "WinExe", StringComparison.OrdinalIgnoreCase)
                || string.Equals(outputType, "AppContainerExe", StringComparison.OrdinalIgnoreCase);
            var isTest = string.Equals(isTestProject, "true", StringComparison.OrdinalIgnoreCase);
            return new ProjectKind(isLibrary, isApplication && !isTest);
        }
    }
}