using MinimalOpenAPI.Abstractions;
using MinimalOpenAPI.Abstractions.Models;

using YamlDotNet.RepresentationModel;

namespace MinimalOpenAPI.Parser.Yaml;

/// <summary>
/// Parses OpenAPI 3.x YAML documents using YamlDotNet.
/// </summary>
public sealed class YamlOpenApiParser : IOpenApiParser
{
    /// <inheritdoc/>
    public bool CanParse(OpenApiParserRequest request) =>
        request.Format == OpenApiFormat.Yaml;

    /// <inheritdoc/>
    public System.Threading.Tasks.Task<OpenApiDocument> ParseAsync(string content, System.Threading.CancellationToken cancellationToken = default)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(content));

        if (stream.Documents.Count == 0)
            return System.Threading.Tasks.Task.FromResult(new OpenApiDocument());

        var root = (YamlMappingNode)stream.Documents[0].RootNode;
        return System.Threading.Tasks.Task.FromResult(ExtractDocument(root));
    }

    private static OpenApiDocument ExtractDocument(YamlMappingNode root)
    {
        var openApiVersion = ParseVersion(GetString(root, "openapi"));
        return new OpenApiDocument
        {
            OpenApiVersion = openApiVersion,
            Title = GetString(root, "info", "title") ?? string.Empty,
            Version = GetString(root, "info", "version") ?? "1.0.0",
            Schemas = ExtractSchemas(root, openApiVersion),
            ComponentParameters = ExtractComponentParameters(root, openApiVersion),
            Operations = ExtractOperations(root, openApiVersion)
        };
    }

    // ── Version detection ─────────────────────────────────────────────────

    private static Version? ParseVersion(string? versionString)
    {
        if (versionString is null) return null;
        return Version.TryParse(versionString, out var v) ? v : null;
    }

    // ── Schemas ───────────────────────────────────────────────────────────

    private static Dictionary<string, OpenApiSchema> ExtractSchemas(YamlMappingNode root, Version? version)
    {
        var result = new Dictionary<string, OpenApiSchema>(StringComparer.Ordinal);
        var schemasNode = GetMapping(root, "components", "schemas");
        if (schemasNode is null) return result;

        foreach (var entry in schemasNode.Children)
        {
            result[Scalar(entry.Key)] = ExtractSchema((YamlMappingNode)entry.Value, version);
        }
        return result;
    }

    // ── Component parameters ──────────────────────────────────────────────

    private static Dictionary<string, OpenApiParameter> ExtractComponentParameters(YamlMappingNode root, Version? version)
    {
        var result = new Dictionary<string, OpenApiParameter>(StringComparer.Ordinal);
        var paramsNode = GetMapping(root, "components", "parameters");
        if (paramsNode is null) return result;

        foreach (var entry in paramsNode.Children)
        {
            var key = Scalar(entry.Key);
            if (entry.Value is YamlMappingNode paramNode)
                result[key] = ExtractInlineParameter(paramNode, version);
        }
        return result;
    }

    private static OpenApiSchema ExtractSchema(YamlMappingNode node, Version? version)
    {
        if (GetNullableReference(node, version) is { } nullableReference)
        {
            return new OpenApiSchema
            {
                Reference = ResolveRef(nullableReference),
                RawReference = nullableReference,
                Nullable = true,
                ReadOnly = GetBool(node, "readOnly"),
                WriteOnly = GetBool(node, "writeOnly"),
                Default = GetString(node, "default"),
                DefaultKind = GetDefaultKind(node),
                HasNonScalarDefault = HasNonScalarDefault(node)
            };
        }

        var refValue = GetString(node, "$ref");
        if (refValue is not null)
            return new OpenApiSchema
            {
                Reference = ResolveRef(refValue),
                RawReference = refValue,
                Default = version is { Major: 3, Minor: 1 } ? GetString(node, "default") : null,
                DefaultKind = version is { Major: 3, Minor: 1 } ? GetDefaultKind(node) : null,
                HasNonScalarDefault = version is { Major: 3, Minor: 1 } && HasNonScalarDefault(node),
                OneOf = ExtractCompositionSchemas(node, "oneOf", version),
                AnyOf = ExtractCompositionSchemas(node, "anyOf", version)
            };

        var properties = new Dictionary<string, OpenApiSchema>(StringComparer.Ordinal);
        var propsNode = GetMapping(node, "properties");
        if (propsNode is not null)
        {
            foreach (var entry in propsNode.Children)
                properties[Scalar(entry.Key)] = ExtractSchema((YamlMappingNode)entry.Value, version);
        }

        var required = new List<string>();
        var requiredNode = GetSequence(node, "required");
        if (requiredNode is not null)
        {
            foreach (var item in requiredNode.Children)
                required.Add(Scalar(item));
        }

        List<string>? enumValues = null;
        var enumNode = GetSequence(node, "enum");
        if (enumNode is not null)
        {
            enumValues = new List<string>();
            foreach (var item in enumNode.Children)
                enumValues.Add(Scalar(item));
        }

        // OpenAPI 3.1 allows 'type' to be an array, e.g. ["string", "null"].
        // Normalise to a single type string + Nullable flag so the rest of the
        // pipeline can treat all versions uniformly.
        var (resolvedType, nullableFromTypeArray) = GetTypeInfo(node);

        return new OpenApiSchema
        {
            Type = resolvedType,
            Format = GetString(node, "format"),
            Nullable = GetBool(node, "nullable") || nullableFromTypeArray,
            ReadOnly = GetBool(node, "readOnly"),
            WriteOnly = GetBool(node, "writeOnly"),
            AllOf = ExtractAllOfSchemas(node, version),
            OneOf = ExtractCompositionSchemas(node, "oneOf", version),
            AnyOf = ExtractCompositionSchemas(node, "anyOf", version),
            Discriminator = ExtractDiscriminator(node),
            Properties = properties,
            Required = required,
            Items = ExtractItemsSchema(node, version),
            Enum = enumValues,
            MinLength = GetNullableInt(node, "minLength"),
            MaxLength = GetNullableInt(node, "maxLength"),
            Pattern = GetString(node, "pattern"),
            Minimum = GetNullableDouble(node, "minimum"),
            Maximum = GetNullableDouble(node, "maximum"),
            MinimumLiteral = GetString(node, "minimum"),
            MaximumLiteral = GetString(node, "maximum"),
            MinItems = GetNullableInt(node, "minItems"),
            MaxItems = GetNullableInt(node, "maxItems"),
            AdditionalProperties = ExtractAdditionalPropertiesSchema(node, version),
            AdditionalPropertiesAllowed = GetAdditionalPropertiesAllowed(node),
            Default = GetString(node, "default"),
            DefaultKind = GetDefaultKind(node),
            HasNonScalarDefault = HasNonScalarDefault(node),
            // 'const' is a JSON Schema keyword that OpenAPI 3.0 schema objects do not define.
            Const = SupportsConst(version) && GetScalarKind(node, "const") is not null ? GetString(node, "const") : null,
            ConstKind = SupportsConst(version) ? GetScalarKind(node, "const") : null
        };
    }

    private static bool SupportsConst(Version? version)
        => version is not null && version >= new Version(3, 1);

    private static string? GetNullableReference(YamlMappingNode node, Version? version)
    {
        if (version is not { Major: 3, Minor: 0 or 1 })
            return null;

        var composition = version.Minor == 0 ? "allOf" : "anyOf";
        if (GetSequence(node, composition)?.Children is not { } alternatives)
            return null;

        foreach (var key in node.Children.Keys.Select(Scalar))
        {
            if (key != composition && key is not
                ("title" or "description" or "readOnly" or "writeOnly" or "default" or "example" or "examples" or "deprecated")
                && !(version.Minor == 0 && key == "nullable")
                && !key.StartsWith("x-", StringComparison.Ordinal))
                return null;
        }

        if (version.Minor == 0)
            return GetBool(node, "nullable") && alternatives.Count == 1
                && alternatives[0] is YamlMappingNode { Children.Count: 1 } target
                ? GetString(target, "$ref") : null;

        return alternatives.Count == 2 && alternatives[0] is YamlMappingNode { Children.Count: 1 } first
            && alternatives[1] is YamlMappingNode { Children.Count: 1 } second
            ? (GetString(first, "type") == "null" ? GetString(second, "$ref")
                : GetString(second, "type") == "null" ? GetString(first, "$ref") : null)
            : null;
    }

    private static List<OpenApiSchema> ExtractAllOfSchemas(YamlMappingNode node, Version? version)
    {
        var allOf = new List<OpenApiSchema>();
        var allOfNode = GetSequence(node, "allOf");
        if (allOfNode is null)
            return allOf;

        foreach (var item in allOfNode.Children)
        {
            if (item is YamlMappingNode schemaNode)
                allOf.Add(ExtractSchema(schemaNode, version));
        }

        return allOf;
    }

    private static List<OpenApiSchema>? ExtractCompositionSchemas(YamlMappingNode node, string keyword, Version? version)
    {
        if (!node.Children.TryGetValue(new YamlScalarNode(keyword), out var value))
            return null;

        // The position and number of alternatives are part of the contract, so a malformed entry is
        // reported instead of skipped: skipping would silently change the union's cases.
        if (value is not YamlSequenceNode alternatives)
            throw new FormatException($"'{keyword}' must be an array of schema objects.");

        var schemas = new List<OpenApiSchema>(alternatives.Children.Count);
        for (var i = 0; i < alternatives.Children.Count; i++)
        {
            if (alternatives.Children[i] is not YamlMappingNode schemaNode)
                throw new FormatException($"'{keyword}' alternative {i + 1} is not a schema object.");
            schemas.Add(ExtractSchema(schemaNode, version));
        }

        return schemas;
    }

    private static OpenApiDiscriminator? ExtractDiscriminator(YamlMappingNode node)
    {
        var discriminatorNode = GetMapping(node, "discriminator");
        if (discriminatorNode is null)
            return null;

        var mapping = new Dictionary<string, string>(StringComparer.Ordinal);
        var mappingNode = GetMapping(discriminatorNode, "mapping");
        if (mappingNode is not null)
        {
            foreach (var entry in mappingNode.Children)
            {
                if (entry.Value is YamlScalarNode scalar && scalar.Value is { } reference)
                    mapping[Scalar(entry.Key)] = reference;
            }
        }

        return new OpenApiDiscriminator
        {
            PropertyName = GetString(discriminatorNode, "propertyName"),
            Mapping = mapping
        };
    }

    private static OpenApiSchema? ExtractAdditionalPropertiesSchema(YamlMappingNode node, Version? version)
    {
        // additionalProperties can be a boolean (true/false) or a schema object.
        // We only handle the schema-object form here; the boolean form is handled separately.
        var additionalPropsNode = GetMapping(node, "additionalProperties");
        return additionalPropsNode is not null ? ExtractSchema(additionalPropsNode, version) : null;
    }

    private static bool GetAdditionalPropertiesAllowed(YamlMappingNode node)
    {
        if (!node.Children.TryGetValue(new YamlScalarNode("additionalProperties"), out var apNode))
            return false;
        return apNode is YamlScalarNode scalar && (scalar.Value is "true" or "True" or "TRUE");
    }

    private static OpenApiSchema? ExtractItemsSchema(YamlMappingNode node, Version? version)
    {
        var itemsNode = GetMapping(node, "items");
        return itemsNode is not null ? ExtractSchema(itemsNode, version) : null;
    }

    // ── Operations ────────────────────────────────────────────────────────

    private static readonly string[] HttpMethods =
        { "get", "post", "put", "patch", "delete", "head", "options", "trace" };

    private static List<OpenApiOperation> ExtractOperations(YamlMappingNode root, Version? version)
    {
        var result = new List<OpenApiOperation>();
        var pathsNode = GetMapping(root, "paths");
        if (pathsNode is null) return result;

        var componentResponses = GetMapping(root, "components", "responses");

        foreach (var pathEntry in pathsNode.Children)
        {
            var route = Scalar(pathEntry.Key);
            var pathItem = (YamlMappingNode)pathEntry.Value;
            var pathParameters = ExtractParameters(pathItem, version);

            foreach (var method in HttpMethods)
            {
                var opNode = GetMapping(pathItem, method);
                if (opNode is null) continue;

                result.Add(ExtractOperation(opNode, method.ToUpperInvariant(), route, pathParameters, componentResponses, version));
            }
        }

        return result;
    }

    private static OpenApiOperation ExtractOperation(
        YamlMappingNode opNode,
        string method,
        string route,
        IReadOnlyList<OpenApiParameter> pathParameters,
        YamlMappingNode? componentResponses,
        Version? version)
    {
        var tagsNode = GetSequence(opNode, "tags");
        var tags = new List<string>();
        if (tagsNode is not null)
        {
            foreach (var item in tagsNode.Children)
                tags.Add(Scalar(item));
        }

        var operationParameters = ExtractParameters(opNode, version);
        var parameters = new List<OpenApiParameter>(pathParameters.Count + operationParameters.Count);
        parameters.AddRange(pathParameters);
        parameters.AddRange(operationParameters);

        return new OpenApiOperation
        {
            OperationId = GetString(opNode, "operationId") ?? BuildOperationId(method, route),
            HttpMethod = method,
            Route = route,
            Summary = GetString(opNode, "summary"),
            Description = GetString(opNode, "description"),
            Tags = tags,
            Parameters = parameters,
            RequestBody = ExtractRequestBody(opNode, version),
            Responses = ExtractResponses(opNode, componentResponses, version)
        };
    }

    private static List<OpenApiParameter> ExtractParameters(YamlMappingNode opNode, Version? version)
    {
        var result = new List<OpenApiParameter>();
        var paramsNode = GetSequence(opNode, "parameters");
        if (paramsNode is null) return result;

        foreach (var item in paramsNode.Children)
        {
            if (item is not YamlMappingNode paramNode) continue;

            // Check for a $ref entry
            var refValue = GetString(paramNode, "$ref");
            if (refValue is not null)
            {
                result.Add(new OpenApiParameter { Reference = refValue });
                continue;
            }

            result.Add(ExtractInlineParameter(paramNode, version));
        }

        return result;
    }

    private static OpenApiParameter ExtractInlineParameter(YamlMappingNode paramNode, Version? version)
    {
        var inStr = GetString(paramNode, "in") ?? "query";
        var location = inStr.ToLowerInvariant() switch
        {
            "path" => ParameterLocation.Path,
            "header" => ParameterLocation.Header,
            "cookie" => ParameterLocation.Cookie,
            _ => ParameterLocation.Query
        };

        var schemaNode = GetMapping(paramNode, "schema");
        return new OpenApiParameter
        {
            Name = GetString(paramNode, "name") ?? string.Empty,
            Location = location,
            Required = GetBool(paramNode, "required"),
            Schema = schemaNode is not null ? ExtractSchema(schemaNode, version) : new OpenApiSchema()
        };
    }

    private static OpenApiRequestBody? ExtractRequestBody(YamlMappingNode opNode, Version? version)
    {
        var bodyNode = GetMapping(opNode, "requestBody");
        if (bodyNode is null) return null;

        TryGetSupportedRequestBodyContent(bodyNode, out var contentType, out var mediaTypeNode);
        var schemaNode = mediaTypeNode is not null ? GetMapping(mediaTypeNode, "schema") : null;
        return new OpenApiRequestBody
        {
            Required = GetBool(bodyNode, "required"),
            ContentType = contentType,
            Schema = schemaNode is not null ? ExtractSchema(schemaNode, version) : null
        };
    }

    private static bool TryGetSupportedRequestBodyContent(
        YamlMappingNode bodyNode,
        out string? contentType,
        out YamlMappingNode? mediaTypeNode)
    {
        contentType = null;
        mediaTypeNode = null;

        var contentNode = GetMapping(bodyNode, "content");
        if (contentNode is null) return false;

        if (GetMapping(contentNode, "application/json") is { } jsonNode)
        {
            contentType = "application/json";
            mediaTypeNode = jsonNode;
            return true;
        }

        if (GetMapping(contentNode, "multipart/form-data") is { } multipartNode)
        {
            contentType = "multipart/form-data";
            mediaTypeNode = multipartNode;
            return true;
        }

        return false;
    }

    private static List<OpenApiResponse> ExtractResponses(YamlMappingNode opNode, YamlMappingNode? componentResponses, Version? version)
    {
        var result = new List<OpenApiResponse>();
        var responsesNode = GetMapping(opNode, "responses");
        if (responsesNode is null) return result;

        foreach (var entry in responsesNode.Children)
        {
            if (!int.TryParse(Scalar(entry.Key), out var statusCode)) continue;

            var declaredNode = (YamlMappingNode)entry.Value;
            var responseNode = ResolveResponseNode(declaredNode, componentResponses, out var unresolvedReference);
            if (responseNode is null)
            {
                result.Add(new OpenApiResponse
                {
                    StatusCode = statusCode,
                    Description = GetString(declaredNode, "description") ?? string.Empty,
                    Reference = unresolvedReference
                });
                continue;
            }

            var schemaNode = TryGetSupportedResponseContent(responseNode, out var contentType, out var mediaTypeNode)
                ? GetMapping(mediaTypeNode!, "schema")
                : null;
            result.Add(new OpenApiResponse
            {
                StatusCode = statusCode,
                // A Reference Object's own description overrides the referenced component's.
                Description = GetString(declaredNode, "description") ?? GetString(responseNode, "description") ?? string.Empty,
                ContentType = contentType,
                DeclaredContentTypes = GetDeclaredContentTypes(responseNode),
                Schema = schemaNode is not null ? ExtractSchema(schemaNode, version) : null
            });
        }

        return result;
    }

    private const string ComponentResponsesPrefix = "#/components/responses/";

    /// <summary>
    /// Follows a response's <c>$ref</c> chain to a response declared under <c>components/responses</c>.
    /// Returns the node itself when it is not a reference, or <see langword="null"/> with the
    /// offending reference when the chain is external, missing or cyclic.
    /// </summary>
    private static YamlMappingNode? ResolveResponseNode(
        YamlMappingNode node,
        YamlMappingNode? componentResponses,
        out string? unresolvedReference)
    {
        unresolvedReference = null;
        var visited = new HashSet<string>(StringComparer.Ordinal);

        while (GetString(node, "$ref") is { } refValue)
        {
            if (!refValue.StartsWith(ComponentResponsesPrefix, StringComparison.Ordinal)
                || !visited.Add(refValue)
                || componentResponses is null
                || GetMapping(componentResponses, refValue.Substring(ComponentResponsesPrefix.Length)) is not { } target)
            {
                unresolvedReference = refValue;
                return null;
            }

            node = target;
        }

        return node;
    }

    private static List<string> GetDeclaredContentTypes(YamlMappingNode responseNode)
    {
        var contentNode = GetMapping(responseNode, "content");
        if (contentNode is null) return [];

        return contentNode.Children.Keys
            .Select(Scalar)
            .Where(mediaType => !string.IsNullOrEmpty(mediaType))
            .Select(mediaType => mediaType!)
            .ToList();
    }

    /// <summary>
    /// Selects the response media type the generator supports: <c>application/json</c> first,
    /// then <c>application/problem+json</c>, then the first binary/file media type in document order.
    /// </summary>
    private static bool TryGetSupportedResponseContent(
        YamlMappingNode responseNode,
        out string? contentType,
        out YamlMappingNode? mediaTypeNode)
    {
        contentType = null;
        mediaTypeNode = null;

        var contentNode = GetMapping(responseNode, "content");
        if (contentNode is null) return false;

        if (GetMapping(contentNode, "application/json") is { } jsonNode)
        {
            contentType = "application/json";
            mediaTypeNode = jsonNode;
            return true;
        }

        if (GetMapping(contentNode, "application/problem+json") is { } problemNode)
        {
            contentType = "application/problem+json";
            mediaTypeNode = problemNode;
            return true;
        }

        foreach (var entry in contentNode.Children)
        {
            var mediaType = Scalar(entry.Key);
            if (string.IsNullOrEmpty(mediaType)) continue;

            var node = entry.Value as YamlMappingNode;
            var schemaNode = node is not null ? GetMapping(node, "schema") : null;
            var isBinarySchema = schemaNode is not null
                && string.Equals(GetTypeInfo(schemaNode).type, "string", StringComparison.OrdinalIgnoreCase)
                && string.Equals(GetString(schemaNode, "format"), "binary", StringComparison.OrdinalIgnoreCase);

            if (!IsFileResponseMediaType(mediaType!, isBinarySchema)) continue;

            contentType = mediaType;
            mediaTypeNode = node ?? new YamlMappingNode();
            return true;
        }

        return false;
    }

    /// <summary>
    /// Returns <see langword="true"/> for binary/file response media types: <c>application/octet-stream</c>,
    /// <c>application/pdf</c>, <c>image/*</c>, <c>audio/*</c> and <c>video/*</c>, plus any other
    /// non-JSON, non-multipart media type whose schema is <c>type: string, format: binary</c>.
    /// </summary>
    private static bool IsFileResponseMediaType(string mediaType, bool isBinarySchema)
    {
        var essence = mediaType.Split(';')[0].Trim().ToLowerInvariant();
        if (essence is "application/octet-stream" or "application/pdf"
            || essence.StartsWith("image/", StringComparison.Ordinal)
            || essence.StartsWith("audio/", StringComparison.Ordinal)
            || essence.StartsWith("video/", StringComparison.Ordinal))
            return true;

        return isBinarySchema
            && essence != "application/json"
            && !essence.EndsWith("+json", StringComparison.Ordinal)
            && !essence.StartsWith("multipart/", StringComparison.Ordinal);
    }

    // ── YamlDotNet helpers ────────────────────────────────────────────────

    /// <summary>
    /// Returns the resolved type name and whether the type array contained <c>"null"</c>.
    /// Handles both a plain scalar <c>type: string</c> (3.0) and the JSON Schema 2020-12
    /// array form <c>type: [string, "null"]</c> (3.1).
    /// </summary>
    private static (string? type, bool nullableFromTypeArray) GetTypeInfo(YamlMappingNode node)
    {
        if (!node.Children.TryGetValue(new YamlScalarNode("type"), out var typeNode))
            return (null, false);

        if (typeNode is YamlScalarNode scalar)
            return (scalar.Value, false);

        // OpenAPI 3.1 type array: e.g. [string, "null"]
        if (typeNode is YamlSequenceNode sequence)
        {
            var types = new List<string>();
            foreach (var child in sequence.Children)
            {
                if (child is YamlScalarNode s && s.Value is not null)
                    types.Add(s.Value);
            }
            var hasNull = types.Remove("null");
            return (types.Count > 0 ? types[0] : null, hasNull);
        }

        return (null, false);
    }

    private static string? GetString(YamlMappingNode node, params string[] path)
    {
        var current = (YamlNode)node;
        foreach (var key in path)
        {
            if (current is not YamlMappingNode mapping) return null;
            if (!mapping.Children.TryGetValue(new YamlScalarNode(key), out current!)) return null;
        }
        return current is YamlScalarNode scalar ? scalar.Value : null;
    }

    private static bool HasNonScalarDefault(YamlMappingNode node)
        => node.Children.TryGetValue(new YamlScalarNode("default"), out var value)
            && (value is not YamlScalarNode scalar
                || (scalar.Tag.IsEmpty
                    ? scalar.Style == YamlDotNet.Core.ScalarStyle.Plain && scalar.Value is null or "" or "~" or "null" or "Null" or "NULL"
                    : scalar.Tag.Value == "tag:yaml.org,2002:null"));

    private static SchemaDefaultKind? GetDefaultKind(YamlMappingNode node) => GetScalarKind(node, "default");

    private static SchemaDefaultKind? GetScalarKind(YamlMappingNode node, string key)
    {
        if (!node.Children.TryGetValue(new YamlScalarNode(key), out var child) || child is not YamlScalarNode scalar)
            return null;

        if (!scalar.Tag.IsEmpty)
            return scalar.Tag.Value switch
            {
                "tag:yaml.org,2002:int" or "tag:yaml.org,2002:float" => SchemaDefaultKind.Number,
                "tag:yaml.org,2002:bool" => SchemaDefaultKind.Boolean,
                "tag:yaml.org,2002:null" => null,
                _ => SchemaDefaultKind.String
            };

        if (scalar.Style != YamlDotNet.Core.ScalarStyle.Plain)
            return SchemaDefaultKind.String;

        return scalar.Value switch
        {
            "true" or "True" or "TRUE" or "false" or "False" or "FALSE" => SchemaDefaultKind.Boolean,
            null or "" or "~" or "null" or "Null" or "NULL" => null,
            { } text when IsYamlNumber(text) => SchemaDefaultKind.Number,
            _ => SchemaDefaultKind.String
        };
    }

    private static bool IsYamlNumber(string text)
        => System.Text.RegularExpressions.Regex.IsMatch(text,
            @"\A(?:0o[0-7]+|0x[0-9a-fA-F]+|[-+]?(?:(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][-+]?[0-9]+)?|\.(?:inf|Inf|INF))|\.(?:nan|NaN|NAN))\z");

    private static bool GetBool(YamlMappingNode node, string key)
    {
        var value = GetString(node, key);
        return value is "true" or "True" or "TRUE";
    }

    private static int? GetNullableInt(YamlMappingNode node, string key)
    {
        var value = GetString(node, key);
        return value is not null && int.TryParse(value, out var i) ? i : null;
    }

    private static double? GetNullableDouble(YamlMappingNode node, string key)
    {
        var value = GetString(node, key);
        return value is not null && double.TryParse(
            value,
            System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture,
            out var d) ? d : null;
    }

    private static YamlMappingNode? GetMapping(YamlMappingNode node, params string[] path)
    {
        var current = (YamlNode)node;
        foreach (var key in path)
        {
            if (current is not YamlMappingNode mapping) return null;
            if (!mapping.Children.TryGetValue(new YamlScalarNode(key), out current!)) return null;
        }
        return current as YamlMappingNode;
    }

    private static YamlSequenceNode? GetSequence(YamlMappingNode node, string key)
    {
        if (!node.Children.TryGetValue(new YamlScalarNode(key), out var child)) return null;
        return child as YamlSequenceNode;
    }

    private static string Scalar(YamlNode node) =>
        node is YamlScalarNode s ? (s.Value ?? string.Empty) : string.Empty;

    // ── Utilities ─────────────────────────────────────────────────────────

    private static string BuildOperationId(string method, string route)
    {
        var parts = route.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
        var name = string.Concat(Array.ConvertAll(parts, p =>
        {
            if (string.IsNullOrEmpty(p) || (p.StartsWith("{") && p.EndsWith("}")))
                return string.Empty;
            return char.ToUpperInvariant(p[0]) + p.Substring(1);
        }));
        return char.ToLowerInvariant(method[0]) + method.Substring(1).ToLowerInvariant() + name;
    }

    private static string ResolveRef(string refValue)
    {
        const string prefix = "#/components/schemas/";
        return refValue.StartsWith(prefix, StringComparison.Ordinal)
            ? refValue.Substring(prefix.Length).Replace("~1", "/").Replace("~0", "~")
            : refValue;
    }
}