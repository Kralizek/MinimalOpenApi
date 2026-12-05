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
    private const string PreCompilationKey = "build_property.MinimalOpenApiPreCompilation";
    private const string PublishAotKey = "build_property.PublishAot";
    private const string EnableRequestDelegateGeneratorKey = "build_property.EnableRequestDelegateGenerator";
    private const string PublishTrimmedKey = "build_property.PublishTrimmed";
    private const string LibraryRequestDelegateGeneratorKey = "build_property._MinimalOpenApiRequestDelegateGenerator";
    private const string DesignTimeBuildKey = "build_property.DesignTimeBuild";
    private const string UnionPolyfillsHintName = "MinimalOpenApi/UnionPolyfills.g.cs";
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
        var typeMappingItems = context.AdditionalTextsProvider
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
            .Collect();
        var typeMappings = typeMappingItems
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

        // 2c. MOA028: an application published with Native AOT or trimming that references a library whose
        // generated endpoints were compiled without the Request Delegate Generator. Read from the library's
        // assembly metadata, because the application's PublishAot is not visible when the library compiles.
        var referencedNativeAotLimitations = context.CompilationProvider
            .Select(static (compilation, ct) => ReferencedDocumentsGenerator.CollectNativeAotLimitations(compilation, ct))
            .WithComparer(ImmutableArrayComparer<ReferencedNativeAotLimitation>.Instance);
        var nativeAotPublishing = context.AnalyzerConfigOptionsProvider
            .Select(static (provider, _) => Orchestration.From(PreCompilationSupport.IsAvailable, provider.GlobalOptions))
            .Select(static (mode, _) => mode.PublishesNatively && !mode.IsDesignTimeBuild);
        context.RegisterSourceOutput(referencedNativeAotLimitations.Combine(nativeAotPublishing), static (spc, input) =>
        {
            if (!input.Right)
                return;
            foreach (var limitation in input.Left)
            {
                spc.ReportDiagnostic(Diagnostic.Create(
                    Diagnostics.DiagnosticDescriptors.ReferencedEndpointsNotNativeAotCompatible,
                    Location.None,
                    limitation.EntryPoint.Replace("global::", string.Empty),
                    limitation.AssemblyName,
                    limitation.Reason,
                    limitation.UnknownCompatibility
                        ? "Rebuild that library with this MinimalOpenAPI release"
                        : "Build that library with a compiler that supports pre-compilation source output, and without disabling MinimalOpenApiPreCompilation or EnableRequestDelegateGenerator"));
            }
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

        // Whether System.Text.Json is referenced, so its source generator runs on generated JSON contexts.
        var hasJsonSerializerContext = context.CompilationProvider.Select(static (compilation, _) =>
            compilation.GetTypesByMetadataName(ReferenceMetadataReader.JsonSerializerContextName)
                .Any(static type => type.DeclaredAccessibility == Accessibility.Public));

        // 5. Combine parsed docs with discovered classes and consumer capabilities
        var combined = parsedDocuments.Collect()
            .Combine(classDeclarations.Collect())
            .Combine(duplicateSpecNames)
            .Combine(handlers.Collect())
            .Combine(projectKind.Combine(referencedEntryPoints).Combine(typeMappings));

        // 6. Choose the orchestration. With a compiler that provides pre-compilation source output, the
        // contract-driven sources are emitted before compilation, where the Request Delegate Generator and the
        // System.Text.Json source generator see them; everything that depends on the consumer's code, and every
        // diagnostic, stays in the regular phase. Otherwise everything is emitted in the regular phase.
        var preCompilationAvailable = PreCompilationSupport.IsAvailable;
        var orchestration = context.AnalyzerConfigOptionsProvider
            .Select((provider, _) => Orchestration.From(preCompilationAvailable, provider.GlobalOptions));

        if (preCompilationAvailable)
            RegisterPreCompilationOutput(context, parsedDocuments, duplicateSpecNames, handlers, typeMappingItems, rootNamespace, orchestration);

        // 7. Generate source files and report diagnostics (regular phase)
        context.RegisterSourceOutput(combined.Combine(hasJsonUnionSupport).Combine(orchestration.Combine(hasJsonSerializerContext)), static (spc, pair) =>
        {
            var ((input, supportsJsonUnions), (mode, hasJsonContexts)) = pair;
            var isLibrary = input.Right.Left.Left.IsLibrary;
            var referenced = input.Right.Left.Right;
            var pipeline = input.Left;
            var documents = pipeline.Left.Left.Left;
            var classes = pipeline.Left.Left.Right.ToArray();
            var duplicates = pipeline.Left.Right;

            var output = GenerateAll(documents, classes, duplicates, pipeline.Right, isLibrary, referenced, input.Right.Right,
                supportsJsonUnions, includeRegistration: true, emitJsonContexts: mode.TwoPhase && hasJsonContexts,
                nativeAotLimitation: isLibrary ? mode.LibraryNativeAotLimitation : null,
                publishesNatively: mode.PublishesNatively && !mode.IsDesignTimeBuild,
                mapRuntimeFormsEarly: mode.MapsRuntimeFormsEarly,
                reportsLostValidation: mode.HidesRuntimeFormsFromValidation && !mode.IsDesignTimeBuild);

            if (!mode.TwoPhase)
            {
                ReportSinglePhaseAotBuild(output, mode, documents);
                output.ApplyTo(spc);
            }
            else
            {
                // The contract-driven sources were added before compilation, from the same documents.
                output.ApplyTo(spc, GeneratedSourceKind.Registration);
            }
        });
    }

    /// <summary>
    /// Registers the pre-compilation output of the two-phase orchestration. Its inputs are additional files,
    /// analyzer config options and metadata references only, as the compiler requires: referenced contracts,
    /// <c>&lt;MinimalOpenApiType&gt;</c> mappings and System.Text.Json union support are read from metadata
    /// references instead of the compilation. Diagnostics are dropped here; the regular phase reports them.
    /// </summary>
    private static void RegisterPreCompilationOutput(
        IncrementalGeneratorInitializationContext context,
        IncrementalValuesProvider<ParsedOpenApiFile> parsedDocuments,
        IncrementalValueProvider<IReadOnlyDictionary<string, string[]>> duplicateSpecNames,
        IncrementalValuesProvider<HandlerCustomization> handlers,
        IncrementalValueProvider<System.Collections.Immutable.ImmutableArray<TypeMappingItem>> typeMappingItems,
        IncrementalValueProvider<string> rootNamespace,
        IncrementalValueProvider<Orchestration> orchestration)
    {
        var references = context.MetadataReferencesProvider.Collect();
        var referencedContracts = references
            .Select(static (refs, ct) => ReferenceMetadataReader.ReadContracts(refs, ct));
        var supportsJsonUnions = references
            .Select(static (refs, ct) => ReferenceMetadataReader.HasJsonUnionSupport(refs, ct));
        var hasJsonSerializerContext = references
            .Select(static (refs, ct) => ReferenceMetadataReader.HasJsonSerializerContext(refs, ct));
        var typeMappings = typeMappingItems
            .Combine(references)
            .Select(static (pair, ct) => ReferenceMetadataReader.ResolveTypeMappings(pair.Left, pair.Right, ct));

        var input = parsedDocuments.Collect()
            .Combine(duplicateSpecNames)
            .Combine(handlers.Collect())
            .Combine(referencedContracts.Combine(typeMappings).Combine(supportsJsonUnions.Combine(hasJsonSerializerContext)))
            .Combine(orchestration.Select(static (mode, _) => (mode.TwoPhase, mode.MapsRuntimeFormsEarly)))
            .Combine(rootNamespace);

        PreCompilationSupport.TryRegister(context, input, static (addSource, pair) =>
        {
            var (((((documents, duplicates), handlerItems), ((referenced, mappings), (unions, hasJsonContexts))), (twoPhase, mapRuntimeFormsEarly)), _) = pair;
            if (!twoPhase)
                return;

            var output = GenerateAll(documents, [], duplicates, handlerItems, isLibrary: false, referenced, mappings, unions,
                includeRegistration: false, emitJsonContexts: hasJsonContexts, mapRuntimeFormsEarly: mapRuntimeFormsEarly);
            output.AddSourcesTo(addSource, GeneratedSourceKind.Contract);
        });
    }

    /// <summary>
    /// Runs the shared engine over every document. Both orchestrations call it: the single-phase one with
    /// compilation-derived facts and registration, the two-phase one twice (contract sources before compilation
    /// from metadata-derived facts; diagnostics and registration afterwards from compilation-derived facts).
    /// </summary>
    private static GenerationOutput GenerateAll(
        System.Collections.Immutable.ImmutableArray<ParsedOpenApiFile> documents,
        ClassInfo[] classes,
        IReadOnlyDictionary<string, string[]> duplicates,
        System.Collections.Immutable.ImmutableArray<HandlerCustomization> handlerItems,
        bool isLibrary,
        ReferencedMetadata referenced,
        ResolvedTypeMappings typeMappings,
        bool supportsJsonUnions,
        bool includeRegistration,
        bool emitJsonContexts,
        string? nativeAotLimitation = null,
        bool publishesNatively = false,
        bool reportsLostValidation = false,
        bool mapRuntimeFormsEarly = true)
    {
        var output = new GenerationOutput();
        var resolved = DocumentGenerationEngine.ResolveHandlerResponses(output, documents, handlerItems);
        var mappedTypes = DocumentGenerationEngine.ResolveTypeMappings(output, documents, typeMappings);

        // The CLR types of mapped components, inspected in the regular phase (with registration) only.
        Dictionary<string, ClrConstructionShape>? shapes = null;
        if (includeRegistration)
        {
            shapes = new Dictionary<string, ClrConstructionShape>(StringComparer.Ordinal);
            foreach (var mapping in typeMappings.Items)
            {
                if (mapping is { Type: { } type, Construction: { } construction } && !shapes.ContainsKey(type.TypeName))
                    shapes[type.TypeName] = construction;
            }

            foreach (var shape in referenced.MappedShapes)
            {
                if (!shapes.ContainsKey(shape.TypeName))
                    shapes[shape.TypeName] = shape;
            }
        }

        var needsUnionPolyfills = false;
        foreach (var document in documents)
        {
            needsUnionPolyfills |= GenerateDocument(output, document, classes, duplicates, resolved, isLibrary, referenced,
                mappedTypes.TryGetValue(document.Path, out var mapped) ? mapped : DocumentGenerationEngine.NoMappedTypes,
                supportsJsonUnions, includeRegistration, emitJsonContexts, nativeAotLimitation, shapes, publishesNatively, mapRuntimeFormsEarly, reportsLostValidation);
        }

        if (needsUnionPolyfills)
            output.AddSource(UnionPolyfillsHintName, UnionPolyfillsSource);

        return output;
    }

    /// <summary>
    /// MOA027: the project asks for Native AOT or the Request Delegate Generator, but the generated code is not
    /// visible to other source generators. Not reported in design-time builds, where an IDE may host an older
    /// compiler than the command-line build.
    /// </summary>
    private static void ReportSinglePhaseAotBuild(
        GenerationOutput output,
        Orchestration mode,
        System.Collections.Immutable.ImmutableArray<ParsedOpenApiFile> documents)
    {
        if (!mode.RequestsRequestDelegateGenerator || mode.IsDesignTimeBuild || documents.IsDefaultOrEmpty)
            return;

        output.ReportDiagnostic(Diagnostic.Create(
            Diagnostics.DiagnosticDescriptors.SinglePhaseGeneration,
            Location.None,
            mode.PreCompilationAvailable
                ? "MinimalOpenApiPreCompilation is set to false"
                : "the compiler does not support pre-compilation source output (Roslyn 5.9 or later, as in the .NET SDK 10.0.400 or later, is required)"));
    }

    /// <summary>
    /// Generates every source of one document through the shared engine, in the order of the original
    /// single-pass generator: contracts marker, DTOs, handler and configuration bases, DI registration, entry
    /// point, endpoint mapping. Without <paramref name="includeRegistration"/>, handler discovery, DI
    /// registration and the entry point are skipped. Returns whether the document's DTOs include schema unions.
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
        bool supportsJsonUnions,
        bool includeRegistration,
        bool emitJsonContexts,
        string? nativeAotLimitation,
        IReadOnlyDictionary<string, ClrConstructionShape>? shapes,
        bool publishesNatively,
        bool mapRuntimeFormsEarly,
        bool reportsLostValidation = false)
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
        if (shapes is not null && input.Layers.HasFlag(GenerationLayers.Contracts))
            DocumentGenerationEngine.EmitFactoryInputs(output, plan, shapes);
        if (!input.Layers.HasFlag(GenerationLayers.Endpoints))
            return hasUnionTypes;

        var jsonContext = emitJsonContexts ? DocumentGenerationEngine.PlanJsonContext(plan) : null;
        DocumentGenerationEngine.EmitOperations(output, plan);
        var mapping = DocumentGenerationEngine.PlanEndpointMapping(plan, shapes, mapRuntimeFormsEarly);
        var runtimeBindings = mapping.RuntimeBindings;
        if (runtimeBindings.Count > 0)
        {
            // MOA029: operations bound with reflection at run time cannot run under Native AOT or trimming. Libraries
            // record it for the application that publishes them (MOA028). In a JIT build in which the Request
            // Delegate Generator runs, they run, but are mapped where the validation generator does not see them, so
            // AddValidation() does not validate them: MOA029 says so instead. Without the Request Delegate Generator
            // they are mapped with the other endpoints and validated, and nothing is reported.
            var descriptor = publishesNatively
                ? Diagnostics.DiagnosticDescriptors.MultipartRuntimeBinding
                : reportsLostValidation
                    ? Diagnostics.DiagnosticDescriptors.MultipartRuntimeBindingNotValidated
                    : null;
            if (descriptor is not null)
            {
                foreach (var (operationId, reason) in runtimeBindings)
                    output.ReportDiagnostic(Diagnostic.Create(descriptor, Location.None, operationId, reason));
            }

            if (isLibrary)
            {
                var operations = string.Join("', '", runtimeBindings.Select(static binding => binding.OperationId));
                var formLimitation = $"the multipart form(s) of operation(s) '{operations}' are bound by the framework's complex form mapper (MOA029)";
                nativeAotLimitation = nativeAotLimitation is null ? formLimitation : nativeAotLimitation + "; " + formLimitation;
            }
        }

        if (includeRegistration)
            HandlerRegistration.Emit(output, plan, classes, isLibrary, jsonContext, nativeAotLimitation);
        DocumentGenerationEngine.EmitEndpointMapping(output, plan, mapping);
        if (jsonContext is not null)
            DocumentGenerationEngine.EmitJsonContext(output, plan, jsonContext);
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

    /// <summary>Which orchestration runs, and the build facts that MOA027 and MOA028 need.</summary>
    /// <param name="PreCompilationAvailable">Whether the compiler provides pre-compilation source output.</param>
    /// <param name="TwoPhase">Whether the two-phase orchestration runs: available and not disabled with <c>MinimalOpenApiPreCompilation=false</c>.</param>
    /// <param name="RequestsRequestDelegateGenerator">
    /// Whether the project sets <c>PublishAot</c> or <c>EnableRequestDelegateGenerator</c> itself. The Request Delegate
    /// Generator that MinimalOpenAPI's build integration enables in an endpoint-generating library does not count.
    /// </param>
    /// <param name="RequestDelegateGeneratorEnabled">Whether the Request Delegate Generator runs in this compilation.</param>
    /// <param name="PublishesNatively">Whether the project sets <c>PublishAot</c> or <c>PublishTrimmed</c>.</param>
    /// <param name="IsDesignTimeBuild">Whether the options come from an IDE design-time build.</param>
    private sealed record Orchestration(
        bool PreCompilationAvailable,
        bool TwoPhase,
        bool RequestsRequestDelegateGenerator,
        bool RequestDelegateGeneratorEnabled,
        bool PublishesNatively,
        bool IsDesignTimeBuild)
    {
        public static Orchestration From(bool preCompilationAvailable, AnalyzerConfigOptions options)
        {
            options.TryGetValue(PreCompilationKey, out var preCompilation);
            options.TryGetValue(PublishAotKey, out var publishAot);
            options.TryGetValue(PublishTrimmedKey, out var publishTrimmed);
            options.TryGetValue(EnableRequestDelegateGeneratorKey, out var requestDelegateGenerator);
            options.TryGetValue(LibraryRequestDelegateGeneratorKey, out var libraryRequestDelegateGenerator);
            options.TryGetValue(DesignTimeBuildKey, out var designTimeBuild);
            var disabled = string.Equals(preCompilation?.Trim(), "false", StringComparison.OrdinalIgnoreCase);
            var enabledForLibrary = !string.IsNullOrWhiteSpace(libraryRequestDelegateGenerator);
            return new Orchestration(
                preCompilationAvailable,
                preCompilationAvailable && !disabled,
                IsTrue(publishAot) || (IsTrue(requestDelegateGenerator) && !enabledForLibrary),
                IsTrue(requestDelegateGenerator),
                IsTrue(publishAot) || IsTrue(publishTrimmed),
                IsTrue(designTimeBuild));

            static bool IsTrue(string? value) => string.Equals(value?.Trim(), "true", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Whether forms bound by the framework's complex form mapper are mapped with the other endpoints, before
        /// compilation, where the validation generator sees them (as it sees every generated endpoint), so that
        /// <c>AddValidation()</c> validates them. Only when the Request Delegate Generator does not run: it cannot
        /// build them (RDG003), so they are then mapped in the regular phase, hidden from it and from validation.
        /// </summary>
        public bool MapsRuntimeFormsEarly => !RequestDelegateGeneratorEnabled && !RequestsRequestDelegateGenerator;

        /// <summary>
        /// Whether forms bound by the framework's complex form mapper are mapped in the regular phase, after the
        /// validation generator has run, so that <c>AddValidation()</c> does not validate them (MOA029 under JIT).
        /// A single-phase build hides every generated endpoint from other generators instead (MOA027).
        /// </summary>
        public bool HidesRuntimeFormsFromValidation => TwoPhase && !MapsRuntimeFormsEarly;

        /// <summary>
        /// Why the endpoints of a library compiled with these settings cannot run under Native AOT or trimming, for
        /// the referencing application to report (MOA028), or <see langword="null"/> when nothing prevents it.
        /// </summary>
        public string? LibraryNativeAotLimitation =>
            !TwoPhase
                ? PreCompilationAvailable
                    ? "it was compiled with MinimalOpenApiPreCompilation set to false, so the Request Delegate Generator could not see its endpoints"
                    : "it was compiled by a compiler without pre-compilation source output (Roslyn 5.9 or later, as in the .NET SDK 10.0.400 or later, is required), so the Request Delegate Generator could not see its endpoints"
                : !RequestDelegateGeneratorEnabled
                    ? "it was compiled with EnableRequestDelegateGenerator set to false, so its endpoints are built with reflection at run time"
                    : null;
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
/// <summary>Compares immutable arrays by their elements, for incremental caching.</summary>
internal sealed class ImmutableArrayComparer<T> : IEqualityComparer<System.Collections.Immutable.ImmutableArray<T>>
{
    public static readonly ImmutableArrayComparer<T> Instance = new();

    public bool Equals(System.Collections.Immutable.ImmutableArray<T> x, System.Collections.Immutable.ImmutableArray<T> y)
        => x.SequenceEqual(y);

    public int GetHashCode(System.Collections.Immutable.ImmutableArray<T> obj)
    {
        var hash = 17;
        foreach (var item in obj)
            hash = unchecked((hash * 31) + (item?.GetHashCode() ?? 0));
        return hash;
    }
}