using MinimalOpenAPI.Abstractions.Models;
using MinimalOpenAPI.Generator.CodeGen;

namespace MinimalOpenAPI.Generator.Engine;

/// <summary>Information about a class discovered via syntax analysis.</summary>
internal sealed record ClassInfo(
    string FullName,
    string Name,
    List<string> BaseTypeNames,
    List<ReferencedBase> ReferencedBases);

/// <summary>Which parts of a document a project generates (<c>Generate</c> item metadata).</summary>
[Flags]
internal enum GenerationLayers
{
    Contracts = 1,
    Endpoints = 2,
    All = Contracts | Endpoints,
}

/// <summary>A <c>&lt;MinimalOpenApiHandler&gt;</c> item: response customization for one operation.</summary>
internal sealed record HandlerCustomization(string? OpenApiFile, string? Include,
    string? IncludeStatusCodes, string? ExcludeStatusCodes);

/// <summary>OpenAPI file metadata collected from additional files and item metadata.</summary>
internal sealed record OpenApiFileInput(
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
internal sealed record ParsedOpenApiFile(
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
            OpenApiDocumentReader.ComputeDocumentHash(ContentHash, readWriteSchemaHandling));
}

/// <summary>Generation-ready non-null OpenAPI input.</summary>
internal sealed record OpenApiGenerationInput(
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

/// <summary>
/// A document that passed every contract-level check, with the analysis that both the contract-driven
/// emitters and handler registration consume. Produced by <see cref="DocumentGenerationEngine.TryAnalyze"/>.
/// </summary>
internal sealed record DocumentPlan(
    OpenApiGenerationInput Input,
    List<OpenApiOperation> Operations,
    string ContractsNamespace,
    SchemaNameMap SchemaNameMap,
    SchemaDirectionalityAnalysis Directionality,
    SchemaUnionAnalysis UnionAnalysis,
    IReadOnlyDictionary<string, List<OpenApiResponse>> HandlerResponses,
    IReadOnlyDictionary<string, MappedClrType> MappedTypes);
/// <summary>A document's generated <c>JsonSerializerContext</c>: its fully qualified name and payload types.</summary>
internal sealed record GeneratedJsonContext(string TypeName, IReadOnlyList<string> PayloadTypes);