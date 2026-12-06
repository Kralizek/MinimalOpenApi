using System.Collections.Immutable;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

using MinimalOpenAPI.Abstractions.Models;
using MinimalOpenAPI.Generator.CodeGen;
using MinimalOpenAPI.Generator.Diagnostics;

namespace MinimalOpenAPI.Generator.Engine;

/// <summary>
/// The contract-driven part of generation, shared by every orchestration path. It validates OpenAPI documents
/// and the item metadata that customizes them, analyzes each document into a <see cref="DocumentPlan"/> and
/// emits the sources that depend only on the contract: contracts marker, DTOs, handler and endpoint
/// configuration bases, and endpoint mapping. Results go to a <see cref="GenerationOutput"/>; nothing here
/// reads the consumer's compilation. Handler discovery and registration live in <see cref="HandlerRegistration"/>.
/// </summary>
internal static class DocumentGenerationEngine
{
    /// <summary>
    /// Validates a parsed document and its item metadata (duplicate spec name, unsupported extension, parse
    /// error, invalid <c>ReadWriteSchemaHandling</c> or <c>Generate</c>) and returns the generation-ready input. Returns <see langword="false"/> when nothing can be generated.
    /// </summary>
    internal static bool TryCreateGenerationInput(
        GenerationOutput output,
        ParsedOpenApiFile parsed,
        IReadOnlyDictionary<string, string[]> duplicatesBySpecName,
        out OpenApiGenerationInput generationInput)
    {
        if (duplicatesBySpecName.TryGetValue(parsed.SpecName, out var conflictingFiles))
        {
            output.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.DuplicateSpecName,
                CreateOpenApiLocation(parsed.Path),
                parsed.SpecName,
                string.Join(", ", conflictingFiles)));
            generationInput = default!;
            return false;
        }

        if (parsed.UnsupportedExtension is not null)
        {
            output.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.UnsupportedFileExtension,
                CreateOpenApiLocation(parsed.Path),
                parsed.UnsupportedExtension, parsed.Path));
            generationInput = default!;
            return false;
        }

        if (parsed.ParseError is not null)
        {
            output.ReportDiagnostic(Diagnostic.Create(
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
            output.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.InvalidReadWriteSchemaHandling,
                CreateOpenApiLocation(parsed.Path),
                parsed.Path,
                parsed.ReadWriteSchemaHandling ?? string.Empty));
            generationInput = default!;
            return false;
        }

        if (!TryParseGenerationLayers(parsed.Generate, out var layers))
        {
            output.ReportDiagnostic(Diagnostic.Create(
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

    internal static void ReportUnknownOpenApiVersionIfNeeded(
        GenerationOutput output,
        OpenApiGenerationInput input)
    {
        // Warn when the OpenAPI version is absent or not yet explicitly supported.
        if (!OpenApiDocumentReader.IsKnownVersion(input.Document.OpenApiVersion))
        {
            output.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.UnknownOpenApiVersion,
                CreateOpenApiLocation(input.Path),
                input.Path));
        }
    }

    internal static IReadOnlyDictionary<string, IReadOnlyDictionary<string, List<OpenApiResponse>>> ResolveHandlerResponses(
        GenerationOutput output,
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

        void Report(string message) => output.ReportDiagnostic(Diagnostic.Create(
            DiagnosticDescriptors.InvalidHandlerResponseConfiguration, Location.None, message));
    }

    internal static readonly IReadOnlyDictionary<string, MappedClrType> NoMappedTypes =
        new Dictionary<string, MappedClrType>(StringComparer.Ordinal);

    /// <summary>
    /// Binds <c>&lt;MinimalOpenApiType&gt;</c> items to their documents and component schemas, reporting
    /// MOA023 for invalid items and MOA024 for unresolvable CLR types. Returns, per document path, the
    /// component schemas replaced by existing CLR types. Invalid and duplicate items map nothing, so
    /// those schemas keep their generated types.
    /// </summary>
    internal static Dictionary<string, IReadOnlyDictionary<string, MappedClrType>> ResolveTypeMappings(
        GenerationOutput output,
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
                output.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticDescriptors.UnresolvedClrType, Location.None, schema, mapping.Item.ClrType, mapping.Error));
                continue;
            }

            if (!result.TryGetValue(document.Path, out var perDocument))
                result[document.Path] = perDocument = new Dictionary<string, MappedClrType>(StringComparer.Ordinal);
            ((Dictionary<string, MappedClrType>)perDocument)[schema] = mapping.Type;
        }

        return result;

        void Report(string message) => output.ReportDiagnostic(Diagnostic.Create(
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

    /// <summary>
    /// Creates a <see cref="Location"/> that points to the start of the given OpenAPI
    /// spec file.  Using a real file location (rather than <see cref="Location.None"/>)
    /// ensures that diagnostics are visible in IDE Error Lists, shown with the correct
    /// filename, and survive the Roslyn incremental-generator analysis cache.
    /// </summary>
    internal static Location CreateOpenApiLocation(string filePath)
        => Location.Create(
            filePath,
            textSpan: TextSpan.FromBounds(0, 0),
            lineSpan: new LinePositionSpan(new LinePosition(0, 0), new LinePosition(0, 0)));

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
        GenerationOutput output,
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
                    output.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticDescriptors.UnresolvedParameterReference,
                        CreateOpenApiLocation(openApiFilePath),
                        refValue, op.OperationId));
                    allResolved = false;
                    continue;
                }

                var paramName = refValue.Substring(ComponentParametersPrefix.Length);
                if (!doc.ComponentParameters.TryGetValue(paramName, out var componentParam))
                {
                    output.ReportDiagnostic(Diagnostic.Create(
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

    internal static string SchemaHintName(string specName)
        => $"MinimalOpenApi/{specName}/Schemas/{specName}.Dtos.g.cs";

    internal static string OperationHintName(string specName, string typeName)
        => $"MinimalOpenApi/{specName}/Operations/{specName}.{typeName}.g.cs";

    internal static string InfrastructureHintName(string specName, string fileName)
        => $"MinimalOpenApi/{specName}/Infrastructure/{specName}.{fileName}.g.cs";

    /// <summary>
    /// Validates a document's contract (schema, response and parameter references, operation ids, schema
    /// names, unions) and resolves where its contracts live: in this project, or for a project that generates
    /// only <c>Endpoints</c>, in a referenced assembly. A project that generates <c>Contracts</c> emits the
    /// contracts marker here, as soon as the schema names are valid, even when union analysis then fails.
    /// </summary>
    internal static bool TryAnalyze(
        GenerationOutput output,
        OpenApiGenerationInput input,
        IReadOnlyDictionary<string, List<OpenApiResponse>> handlerResponses,
        ReferencedMetadata referenced,
        IReadOnlyDictionary<string, MappedClrType> mappedTypes,
        bool supportsJsonUnions,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out DocumentPlan? plan)
    {
        plan = null;
        var doc = input.Document;
        var rootNamespace = input.RootNamespace;
        var specName = input.SpecName;
        var openApiFilePath = input.Path;

        var unresolvedSchemaReferences = SchemaReferenceValidator.FindUnresolvedReferences(doc);
        if (unresolvedSchemaReferences.Count > 0)
        {
            foreach (var reference in unresolvedSchemaReferences)
            {
                output.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticDescriptors.UnresolvedSchemaReference,
                    CreateOpenApiLocation(openApiFilePath),
                    reference,
                    openApiFilePath,
                    "MinimalOpenAPI supports only references to schemas declared in the same document under components/schemas; external and remote schema references are not supported"));
            }

            return false;
        }

        var aliasCycles = SchemaReferenceValidator.FindAliasCycles(doc.Schemas);
        foreach (var cycle in aliasCycles)
            output.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.UnresolvedSchemaReference,
                CreateOpenApiLocation(openApiFilePath),
                cycle,
                openApiFilePath,
                "This alias chain is cyclic. End the chain with a concrete schema"));

        if (aliasCycles.Count > 0)
            return false;

        var unresolvedResponseReferences = doc.Operations
            .SelectMany(op => op.Responses
                .Where(response => response.Reference is not null)
                .Select(response => (Operation: op, Response: response)))
            .ToList();
        foreach (var (operation, response) in unresolvedResponseReferences)
        {
            output.ReportDiagnostic(Diagnostic.Create(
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
            output.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.DuplicateOperationId,
                CreateOpenApiLocation(openApiFilePath),
                group.Key,
                openApiFilePath));

        if (duplicateOperationIds.Count > 0)
            return false;

        // Resolve $ref parameter references before code generation; work with the returned
        // normalized operation list so the parsed OpenApiDocument is never mutated.
        if (!TryResolveParameterReferences(output, doc, openApiFilePath, out var operations))
            return false;

        // Build the schema name map once per document and report normalization errors
        // before any code is emitted.
        var schemaNameMap = SchemaNameMap.Build(doc.Schemas.Keys);

        foreach (var unnormalisable in schemaNameMap.UnnormalisableNames)
        {
            output.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.UnnormalisableSchemaName,
                CreateOpenApiLocation(openApiFilePath),
                unnormalisable));
        }

        foreach (var collision in schemaNameMap.Collisions)
        {
            output.ReportDiagnostic(Diagnostic.Create(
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
            output.AddSource(
                InfrastructureHintName(specName, "Contracts"),
                DependencyInjectionRegistrationGenerator.GenerateContractsMarker(specName, contractsNamespace, input.DocumentHash, mappedTypes));
        }
        else if (TryResolveReferencedContracts(output, input, referenced, out var contracts))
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
            output.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.UnsupportedUnionSchema,
                CreateOpenApiLocation(openApiFilePath),
                unsupported.SchemaPath,
                unsupported.Reason));
        }

        if (unionAnalysis.UnsupportedSchemas.Count > 0)
            return false;

        if (unionAnalysis.HasUnions && !supportsJsonUnions)
        {
            output.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.MissingJsonUnionSupport,
                CreateOpenApiLocation(openApiFilePath)));
            return false;
        }

        if (input.Layers.HasFlag(GenerationLayers.Endpoints))
        {
            var references = directionality.References(SchemaGenerationScope.Neutral);
            var cookieBinding = operations.Any(op => op.Parameters.Any(p => p.Location == ParameterLocation.Cookie))
                ? EnumBindingEmitter.Create(doc.Schemas, directionality, contractsNamespace)
                : null;
            var hasInvalidParameters = false;
            foreach (var operation in operations)
            {
                foreach (var parameter in operation.Parameters)
                {
                    if (parameter.Location == ParameterLocation.Cookie)
                    {
                        if (cookieBinding is not null && !cookieBinding.CanBindCookie(parameter.Schema, references))
                        {
                            hasInvalidParameters = true;
                            output.ReportDiagnostic(Diagnostic.Create(
                                DiagnosticDescriptors.UnsupportedCookieParameter, CreateOpenApiLocation(openApiFilePath),
                                parameter.Name, operation.OperationId));
                        }
                        continue;
                    }

                    if (parameter.Required || parameter.Location is not (ParameterLocation.Query or ParameterLocation.Header)
                        || parameter.Schema.Reference is null)
                        continue;

                    var typeName = TypeMapper.MapSchema(parameter.Schema, nullable: true,
                        contractsNamespace: contractsNamespace, resolveReference: references);
                    if (HandlerBaseGenerator.GetReferencedParameterDefault(parameter, typeName, references).Error is not { } error)
                        continue;

                    hasInvalidParameters = true;
                    output.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticDescriptors.UnsupportedReferencedParameterDefault,
                        CreateOpenApiLocation(openApiFilePath),
                        parameter.Name, operation.OperationId, openApiFilePath, error));
                }
            }

            if (hasInvalidParameters)
                return false;
        }

        plan = new DocumentPlan(input, operations, contractsNamespace, schemaNameMap, directionality, unionAnalysis, handlerResponses, mappedTypes);
        return true;
    }

    /// <summary>
    /// Emits the DTOs of a document whose project generates <c>Contracts</c>. Returns whether they include
    /// schema unions, which need the union polyfills on <c>net10.0</c>.
    /// </summary>
    internal static bool EmitContracts(GenerationOutput output, DocumentPlan plan)
    {
        var input = plan.Input;
        var doc = input.Document;
        var rootNamespace = input.RootNamespace;
        var specName = input.SpecName;
        var openApiFilePath = input.Path;
        var directionality = plan.Directionality;
        var schemaNameMap = plan.SchemaNameMap;
        var unionAnalysis = plan.UnionAnalysis;

        var hasUnionTypes = false;
        if (input.Layers.HasFlag(GenerationLayers.Contracts) && (doc.Schemas.Count > 0 || unionAnalysis.InlineDefinitions.Any()))
        {
            var dtoResult = DtoGenerator.Generate(doc.Schemas, rootNamespace, specName, directionality, schemaNameMap, unionAnalysis);
            hasUnionTypes = dtoResult.HasUnionTypes;
            if (!string.IsNullOrWhiteSpace(dtoResult.Source))
                output.AddSource(SchemaHintName(specName), dtoResult.Source);

            foreach (var conflict in dtoResult.AllOfConflicts.Distinct())
            {
                output.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticDescriptors.AllOfPropertyConflict,
                    CreateOpenApiLocation(openApiFilePath),
                    conflict.SchemaName,
                    conflict.PropertyName));
            }

            foreach (var collision in dtoResult.GeneratedSymbolCollisions.Distinct())
            {
                output.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticDescriptors.GeneratedSymbolCollision,
                    CreateOpenApiLocation(openApiFilePath),
                    collision));
            }
        }

        return hasUnionTypes;
    }

    /// <summary>Emits the handler base and endpoint configuration base of every operation.</summary>
    internal static void EmitOperations(GenerationOutput output, DocumentPlan plan)
    {
        var input = plan.Input;
        var doc = input.Document;
        var rootNamespace = input.RootNamespace;
        var specName = input.SpecName;
        var openApiFilePath = input.Path;
        var directionality = plan.Directionality;
        var unionAnalysis = plan.UnionAnalysis;
        var contractsNamespace = plan.ContractsNamespace;
        var handlerResponses = plan.HandlerResponses;

        foreach (var op in plan.Operations)
        {
            var handlerBase = TypeMapper.HandlerClassName(op.OperationId);
            var configurationBase = TypeMapper.EndpointConfigurationBaseClassName(op.OperationId);

            foreach (var response in op.Responses.Where(r => r.ContentType is null && r.DeclaredContentTypes.Count > 0))
            {
                output.ReportDiagnostic(Diagnostic.Create(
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
            output.AddSource(OperationHintName(specName, handlerBase), handlerSource);

            foreach (var conflict in handlerConflicts.Distinct())
            {
                output.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticDescriptors.AllOfPropertyConflict,
                    CreateOpenApiLocation(openApiFilePath),
                    conflict.SchemaName,
                    conflict.PropertyName));
            }

            foreach (var shape in handlerMultipartShapes.Distinct())
            {
                output.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticDescriptors.UnsupportedMultipartFormShape,
                    CreateOpenApiLocation(openApiFilePath),
                    shape.PropertyName,
                    shape.FormRecordTypeName));
            }

            // Generate endpoint configuration base
            var configurationSource = EndpointConfigurationGenerator.Generate(op, rootNamespace, specName);
            output.AddSource(OperationHintName(specName, configurationBase), configurationSource);
        }
    }

    /// <summary>
    /// The generated JSON context of a document that generates endpoints: its type name and payload types, or
    /// <see langword="null"/> when the document has no JSON payloads.
    /// </summary>
    internal static GeneratedJsonContext? PlanJsonContext(DocumentPlan plan)
    {
        var input = plan.Input;
        var payloads = JsonContextGenerator.CollectPayloadTypes(plan.Operations, input.RootNamespace, input.SpecName,
            plan.ContractsNamespace, plan.Directionality, plan.UnionAnalysis, input.Document.Schemas, plan.MappedTypes);
        return payloads.Count == 0
            ? null
            : new GeneratedJsonContext(JsonContextGenerator.ContextTypeName(input.RootNamespace, input.SpecName), payloads);
    }

    /// <summary>Emits a document's JSON context (see <see cref="JsonContextGenerator"/>).</summary>
    internal static void EmitJsonContext(GenerationOutput output, DocumentPlan plan, GeneratedJsonContext context)
    {
        var input = plan.Input;
        output.AddSource(InfrastructureHintName(input.SpecName, "JsonContext"), JsonContextGenerator.Generate(input.RootNamespace, input.SpecName, context.PayloadTypes));
    }

    /// <summary>
    /// Emits the endpoint mapping of a document; with <paramref name="shapes"/> (the regular phase), also the
    /// implementation of its partial methods. Returns the operations bound by the framework's complex form mapper.
    /// </summary>
    internal static EndpointMappingGenerator.Result PlanEndpointMapping(
        DocumentPlan plan, IReadOnlyDictionary<string, ClrConstructionShape>? shapes, bool mapRuntimeFormsEarly, bool twoPhase)
    {
        var input = plan.Input;
        return EndpointMappingGenerator.Generate(plan.Operations, input.RootNamespace, input.SpecName, plan.Directionality,
            input.Document.Schemas, plan.ContractsNamespace, plan.UnionAnalysis, shapes, mapRuntimeFormsEarly, twoPhase);
    }

    internal static void EmitEndpointMapping(GenerationOutput output, DocumentPlan plan, EndpointMappingGenerator.Result mapping)
    {
        var specName = plan.Input.SpecName;
        output.AddSource(InfrastructureHintName(specName, "EndpointMapping"), mapping.Mapping);
        if (mapping.Construction is not null)
            output.AddSource(InfrastructureHintName(specName, "MappedForms"), mapping.Construction, GeneratedSourceKind.Registration);
    }

    internal static bool TryParseGenerationLayers(string? value, out GenerationLayers layers)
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
        GenerationOutput output,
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
            output.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.ReferencedContractsMismatch,
                location,
                input.SpecName,
                stale.AssemblyName));
            return false;
        }

        output.ReportDiagnostic(Diagnostic.Create(
            DiagnosticDescriptors.MissingReferencedContracts,
            location,
            input.SpecName,
            matches.Count == 0
                ? "no referenced assembly generates its Contracts"
                : $"several referenced assemblies generate its Contracts: {string.Join(", ", matches.Select(m => m.AssemblyName))}"));
        return false;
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
}