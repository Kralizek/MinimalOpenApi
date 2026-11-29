using System.Collections.Immutable;
using System.Text.RegularExpressions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

using MinimalOpenAPI.Abstractions;
using MinimalOpenAPI.Abstractions.Models;
using MinimalOpenAPI.Generator.CodeGen;
using MinimalOpenAPI.Generator.Diagnostics;
using MinimalOpenAPI.Parser.Json;
using MinimalOpenAPI.Parser.Yaml;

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
            .Select((pair, _) => ParseOpenApiFile(pair.Left, pair.Right));

        var duplicateSpecNames = openApiFiles
            .Collect()
            .Select((files, _) => CreateDuplicateSpecNameMap(files));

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

        // Spike #141: experimental enum codec mode (unset = baseline output).
        var enumCodecMode = context.AnalyzerConfigOptionsProvider.Select(static (provider, _) =>
        {
            provider.GlobalOptions.TryGetValue(CodeGen.Experimental.ExperimentalEnumCodecs.PropertyKey, out var value);
            return CodeGen.Experimental.ExperimentalEnumCodecs.Parse(value);
        });

        // 6. Generate source files
        context.RegisterSourceOutput(combined.Combine(hasJsonUnionSupport).Combine(enumCodecMode), (spc, modePair) =>
        {
            var (pair, mode) = modePair;
            CodeGen.Experimental.ExperimentalEnumCodecs.Current = mode;
            try
            {
                var (input, supportsJsonUnions) = pair;
                var isLibrary = input.Right.Left.Left.IsLibrary;
                var referenced = input.Right.Left.Right;
                var pipeline = input.Left;
                var documents = pipeline.Left.Left.Left;
                var classes = pipeline.Left.Left.Right.ToArray();
                var duplicates = pipeline.Left.Right;
                var resolved = ResolveHandlerResponses(spc, documents, pipeline.Right);
                var mappedTypes = ResolveTypeMappings(spc, documents, input.Right.Right);
                var needsUnionPolyfills = false;
                foreach (var document in documents)
                {
                    needsUnionPolyfills |= GenerateSource(spc, new GeneratorPipelineInput(document, classes, duplicates), resolved, isLibrary, referenced,
                        mappedTypes.TryGetValue(document.Path, out var mapped) ? mapped : NoMappedTypes, supportsJsonUnions);
                }

                if (needsUnionPolyfills)
                {
                    spc.AddSource(
                        "MinimalOpenApi/UnionPolyfills.g.cs",
                        SourceText.From(UnionPolyfillsSource, System.Text.Encoding.UTF8));
                }
            }
            finally
            {
                CodeGen.Experimental.ExperimentalEnumCodecs.Current = CodeGen.Experimental.EnumCodecMode.Off;
            }
        });
    }

    private static bool GenerateSource(SourceProductionContext spc, GeneratorPipelineInput input,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, List<OpenApiResponse>>> handlerResponses,
        bool isLibrary,
        ReferencedMetadata referenced,
        IReadOnlyDictionary<string, MappedClrType> mappedTypes,
        bool supportsJsonUnions)
    {
        if (!TryCreateGenerationInput(spc, input, out var generationInput))
            return false;

        ReportUnknownOpenApiVersionIfNeeded(spc, generationInput);

        return GenerateForDocument(
            spc,
            generationInput,
            input.Classes.ToArray(),
            handlerResponses.TryGetValue(generationInput.Path, out var responses) ? responses : new Dictionary<string, List<OpenApiResponse>>(),
            isLibrary,
            referenced,
            mappedTypes,
            supportsJsonUnions);
    }

    private static bool TryCreateGenerationInput(
        SourceProductionContext spc,
        GeneratorPipelineInput input,
        out OpenApiGenerationInput generationInput)
    {
        var parsed = input.ParsedFile;

        if (input.DuplicatesBySpecName.TryGetValue(parsed.SpecName, out var conflictingFiles))
        {
            spc.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.DuplicateSpecName,
                CreateOpenApiLocation(parsed.Path),
                parsed.SpecName,
                string.Join(", ", conflictingFiles)));
            generationInput = default!;
            return false;
        }

        if (parsed.UnsupportedExtension is not null)
        {
            spc.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.UnsupportedFileExtension,
                CreateOpenApiLocation(parsed.Path),
                parsed.UnsupportedExtension, parsed.Path));
            generationInput = default!;
            return false;
        }

        if (parsed.ParseError is not null)
        {
            spc.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.ParseError,
                CreateOpenApiLocation(parsed.Path),
                parsed.Path, parsed.ParseError));
            generationInput = default!;
            return false;
        }

        if (!parsed.CanGenerate)
        {
            generationInput = default!;
            return false;
        }

        if (!TryParseReadWriteSchemaHandling(parsed.ReadWriteSchemaHandling, out var readWriteSchemaHandling))
        {
            spc.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.InvalidReadWriteSchemaHandling,
                CreateOpenApiLocation(parsed.Path),
                parsed.Path,
                parsed.ReadWriteSchemaHandling ?? string.Empty));
            generationInput = default!;
            return false;
        }

        if (!TryParseGenerationLayers(parsed.Generate, out var layers))
        {
            spc.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.InvalidGenerateValue,
                CreateOpenApiLocation(parsed.Path),
                parsed.Path,
                parsed.Generate?.Replace('|', ';') ?? string.Empty));
            generationInput = default!;
            return false;
        }

        generationInput = parsed.ToGenerationInput(readWriteSchemaHandling, layers);
        return true;
    }

    private static void ReportUnknownOpenApiVersionIfNeeded(
        SourceProductionContext spc,
        OpenApiGenerationInput input)
    {

        // Warn when the OpenAPI version is absent or not yet explicitly supported.
        if (!IsKnownVersion(input.Document.OpenApiVersion))
        {
            spc.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.UnknownOpenApiVersion,
                CreateOpenApiLocation(input.Path),
                input.Path));
        }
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
        var specName = DeriveSpecName(path, explicitNamespace);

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
            ContentHash: ComputeContentHash(content));
    }

    private static ParsedOpenApiFile ParseOpenApiFile(OpenApiFileInput file, string rootNamespace)
    {
        var parser = SelectParser(file.Path, file.Content);
        if (parser is null)
        {
            var ext = System.IO.Path.GetExtension(file.Path);
            return new ParsedOpenApiFile(
                Document: null,
                Path: file.Path,
                ItemIdentity: file.ItemIdentity,
                RootNamespace: rootNamespace,
                SpecName: file.SpecName,
                SchemaId: file.SchemaId,
                PublishAs: file.PublishAs,
                DisplayName: file.DisplayName,
                DisplayVersion: file.DisplayVersion,
                ReadWriteSchemaHandling: file.ReadWriteSchemaHandling,
                GlobalExclude: file.GlobalExclude,
                ParseError: null,
                UnsupportedExtension: ext,
                Generate: file.Generate,
                ContentHash: file.ContentHash);
        }

        try
        {
            var doc = parser.ParseAsync(file.Content).GetAwaiter().GetResult();
            return new ParsedOpenApiFile(
                Document: doc,
                Path: file.Path,
                ItemIdentity: file.ItemIdentity,
                RootNamespace: rootNamespace,
                SpecName: file.SpecName,
                SchemaId: file.SchemaId,
                PublishAs: file.PublishAs,
                DisplayName: file.DisplayName,
                DisplayVersion: file.DisplayVersion,
                ReadWriteSchemaHandling: file.ReadWriteSchemaHandling,
                GlobalExclude: file.GlobalExclude,
                ParseError: null,
                UnsupportedExtension: null,
                Generate: file.Generate,
                ContentHash: file.ContentHash);
        }
        catch (Exception ex)
        {
            return new ParsedOpenApiFile(
                Document: null,
                Path: file.Path,
                ItemIdentity: file.ItemIdentity,
                RootNamespace: rootNamespace,
                SpecName: file.SpecName,
                SchemaId: file.SchemaId,
                PublishAs: file.PublishAs,
                DisplayName: file.DisplayName,
                DisplayVersion: file.DisplayVersion,
                ReadWriteSchemaHandling: file.ReadWriteSchemaHandling,
                GlobalExclude: file.GlobalExclude,
                ParseError: ex.Message,
                UnsupportedExtension: null,
                Generate: file.Generate,
                ContentHash: file.ContentHash);
        }
    }

    private static IReadOnlyDictionary<string, string[]> CreateDuplicateSpecNameMap(
        ImmutableArray<OpenApiFileInput> files)
        => files
            .GroupBy(f => f.SpecName, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .ToDictionary(
                g => g.Key,
                g => g
                    .Select(f => f.Path)
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                    .ToArray(),
                StringComparer.Ordinal);

    private sealed record HandlerCustomization(string? OpenApiFile, string? Include,
        string? IncludeStatusCodes, string? ExcludeStatusCodes);

    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, List<OpenApiResponse>>> ResolveHandlerResponses(
        SourceProductionContext spc,
        ImmutableArray<ParsedOpenApiFile> documents,
        ImmutableArray<HandlerCustomization> handlers)
    {
        var result = new Dictionary<string, IReadOnlyDictionary<string, List<OpenApiResponse>>>(StringComparer.Ordinal);
        var bound = new Dictionary<string, List<HandlerCustomization>>(StringComparer.Ordinal);

        foreach (var item in handlers)
        {
            if (string.IsNullOrWhiteSpace(item.Include))
            {
                Report("MinimalOpenApiHandler is missing Include (operationId).");
                continue;
            }

            ParsedOpenApiFile? selected = null;
            if (string.IsNullOrWhiteSpace(item.OpenApiFile))
            {
                if (documents.Length == 1)
                    selected = documents[0];
                else
                    Report("MinimalOpenApiHandler for Include '" + item.Include + "' requires OpenApiFile when multiple OpenAPI files are configured.");
            }
            else
            {
                selected = documents.FirstOrDefault(d => SameItemPath(d.ItemIdentity, item.OpenApiFile!));
                if (selected is null)
                    Report("OpenApiFile '" + item.OpenApiFile + "' does not match a configured <OpenApi> item.");
            }

            if (selected is not null)
            {
                if (!bound.TryGetValue(selected.Path, out var list))
                    bound[selected.Path] = list = [];
                list.Add(item);
            }
        }

        foreach (var document in documents)
        {
            if (document.Document is null)
                continue;

            var perOperation = new Dictionary<string, List<OpenApiResponse>>(StringComparer.Ordinal);
            result[document.Path] = perOperation;
            var globalValid = TryParseCodes(document.GlobalExclude, "ExcludeStatusCodesFromHandlers", document.Path, out var globalCodes);
            bound.TryGetValue(document.Path, out var items);

            foreach (var item in items ?? [])
            {
                var matches = document.Document.Operations.Where(o => o.OperationId == item.Include).ToList();
                if (matches.Count == 0)
                {
                    Report("Include '" + item.Include + "' (operationId) was not found in OpenAPI document '" + document.ItemIdentity + "'.");
                    continue;
                }
                if (matches.Count > 1)
                    continue;
                var op = matches[0];
                var includeValid = TryParseCodes(item.IncludeStatusCodes, "IncludeStatusCodes", document.Path, out var include);
                var excludeValid = TryParseCodes(item.ExcludeStatusCodes, "ExcludeStatusCodes", document.Path, out var exclude);
                foreach (var (codes, name) in new[] { (include, "IncludeStatusCodes"), (exclude, "ExcludeStatusCodes") })
                    foreach (var code in codes.Where(c => op.Responses.All(r => r.StatusCode != c)))
                        Report(name + " contains status code '" + code + "' not declared by Include '" + op.OperationId + "' in OpenAPI document '" + document.ItemIdentity + "'.");

                if (!globalValid || !includeValid || !excludeValid ||
                    include.Concat(exclude).Any(c => op.Responses.All(r => r.StatusCode != c)))
                    continue;

                if (!perOperation.TryGetValue(op.OperationId, out var filtered))
                    perOperation[op.OperationId] = filtered = op.Responses.Where(r => !globalCodes.Contains(r.StatusCode)).ToList();
                foreach (var response in op.Responses.Where(r => include.Contains(r.StatusCode) && filtered.All(f => f.StatusCode != r.StatusCode)))
                    filtered.Add(response);
                filtered.RemoveAll(r => exclude.Contains(r.StatusCode));
                perOperation[op.OperationId] = op.Responses.Where(filtered.Contains).ToList();
            }

            if (globalValid)
                foreach (var op in document.Document.Operations)
                    if (!perOperation.ContainsKey(op.OperationId))
                        perOperation[op.OperationId] = op.Responses.Where(r => !globalCodes.Contains(r.StatusCode)).ToList();
        }
        return result;

        bool TryParseCodes(string? value, string name, string path, out HashSet<int> codes)
        {
            codes = [];
            if (string.IsNullOrWhiteSpace(value))
                return true;
            var valid = true;
            foreach (var token in value!.Split([';', '|']))
            {
                var text = token.Trim();
                if (text.Length != 3 || !int.TryParse(text, System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture, out var code) || code < 100 || code > 599)
                {
                    Report(name + " contains invalid HTTP status code '" + text + "' in OpenAPI document '" + path + "'.");
                    valid = false;
                }
                else
                    codes.Add(code);
            }
            return valid;
        }

        void Report(string message) => spc.ReportDiagnostic(Diagnostic.Create(
            DiagnosticDescriptors.InvalidHandlerResponseConfiguration, Location.None, message));
    }

    private static readonly IReadOnlyDictionary<string, MappedClrType> NoMappedTypes =
        new Dictionary<string, MappedClrType>(StringComparer.Ordinal);

    /// <summary>
    /// Binds <c>&lt;MinimalOpenApiType&gt;</c> items to their documents and component schemas, reporting
    /// MOA023 for invalid items and MOA024 for unresolvable CLR types. Returns, per document path, the
    /// component schemas replaced by existing CLR types. Invalid and duplicate items map nothing, so
    /// those schemas keep their generated types.
    /// </summary>
    private static Dictionary<string, IReadOnlyDictionary<string, MappedClrType>> ResolveTypeMappings(
        SourceProductionContext spc,
        ImmutableArray<ParsedOpenApiFile> documents,
        ResolvedTypeMappings mappings)
    {
        var bound = new Dictionary<(string Path, string Schema), List<ResolvedTypeMapping>>();
        var order = new List<(ParsedOpenApiFile Document, string Schema)>();

        foreach (var mapping in mappings.Items)
        {
            var item = mapping.Item;
            if (string.IsNullOrWhiteSpace(item.Include))
            {
                Report("MinimalOpenApiType is missing Include (the component schema name).");
                continue;
            }

            if (string.IsNullOrWhiteSpace(item.ClrType))
            {
                Report("MinimalOpenApiType '" + item.Include + "' is missing ClrType.");
                continue;
            }

            ParsedOpenApiFile? selected = null;
            if (string.IsNullOrWhiteSpace(item.OpenApiFile))
            {
                if (documents.Length == 1)
                    selected = documents[0];
                else
                    Report("MinimalOpenApiType '" + item.Include + "' requires OpenApiFile when multiple OpenAPI files are configured.");
            }
            else
            {
                selected = documents.FirstOrDefault(d => SameItemPath(d.ItemIdentity, item.OpenApiFile!));
                if (selected is null)
                    Report("OpenApiFile '" + item.OpenApiFile + "' of MinimalOpenApiType '" + item.Include + "' does not match a configured <OpenApi> item.");
            }

            if (selected?.Document is null)
                continue; // no document, or one that failed to parse (reported elsewhere)

            if (TryParseGenerationLayers(selected.Generate, out var layers) && !layers.HasFlag(GenerationLayers.Contracts))
            {
                Report("MinimalOpenApiType '" + item.Include + "' maps a component of OpenAPI document '" + selected.ItemIdentity +
                    "', which generates only Endpoints. Declare it in the project that generates the document's Contracts; the endpoints use its mappings.");
                continue;
            }

            if (!selected.Document.Schemas.ContainsKey(item.Include!))
            {
                Report("Include '" + item.Include + "' (component schema) was not found in OpenAPI document '" + selected.ItemIdentity + "'.");
                continue;
            }

            var key = (selected.Path, item.Include!);
            if (!bound.TryGetValue(key, out var list))
            {
                bound[key] = list = [];
                order.Add((selected, item.Include!));
            }
            list.Add(mapping);
        }

        var result = new Dictionary<string, IReadOnlyDictionary<string, MappedClrType>>(StringComparer.Ordinal);
        foreach (var (document, schema) in order)
        {
            var list = bound[(document.Path, schema)];
            if (list.Count > 1)
            {
                Report("MinimalOpenApiType '" + schema + "' is configured more than once for OpenAPI document '" + document.ItemIdentity + "'.");
                continue;
            }

            var mapping = list[0];
            if (mapping.Type is null)
            {
                spc.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticDescriptors.UnresolvedClrType, Location.None, schema, mapping.Item.ClrType, mapping.Error));
                continue;
            }

            if (!result.TryGetValue(document.Path, out var perDocument))
                result[document.Path] = perDocument = new Dictionary<string, MappedClrType>(StringComparer.Ordinal);
            ((Dictionary<string, MappedClrType>)perDocument)[schema] = mapping.Type;
        }

        return result;

        void Report(string message) => spc.ReportDiagnostic(Diagnostic.Create(
            DiagnosticDescriptors.InvalidTypeMappingConfiguration, Location.None, message));
    }

    private static bool SameItemPath(string itemIdentity, string selector)
    {
        return string.Equals(NormalizeItemPath(itemIdentity), NormalizeItemPath(selector),
            StringComparison.Ordinal);
    }

    private static string NormalizeItemPath(string path)
    {
        var normalized = path.Replace('\\', '/');
        var prefix = string.Empty;
        var rooted = normalized.StartsWith("/", StringComparison.Ordinal);
        if (normalized.Length >= 2 && char.IsLetter(normalized[0]) && normalized[1] == ':')
        {
            prefix = normalized[..2];
            normalized = normalized[2..];
            rooted = normalized.StartsWith("/", StringComparison.Ordinal);
        }

        var segments = new List<string>();
        foreach (var segment in normalized.Split('/'))
        {
            if (segment.Length == 0 || segment == ".")
                continue;
            if (segment == ".." && segments.Count > 0 && segments[^1] != "..")
                segments.RemoveAt(segments.Count - 1);
            else if (segment != ".." || !rooted)
                segments.Add(segment);
        }

        return prefix + (rooted ? "/" : string.Empty) + string.Join("/", segments);
    }

    private static readonly Version[] _knownVersions =
    [
        KnownOpenApiVersions.V3_0,
        KnownOpenApiVersions.V3_1,
    ];

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="version"/> matches the major/minor of any
    /// entry in <see cref="KnownOpenApiVersions"/>, accepting any patch/build suffix (e.g. 3.0.3 is
    /// considered a known 3.0 version).  Returns <see langword="false"/> for <see langword="null"/> or
    /// any version whose major.minor is not explicitly listed.
    /// </summary>
    private static bool IsKnownVersion(Version? version) =>
        version is not null &&
        Array.Exists(_knownVersions, kv => kv.Major == version.Major && kv.Minor == version.Minor);

    /// <summary>
    /// The ordered list of parsers consulted by <see cref="SelectParser"/>.
    /// The first parser whose <see cref="IOpenApiParser.CanParse"/> returns <see langword="true"/>
    /// is used.  To support a new version with breaking structural changes, prepend a
    /// version-targeted parser here; existing parsers are unmodified.
    /// </summary>
    private static readonly IOpenApiParser[] _parsers =
    [
        new YamlOpenApiParser(),
        new JsonOpenApiParser(),
    ];

    /// <summary>
    /// Detects the serialisation format from the file extension and does a lightweight content
    /// peek for the <c>openapi</c> version field, then returns the first registered parser whose
    /// <see cref="IOpenApiParser.CanParse"/> accepts the resulting <see cref="OpenApiParserRequest"/>.
    /// Returns <see langword="null"/> if no parser accepts the file (caller emits <b>MOA005</b>).
    /// </summary>
    private static IOpenApiParser? SelectParser(string path, string content)
    {
        var format = DetectFormat(path);
        var version = PeekVersion(format, content);
        var request = new OpenApiParserRequest(format, version);
        return Array.Find(_parsers, p => p.CanParse(request));
    }

    private static OpenApiFormat DetectFormat(string path)
    {
        var ext = System.IO.Path.GetExtension(path);
        return ext.ToLowerInvariant() switch
        {
            ".yaml" or ".yml" => OpenApiFormat.Yaml,
            ".json" => OpenApiFormat.Json,
            _ => OpenApiFormat.Unknown
        };
    }

    // Lightweight regexes that extract the raw version string from the openapi field
    // without a full parse.  These run before parser selection and must work on both
    // well-formed and partially malformed documents.
    // RegexOptions.Compiled is intentionally omitted: this generator targets netstandard2.0
    // and runs inside the Roslyn analyzer host, where runtime code-gen (Compiled) can fail.
    // Each pattern is matched at most once per file so uncompiled performance is acceptable.
    private static readonly Regex _yamlVersionPattern =
        new(@"^\s*openapi\s*:\s*[""']?(\d[\d.]*)(?=[""'\s]|$)", RegexOptions.Multiline);

    private static readonly Regex _jsonVersionPattern =
        new(@"""openapi""\s*:\s*""([\d.]+)""");

    private static Version? PeekVersion(OpenApiFormat format, string content)
    {
        var regex = format == OpenApiFormat.Yaml ? _yamlVersionPattern : _jsonVersionPattern;
        var match = regex.Match(content);
        return match.Success && Version.TryParse(match.Groups[1].Value, out var v) ? v : null;
    }

    /// <summary>
    /// Creates a <see cref="Location"/> that points to the start of the given OpenAPI
    /// spec file.  Using a real file location (rather than <see cref="Location.None"/>)
    /// ensures that diagnostics are visible in IDE Error Lists, shown with the correct
    /// filename, and survive the Roslyn incremental-generator analysis cache.
    /// </summary>
    private static Location CreateOpenApiLocation(string filePath)
        => Location.Create(
            filePath,
            textSpan: TextSpan.FromBounds(0, 0),
            lineSpan: new LinePositionSpan(new LinePosition(0, 0), new LinePosition(0, 0)));

    /// <summary>
    /// Derives the spec name used as a namespace segment from the file path or an explicit override.
    /// When <paramref name="explicitNamespace"/> is non-empty it is returned as-is (callers supply
    /// a valid identifier via the <c>Namespace</c> MSBuild item metadata attribute).
    /// Otherwise the file name (without extension) is converted to PascalCase: hyphens, underscores
    /// and dots are treated as word separators, e.g. <c>payment-api.yaml</c> → <c>PaymentApi</c>.
    /// </summary>
    internal static string DeriveSpecName(string filePath, string? explicitNamespace)
    {
        if (!string.IsNullOrWhiteSpace(explicitNamespace))
            return explicitNamespace!;

        var fileName = System.IO.Path.GetFileNameWithoutExtension(filePath);
        if (string.IsNullOrWhiteSpace(fileName))
            return "Api";

        return TypeMapper.ToPascalCase(fileName);
    }

    private const string ComponentParametersPrefix = "#/components/parameters/";

    /// <summary>
    /// Resolves all <c>$ref</c> entries in operation parameter lists against
    /// <see cref="OpenApiDocument.ComponentParameters"/> and returns a new list of operations
    /// with all parameters fully resolved.  The parsed <see cref="OpenApiDocument"/> is never
    /// mutated.  Inline parameters are copied as-is.  If any reference cannot be resolved,
    /// MOA008 is reported for each failure, <paramref name="operations"/> is set to an empty
    /// list, and the method returns <see langword="false"/>.
    /// </summary>
    private static bool TryResolveParameterReferences(
        SourceProductionContext spc,
        OpenApiDocument doc,
        string openApiFilePath,
        out List<OpenApiOperation> operations)
    {
        operations = new List<OpenApiOperation>(doc.Operations.Count);
        var allResolved = true;

        foreach (var op in doc.Operations)
        {
            var resolvedParameters = new List<OpenApiParameter>(op.Parameters.Count);

            foreach (var param in op.Parameters)
            {
                if (param.Reference is null)
                {
                    // Inline parameter — copy as-is.
                    resolvedParameters.Add(param);
                    continue;
                }

                var refValue = param.Reference;

                // Only local #/components/parameters/{name} refs are supported.
                if (!refValue.StartsWith(ComponentParametersPrefix, StringComparison.Ordinal))
                {
                    spc.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticDescriptors.UnresolvedParameterReference,
                        CreateOpenApiLocation(openApiFilePath),
                        refValue, op.OperationId));
                    allResolved = false;
                    continue;
                }

                var paramName = refValue.Substring(ComponentParametersPrefix.Length);
                if (!doc.ComponentParameters.TryGetValue(paramName, out var componentParam))
                {
                    spc.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticDescriptors.UnresolvedParameterReference,
                        CreateOpenApiLocation(openApiFilePath),
                        refValue, op.OperationId));
                    allResolved = false;
                    continue;
                }

                resolvedParameters.Add(componentParam);
            }

            operations.Add(new OpenApiOperation
            {
                OperationId = op.OperationId,
                HttpMethod = op.HttpMethod,
                Route = op.Route,
                Summary = op.Summary,
                Description = op.Description,
                Tags = op.Tags,
                Parameters = MergeParametersByIdentity(resolvedParameters),
                RequestBody = op.RequestBody,
                Responses = op.Responses,
            });
        }

        if (!allResolved)
        {
            operations = [];
            return false;
        }

        return true;
    }

    private static List<OpenApiParameter> MergeParametersByIdentity(IReadOnlyList<OpenApiParameter> parameters)
    {
        var merged = new List<OpenApiParameter>(parameters.Count);
        var indexesByKey = new Dictionary<(string Name, ParameterLocation Location), int>();

        foreach (var parameter in parameters)
        {
            var key = (parameter.Name, parameter.Location);
            if (indexesByKey.TryGetValue(key, out var existingIndex))
            {
                merged[existingIndex] = parameter;
                continue;
            }

            indexesByKey[key] = merged.Count;
            merged.Add(parameter);
        }

        return merged;
    }

    private static string SchemaHintName(string specName)
        => $"MinimalOpenApi/{specName}/Schemas/{specName}.Dtos.g.cs";

    private static string OperationHintName(string specName, string typeName)
        => $"MinimalOpenApi/{specName}/Operations/{specName}.{typeName}.g.cs";

    private static string InfrastructureHintName(string specName, string fileName)
        => $"MinimalOpenApi/{specName}/Infrastructure/{specName}.{fileName}.g.cs";

    private static bool GenerateForDocument(
        SourceProductionContext spc,
        OpenApiGenerationInput input,
        ClassInfo[] allClasses,
        IReadOnlyDictionary<string, List<OpenApiResponse>> handlerResponses,
        bool isLibrary,
        ReferencedMetadata referenced,
        IReadOnlyDictionary<string, MappedClrType> mappedTypes,
        bool supportsJsonUnions)
    {
        var doc = input.Document;
        var rootNamespace = input.RootNamespace;
        var specName = input.SpecName;
        var openApiFilePath = input.Path;
        var schemaId = input.SchemaId;
        var publishAs = input.PublishAs;
        var displayName = input.DisplayName;
        var displayVersion = input.DisplayVersion;

        var unresolvedSchemaReferences = SchemaReferenceValidator.FindUnresolvedReferences(doc);
        if (unresolvedSchemaReferences.Count > 0)
        {
            foreach (var reference in unresolvedSchemaReferences)
            {
                spc.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticDescriptors.UnresolvedSchemaReference,
                    CreateOpenApiLocation(openApiFilePath),
                    reference,
                    openApiFilePath));
            }

            return false;
        }

        var unresolvedResponseReferences = doc.Operations
            .SelectMany(op => op.Responses
                .Where(response => response.Reference is not null)
                .Select(response => (Operation: op, Response: response)))
            .ToList();
        foreach (var (operation, response) in unresolvedResponseReferences)
        {
            spc.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.UnresolvedResponseReference,
                CreateOpenApiLocation(openApiFilePath),
                response.Reference,
                response.StatusCode,
                operation.OperationId));
        }

        if (unresolvedResponseReferences.Count > 0)
            return false;

        var duplicateOperationIds = doc.Operations
            .GroupBy(o => o.OperationId, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .ToList();
        foreach (var group in duplicateOperationIds)
            spc.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.DuplicateOperationId,
                CreateOpenApiLocation(openApiFilePath),
                group.Key,
                openApiFilePath));

        if (duplicateOperationIds.Count > 0)
            return false;

        // Resolve $ref parameter references before code generation; work with the returned
        // normalized operation list so the parsed OpenApiDocument is never mutated.
        if (!TryResolveParameterReferences(spc, doc, openApiFilePath, out var operations))
            return false;

        // Build the schema name map once per document and report normalization errors
        // before any code is emitted.
        var schemaNameMap = SchemaNameMap.Build(doc.Schemas.Keys);

        foreach (var unnormalisable in schemaNameMap.UnnormalisableNames)
        {
            spc.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.UnnormalisableSchemaName,
                CreateOpenApiLocation(openApiFilePath),
                unnormalisable));
        }

        foreach (var collision in schemaNameMap.Collisions)
        {
            spc.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.SchemaNameCollision,
                CreateOpenApiLocation(openApiFilePath),
                string.Join(", ", collision.OriginalNames.Select(n => $"'{n}'")),
                collision.NormalisedTypeName));
        }

        // Abort code generation when there are name-level errors: unnormalisable names would
        // produce invalid C# identifiers and collisions would produce duplicate type declarations.
        if (schemaNameMap.HasUnnormalisableNames || schemaNameMap.HasCollisions)
            return false;

        var contractsNamespace = $"{rootNamespace}.{specName}.Contracts";
        if (input.Layers.HasFlag(GenerationLayers.Contracts))
        {
            spc.AddSource(
                InfrastructureHintName(specName, "Contracts"),
                DependencyInjectionRegistrationGenerator.GenerateContractsMarker(specName, contractsNamespace, input.DocumentHash, mappedTypes));
        }
        else if (TryResolveReferencedContracts(spc, input, referenced, out var contracts))
        {
            // The type mappings belong to the Contracts layer; the endpoints use the same ones.
            contractsNamespace = contracts.ContractsNamespace;
            mappedTypes = contracts.GetMappedTypes();
        }
        else
        {
            return false;
        }

        var directionality = SchemaDirectionalityAnalysis.Create(
            doc.Schemas,
            operations,
            input.ReadWriteSchemaHandling,
            schemaNameMap,
            mappedTypes);

        var unionAnalysis = SchemaUnionAnalysis.Create(doc, operations, schemaNameMap, directionality);
        foreach (var unsupported in unionAnalysis.UnsupportedSchemas)
        {
            spc.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.UnsupportedUnionSchema,
                CreateOpenApiLocation(openApiFilePath),
                unsupported.SchemaPath,
                unsupported.Reason));
        }

        if (unionAnalysis.UnsupportedSchemas.Count > 0)
            return false;

        if (unionAnalysis.HasUnions && !supportsJsonUnions)
        {
            spc.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.MissingJsonUnionSupport,
                CreateOpenApiLocation(openApiFilePath)));
            return false;
        }

        // Generate DTOs
        var hasUnionTypes = false;
        if (input.Layers.HasFlag(GenerationLayers.Contracts) && (doc.Schemas.Count > 0 || unionAnalysis.InlineDefinitions.Any()))
        {
            var dtoResult = DtoGenerator.Generate(doc.Schemas, rootNamespace, specName, directionality, schemaNameMap, unionAnalysis);
            hasUnionTypes = dtoResult.HasUnionTypes;
            if (!string.IsNullOrWhiteSpace(dtoResult.Source))
                spc.AddSource(SchemaHintName(specName), dtoResult.Source);

            foreach (var conflict in dtoResult.AllOfConflicts.Distinct())
            {
                spc.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticDescriptors.AllOfPropertyConflict,
                    CreateOpenApiLocation(openApiFilePath),
                    conflict.SchemaName,
                    conflict.PropertyName));
            }

            foreach (var collision in dtoResult.GeneratedSymbolCollisions.Distinct())
            {
                spc.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticDescriptors.GeneratedSymbolCollision,
                    CreateOpenApiLocation(openApiFilePath),
                    collision));
            }
        }

        if (!input.Layers.HasFlag(GenerationLayers.Endpoints))
            return hasUnionTypes;

        // Discover handlers and configurations, emit diagnostics
        var handlers = new List<DiscoveredImplementation>();
        var configurations = new List<DiscoveredImplementation>();
        var unimplementedHandlers = new List<string>();

        foreach (var op in operations)
        {
            var handlerBase = TypeMapper.HandlerClassName(op.OperationId);
            var configurationBase = TypeMapper.EndpointConfigurationBaseClassName(op.OperationId);

            foreach (var response in op.Responses.Where(r => r.ContentType is null && r.DeclaredContentTypes.Count > 0))
            {
                spc.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticDescriptors.UnsupportedResponseContentType,
                    CreateOpenApiLocation(openApiFilePath),
                    response.StatusCode,
                    op.OperationId,
                    string.Join(", ", response.DeclaredContentTypes)));
            }

            // Generate handler base
            var handlerConflicts = new List<MinimalOpenAPI.Generator.CodeGen.AllOfPropertyConflict>();
            var handlerMultipartShapes = new List<MinimalOpenAPI.Generator.CodeGen.MultipartUnsupportedShape>();
            var handlerSource = HandlerBaseGenerator.Generate(op, rootNamespace, specName, directionality, doc.Schemas, handlerConflicts, handlerMultipartShapes,
                handlerResponses.TryGetValue(op.OperationId, out var filtered) ? filtered : op.Responses, contractsNamespace, unionAnalysis);
            spc.AddSource(OperationHintName(specName, handlerBase), handlerSource);

            foreach (var conflict in handlerConflicts.Distinct())
            {
                spc.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticDescriptors.AllOfPropertyConflict,
                    CreateOpenApiLocation(openApiFilePath),
                    conflict.SchemaName,
                    conflict.PropertyName));
            }

            foreach (var shape in handlerMultipartShapes.Distinct())
            {
                spc.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticDescriptors.UnsupportedMultipartFormShape,
                    CreateOpenApiLocation(openApiFilePath),
                    shape.PropertyName,
                    shape.FormRecordTypeName));
            }

            // Generate endpoint configuration base
            var configurationSource = EndpointConfigurationGenerator.Generate(op, rootNamespace, specName);
            spc.AddSource(OperationHintName(specName, configurationBase), configurationSource);

            // Discover handler implementations
            var handlerImpls = allClasses
                .Where(c => c.BaseTypeNames.Contains(handlerBase))
                .ToList();

            switch (handlerImpls.Count)
            {
                case 0:
                    // Recorded on the assembly attribute: a project referencing this one may implement it,
                    // and the application reports MOA001 if none does. A library therefore stays silent.
                    unimplementedHandlers.Add(handlerBase);
                    if (!isLibrary)
                    {
                        spc.ReportDiagnostic(Diagnostic.Create(
                            DiagnosticDescriptors.MissingHandlerImplementation,
                            CreateOpenApiLocation(openApiFilePath),
                            $"{rootNamespace}.{specName}.Endpoints.{handlerBase}",
                            ""));
                    }
                    break;
                case 1:
                    handlers.Add(new DiscoveredImplementation
                    {
                        BaseName = handlerBase,
                        FullName = handlerImpls[0].FullName
                    });
                    break;
                default:
                    spc.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticDescriptors.DuplicateHandlerImplementation,
                        CreateOpenApiLocation(openApiFilePath),
                        handlerBase,
                        string.Join(", ", handlerImpls.Select(h => h.FullName))));
                    break;
            }

            // Discover configuration implementations
            var configurationImpls = allClasses
                .Where(c => c.BaseTypeNames.Contains(configurationBase))
                .ToList();

            switch (configurationImpls.Count)
            {
                case 0:
                    break; // Optional, none is fine
                case 1:
                    configurations.Add(new DiscoveredImplementation
                    {
                        BaseName = configurationBase,
                        FullName = configurationImpls[0].FullName
                    });
                    break;
                default:
                    spc.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticDescriptors.DuplicateEndpointConfigurationImplementation,
                        CreateOpenApiLocation(openApiFilePath),
                        configurationBase,
                        string.Join(", ", configurationImpls.Select(c => c.FullName))));
                    break;
            }
        }

        // Generate DI registration
        var diSource = DependencyInjectionRegistrationGenerator.Generate(
            operations,
            handlers,
            configurations,
            rootNamespace,
            specName);
        spc.AddSource(InfrastructureHintName(specName, "DependencyInjection"), diSource);
        spc.AddSource(
            InfrastructureHintName(specName, "EntryPoint"),
            DependencyInjectionRegistrationGenerator.GenerateEntryPoint(
                rootNamespace,
                specName,
                schemaId,
                System.IO.Path.GetFileName(openApiFilePath),
                publishAs,
                displayName,
                displayVersion,
                unimplementedHandlers,
                configurations.Select(c => c.BaseName).ToList()));

        // Generate endpoint mapping
        var mappingSource = EndpointMappingGenerator.Generate(operations, rootNamespace, specName, directionality, doc.Schemas, contractsNamespace, unionAnalysis);
        spc.AddSource(InfrastructureHintName(specName, "EndpointMapping"), mappingSource);

        return hasUnionTypes;
    }

    private static bool TryParseGenerationLayers(string? value, out GenerationLayers layers)
    {
        layers = GenerationLayers.All;
        if (string.IsNullOrWhiteSpace(value))
            return true;

        GenerationLayers parsed = 0;
        foreach (var token in value!.Split(new[] { '|', ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var name = token.Trim();
            if (name.Length == 0)
                continue;
            if (string.Equals(name, "Contracts", StringComparison.OrdinalIgnoreCase))
                parsed |= GenerationLayers.Contracts;
            else if (string.Equals(name, "Endpoints", StringComparison.OrdinalIgnoreCase))
                parsed |= GenerationLayers.Endpoints;
            else
                return false;
        }

        if (parsed == 0)
            return false;

        layers = parsed;
        return true;
    }

    /// <summary>
    /// Finds the contract types generated for this document in a referenced assembly, for a project that
    /// generates only <c>Endpoints</c>. Documents are matched by content hash; the spec name breaks ties
    /// and identifies a referenced assembly built from a different version of the document.
    /// </summary>
    private static bool TryResolveReferencedContracts(
        SourceProductionContext spc,
        OpenApiGenerationInput input,
        ReferencedMetadata referenced,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out ReferencedContracts? contracts)
    {
        var matches = referenced.Contracts.Where(c => c.DocumentHash == input.DocumentHash).ToList();
        if (matches.Count > 1)
        {
            var sameName = matches.Where(c => c.SpecName == input.SpecName).ToList();
            if (sameName.Count > 0)
                matches = sameName;
        }

        if (matches.Count == 1)
        {
            contracts = matches[0];
            return true;
        }

        contracts = null;
        var location = CreateOpenApiLocation(input.Path);
        if (matches.Count == 0 && referenced.Contracts.FirstOrDefault(c => c.SpecName == input.SpecName) is { } stale)
        {
            spc.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.ReferencedContractsMismatch,
                location,
                input.SpecName,
                stale.AssemblyName));
            return false;
        }

        spc.ReportDiagnostic(Diagnostic.Create(
            DiagnosticDescriptors.MissingReferencedContracts,
            location,
            input.SpecName,
            matches.Count == 0
                ? "no referenced assembly generates its Contracts"
                : $"several referenced assemblies generate its Contracts: {string.Join(", ", matches.Select(m => m.AssemblyName))}"));
        return false;
    }

    private static string ComputeContentHash(string content)
        => Sha256Hex(content.Replace("\r\n", "\n"));

    private static string ComputeDocumentHash(string contentHash, ReadWriteSchemaHandling readWriteSchemaHandling)
        => Sha256Hex($"{contentHash}|{readWriteSchemaHandling}");

    private static string Sha256Hex(string value)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        var bytes = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(value));
        var sb = new System.Text.StringBuilder(32);
        for (var i = 0; i < 16; i++)
            sb.Append(bytes[i].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
        return sb.ToString();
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

    private static bool TryParseReadWriteSchemaHandling(string? value, out ReadWriteSchemaHandling handling)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            handling = ReadWriteSchemaHandling.Auto;
            return true;
        }

        if (string.Equals(value, "Ignore", StringComparison.OrdinalIgnoreCase))
        {
            handling = ReadWriteSchemaHandling.Ignore;
            return true;
        }

        if (string.Equals(value, "Auto", StringComparison.OrdinalIgnoreCase))
        {
            handling = ReadWriteSchemaHandling.Auto;
            return true;
        }

        if (string.Equals(value, "Split", StringComparison.OrdinalIgnoreCase))
        {
            handling = ReadWriteSchemaHandling.Split;
            return true;
        }

        handling = default;
        return false;
    }

    /// <summary>Information about a class discovered via syntax analysis.</summary>
    private sealed record ClassInfo(
        string FullName,
        string Name,
        List<string> BaseTypeNames,
        List<ReferencedBase> ReferencedBases);

    /// <summary>Which parts of a document a project generates (<c>Generate</c> item metadata).</summary>
    [Flags]
    private enum GenerationLayers
    {
        Contracts = 1,
        Endpoints = 2,
        All = Contracts | Endpoints,
    }

    /// <summary>OpenAPI file metadata collected from additional files and item metadata.</summary>
    private sealed record OpenApiFileInput(
        string Content,
        string Path,
        string ItemIdentity,
        string SpecName,
        string SchemaId,
        string? PublishAs,
        string? DisplayName,
        string? DisplayVersion,
        string? ReadWriteSchemaHandling,
        string? GlobalExclude,
        string? Generate = null,
        string ContentHash = "");

    /// <summary>Parsed file state, including parser/extension failures used for diagnostics.</summary>
    private sealed record ParsedOpenApiFile(
        OpenApiDocument? Document,
        string Path,
        string ItemIdentity,
        string RootNamespace,
        string SpecName,
        string SchemaId,
        string? PublishAs,
        string? DisplayName,
        string? DisplayVersion,
        string? ReadWriteSchemaHandling,
        string? GlobalExclude,
        string? ParseError,
        string? UnsupportedExtension,
        string? Generate = null,
        string ContentHash = "")
    {
        public bool CanGenerate =>
            Document is not null &&
            ParseError is null &&
            UnsupportedExtension is null;

        public OpenApiGenerationInput ToGenerationInput(ReadWriteSchemaHandling readWriteSchemaHandling, GenerationLayers layers) =>
            new(
                Document!,
                Path,
                RootNamespace,
                SpecName,
                SchemaId,
                PublishAs,
                DisplayName,
                DisplayVersion,
                readWriteSchemaHandling,
                layers,
                ComputeDocumentHash(ContentHash, readWriteSchemaHandling));
    }

    /// <summary>Generation-ready non-null OpenAPI input.</summary>
    private sealed record OpenApiGenerationInput(
        OpenApiDocument Document,
        string Path,
        string RootNamespace,
        string SpecName,
        string SchemaId,
        string? PublishAs,
        string? DisplayName,
        string? DisplayVersion,
        ReadWriteSchemaHandling ReadWriteSchemaHandling,
        GenerationLayers Layers = GenerationLayers.All,
        string DocumentHash = "");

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

    /// <summary>Combined generator pipeline state consumed by source output registration.</summary>
    private sealed record GeneratorPipelineInput(
        ParsedOpenApiFile ParsedFile,
        IReadOnlyList<ClassInfo> Classes,
        IReadOnlyDictionary<string, string[]> DuplicatesBySpecName);
}