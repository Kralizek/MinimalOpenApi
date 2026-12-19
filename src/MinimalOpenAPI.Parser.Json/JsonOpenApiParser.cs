using System.Text.Json;
using System.Text.Json.Nodes;

using MinimalOpenAPI.Abstractions;
using MinimalOpenAPI.Abstractions.Models;

namespace MinimalOpenAPI.Parser.Json;

/// <summary>
/// Parses OpenAPI 3.x JSON documents using System.Text.Json.
/// </summary>
public sealed class JsonOpenApiParser : IOpenApiParser
{
    /// <inheritdoc/>
    public bool CanParse(OpenApiParserRequest request) =>
        request.Format == OpenApiFormat.Json;

    /// <inheritdoc/>
    public System.Threading.Tasks.Task<OpenApiDocument> ParseAsync(string content, System.Threading.CancellationToken cancellationToken = default)
    {
        var root = JsonNode.Parse(content)?.AsObject();
        if (root is null)
            return System.Threading.Tasks.Task.FromResult(new OpenApiDocument());

        return System.Threading.Tasks.Task.FromResult(ExtractDocument(root));
    }

    private static OpenApiDocument ExtractDocument(JsonObject root)
    {
        return new OpenApiDocument
        {
            OpenApiVersion = ParseVersion(GetString(root, "openapi")),
            Title = GetString(root, "info", "title") ?? string.Empty,
            Version = GetString(root, "info", "version") ?? "1.0.0",
            Schemas = ExtractSchemas(root),
            ComponentParameters = ExtractComponentParameters(root),
            Operations = ExtractOperations(root)
        };
    }

    // ── Version detection ─────────────────────────────────────────────────

    private static Version? ParseVersion(string? versionString)
    {
        if (versionString is null) return null;
        return Version.TryParse(versionString, out var v) ? v : null;
    }

    // ── Schemas ───────────────────────────────────────────────────────────

    private static Dictionary<string, OpenApiSchema> ExtractSchemas(JsonObject root)
    {
        var result = new Dictionary<string, OpenApiSchema>(StringComparer.Ordinal);
        var schemasNode = GetObject(root, "components", "schemas");
        if (schemasNode is null) return result;

        foreach (var entry in schemasNode)
        {
            if (entry.Value?.AsObject() is { } schemaObj)
                result[entry.Key] = ExtractSchema(schemaObj);
        }
        return result;
    }

    // ── Component parameters ──────────────────────────────────────────────

    private static Dictionary<string, OpenApiParameter> ExtractComponentParameters(JsonObject root)
    {
        var result = new Dictionary<string, OpenApiParameter>(StringComparer.Ordinal);
        var paramsNode = GetObject(root, "components", "parameters");
        if (paramsNode is null) return result;

        foreach (var entry in paramsNode)
        {
            if (entry.Value?.AsObject() is { } paramObj)
                result[entry.Key] = ExtractInlineParameter(paramObj);
        }
        return result;
    }

    private static OpenApiSchema ExtractSchema(JsonObject node)
    {
        if (node.Root is JsonObject root
            && GetNullableReference(node, ParseVersion(GetString(root, "openapi"))) is { } nullableReference)
        {
            return new OpenApiSchema
            {
                Reference = ResolveRef(nullableReference),
                RawReference = nullableReference,
                Nullable = true,
                ReadOnly = GetBool(node, "readOnly"),
                WriteOnly = GetBool(node, "writeOnly"),
                Default = GetDefaultAsString(node),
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
                Default = AllowsSchemaReferenceSiblings(node) ? GetDefaultAsString(node) : null,
                DefaultKind = AllowsSchemaReferenceSiblings(node) ? GetDefaultKind(node) : null,
                HasNonScalarDefault = AllowsSchemaReferenceSiblings(node) && HasNonScalarDefault(node),
                OneOf = ExtractCompositionSchemas(node, "oneOf"),
                AnyOf = ExtractCompositionSchemas(node, "anyOf")
            };

        var properties = new Dictionary<string, OpenApiSchema>(StringComparer.Ordinal);
        var propsNode = GetObject(node, "properties");
        if (propsNode is not null)
        {
            foreach (var entry in propsNode)
            {
                if (entry.Value?.AsObject() is { } propObj)
                    properties[entry.Key] = ExtractSchema(propObj);
            }
        }

        var required = new List<string>();
        var requiredNode = GetArray(node, "required");
        if (requiredNode is not null)
        {
            foreach (var item in requiredNode)
            {
                if (item?.GetValue<string>() is { } s)
                    required.Add(s);
            }
        }

        List<string>? enumValues = null;
        var enumNode = GetArray(node, "enum");
        if (enumNode is not null)
        {
            enumValues = new List<string>();
            foreach (var item in enumNode)
            {
                if (item?.GetValue<string>() is { } s)
                    enumValues.Add(s);
            }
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
            AllOf = ExtractAllOfSchemas(node),
            OneOf = ExtractCompositionSchemas(node, "oneOf"),
            AnyOf = ExtractCompositionSchemas(node, "anyOf"),
            Discriminator = ExtractDiscriminator(node),
            Properties = properties,
            Required = required,
            Items = ExtractItemsSchema(node),
            Enum = enumValues,
            MinLength = GetNullableInt(node, "minLength"),
            MaxLength = GetNullableInt(node, "maxLength"),
            Pattern = GetString(node, "pattern"),
            Minimum = GetNullableDouble(node, "minimum"),
            Maximum = GetNullableDouble(node, "maximum"),
            MinimumLiteral = GetNumericLiteral(node, "minimum"),
            MaximumLiteral = GetNumericLiteral(node, "maximum"),
            MinItems = GetNullableInt(node, "minItems"),
            MaxItems = GetNullableInt(node, "maxItems"),
            AdditionalProperties = ExtractAdditionalPropertiesSchema(node),
            AdditionalPropertiesAllowed = GetAdditionalPropertiesAllowed(node),
            Default = GetDefaultAsString(node),
            DefaultKind = GetDefaultKind(node),
            HasNonScalarDefault = HasNonScalarDefault(node),
            // 'const' is a JSON Schema keyword that OpenAPI 3.0 schema objects do not define.
            Const = SupportsConst(node) ? GetScalarAsString(node, "const") : null,
            ConstKind = SupportsConst(node) ? GetScalarKind(node, "const") : null
        };
    }

    private static bool SupportsConst(JsonObject node)
        => node.ContainsKey("const") && node.Root is JsonObject root
            && ParseVersion(GetString(root, "openapi")) is { } version && version >= new Version(3, 1);

    private static string? GetNullableReference(JsonObject node, Version? version)
    {
        if (version is not { Major: 3, Minor: 0 or 1 })
            return null;

        var composition = version.Minor == 0 ? "allOf" : "anyOf";
        if (GetArray(node, composition) is not { } alternatives)
            return null;

        foreach (var entry in node)
        {
            if (entry.Key != composition && entry.Key is not
                ("title" or "description" or "readOnly" or "writeOnly" or "default" or "example" or "examples" or "deprecated")
                && !(version.Minor == 0 && entry.Key == "nullable")
                && !entry.Key.StartsWith("x-", StringComparison.Ordinal))
                return null;
        }

        if (version.Minor == 0)
            return GetBool(node, "nullable") && alternatives.Count == 1 && alternatives[0] is JsonObject { Count: 1 } target
                ? GetString(target, "$ref") : null;

        return alternatives.Count == 2 && alternatives[0] is JsonObject { Count: 1 } first
            && alternatives[1] is JsonObject { Count: 1 } second
            ? (GetString(first, "type") == "null" ? GetString(second, "$ref")
                : GetString(second, "type") == "null" ? GetString(first, "$ref") : null)
            : null;
    }

    private static List<OpenApiSchema> ExtractAllOfSchemas(JsonObject node)
    {
        var allOf = new List<OpenApiSchema>();
        var allOfNode = GetArray(node, "allOf");
        if (allOfNode is null)
            return allOf;

        foreach (var item in allOfNode)
        {
            if (item?.AsObject() is { } schemaObj)
                allOf.Add(ExtractSchema(schemaObj));
        }

        return allOf;
    }

    private static List<OpenApiSchema>? ExtractCompositionSchemas(JsonObject node, string keyword)
    {
        if (!node.TryGetPropertyValue(keyword, out var value))
            return null;

        // The position and number of alternatives are part of the contract, so a malformed entry is
        // reported instead of skipped: skipping would silently change the union's cases.
        if (value is not JsonArray alternatives)
            throw new FormatException($"'{keyword}' must be an array of schema objects.");

        var schemas = new List<OpenApiSchema>(alternatives.Count);
        for (var i = 0; i < alternatives.Count; i++)
        {
            if (alternatives[i] is not JsonObject schemaObject)
                throw new FormatException($"'{keyword}' alternative {i + 1} is not a schema object.");
            schemas.Add(ExtractSchema(schemaObject));
        }

        return schemas;
    }

    private static OpenApiDiscriminator? ExtractDiscriminator(JsonObject node)
    {
        var discriminatorNode = GetObject(node, "discriminator");
        if (discriminatorNode is null)
            return null;

        var mapping = new Dictionary<string, string>(StringComparer.Ordinal);
        var mappingNode = GetObject(discriminatorNode, "mapping");
        if (mappingNode is not null)
        {
            foreach (var entry in mappingNode)
            {
                if (entry.Value is JsonValue value && value.TryGetValue<string>(out var reference))
                    mapping[entry.Key] = reference;
            }
        }

        return new OpenApiDiscriminator
        {
            PropertyName = GetString(discriminatorNode, "propertyName"),
            Mapping = mapping
        };
    }

    private static OpenApiSchema? ExtractAdditionalPropertiesSchema(JsonObject node)
    {
        // additionalProperties can be a boolean (true/false) or a schema object.
        // We only handle the schema-object form here; the boolean form is handled separately.
        var additionalPropsNode = GetObject(node, "additionalProperties");
        return additionalPropsNode is not null ? ExtractSchema(additionalPropsNode) : null;
    }

    private static bool GetAdditionalPropertiesAllowed(JsonObject node)
    {
        if (!node.TryGetPropertyValue("additionalProperties", out var value) || value is null)
            return false;
        return value.GetValueKind() == JsonValueKind.True;
    }

    private static OpenApiSchema? ExtractItemsSchema(JsonObject node)
    {
        var itemsNode = GetObject(node, "items");
        return itemsNode is not null ? ExtractSchema(itemsNode) : null;
    }

    // ── Operations ────────────────────────────────────────────────────────

    private static readonly string[] HttpMethods =
        { "get", "post", "put", "patch", "delete", "head", "options", "trace" };

    private static List<OpenApiOperation> ExtractOperations(JsonObject root)
    {
        var result = new List<OpenApiOperation>();
        var pathsNode = GetObject(root, "paths");
        if (pathsNode is null) return result;

        var componentResponses = GetObject(root, "components", "responses");

        foreach (var pathEntry in pathsNode)
        {
            var route = pathEntry.Key;
            if (pathEntry.Value?.AsObject() is not { } pathItem) continue;
            var pathParameters = ExtractParameters(pathItem);

            foreach (var method in HttpMethods)
            {
                var opNode = GetObject(pathItem, method);
                if (opNode is null) continue;

                result.Add(ExtractOperation(opNode, method.ToUpperInvariant(), route, pathParameters, componentResponses));
            }
        }

        return result;
    }

    private static OpenApiOperation ExtractOperation(
        JsonObject opNode,
        string method,
        string route,
        IReadOnlyList<OpenApiParameter> pathParameters,
        JsonObject? componentResponses)
    {
        var tags = new List<string>();
        var tagsNode = GetArray(opNode, "tags");
        if (tagsNode is not null)
        {
            foreach (var item in tagsNode)
            {
                if (item?.GetValue<string>() is { } s)
                    tags.Add(s);
            }
        }

        var operationParameters = ExtractParameters(opNode);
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
            RequestBody = ExtractRequestBody(opNode),
            Responses = ExtractResponses(opNode, componentResponses)
        };
    }

    private static List<OpenApiParameter> ExtractParameters(JsonObject opNode)
    {
        var result = new List<OpenApiParameter>();
        var paramsNode = GetArray(opNode, "parameters");
        if (paramsNode is null) return result;

        foreach (var item in paramsNode)
        {
            if (item?.AsObject() is not { } paramNode) continue;

            // Check for a $ref entry
            var refValue = GetString(paramNode, "$ref");
            if (refValue is not null)
            {
                result.Add(new OpenApiParameter { Reference = refValue });
                continue;
            }

            result.Add(ExtractInlineParameter(paramNode));
        }

        return result;
    }

    private static OpenApiParameter ExtractInlineParameter(JsonObject paramNode)
    {
        var inStr = GetString(paramNode, "in") ?? "query";
        var location = inStr.ToLowerInvariant() switch
        {
            "path" => ParameterLocation.Path,
            "header" => ParameterLocation.Header,
            "cookie" => ParameterLocation.Cookie,
            _ => ParameterLocation.Query
        };

        var schemaNode = GetObject(paramNode, "schema");
        return new OpenApiParameter
        {
            Name = GetString(paramNode, "name") ?? string.Empty,
            Location = location,
            Required = GetBool(paramNode, "required"),
            Schema = schemaNode is not null ? ExtractSchema(schemaNode) : new OpenApiSchema()
        };
    }

    private static OpenApiRequestBody? ExtractRequestBody(JsonObject opNode)
    {
        var bodyNode = GetObject(opNode, "requestBody");
        if (bodyNode is null) return null;

        TryGetSupportedRequestBodyContent(bodyNode, out var contentType, out var mediaTypeNode);
        var schemaNode = mediaTypeNode is not null ? GetObject(mediaTypeNode, "schema") : null;
        return new OpenApiRequestBody
        {
            Required = GetBool(bodyNode, "required"),
            ContentType = contentType,
            Schema = schemaNode is not null ? ExtractSchema(schemaNode) : null
        };
    }

    private static bool TryGetSupportedRequestBodyContent(
        JsonObject bodyNode,
        out string? contentType,
        out JsonObject? mediaTypeNode)
    {
        contentType = null;
        mediaTypeNode = null;

        var contentNode = GetObject(bodyNode, "content");
        if (contentNode is null) return false;

        if (GetObject(contentNode, "application/json") is { } jsonNode)
        {
            contentType = "application/json";
            mediaTypeNode = jsonNode;
            return true;
        }

        if (GetObject(contentNode, "multipart/form-data") is { } multipartNode)
        {
            contentType = "multipart/form-data";
            mediaTypeNode = multipartNode;
            return true;
        }

        return false;
    }

    private static List<OpenApiResponse> ExtractResponses(JsonObject opNode, JsonObject? componentResponses)
    {
        var result = new List<OpenApiResponse>();
        var responsesNode = GetObject(opNode, "responses");
        if (responsesNode is null) return result;

        foreach (var entry in responsesNode)
        {
            if (!int.TryParse(entry.Key, out var statusCode)) continue;
            if (entry.Value?.AsObject() is not { } declaredNode) continue;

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
                ? GetObject(mediaTypeNode!, "schema")
                : null;
            result.Add(new OpenApiResponse
            {
                StatusCode = statusCode,
                // A Reference Object's own description overrides the referenced component's.
                Description = GetString(declaredNode, "description") ?? GetString(responseNode, "description") ?? string.Empty,
                ContentType = contentType,
                DeclaredContentTypes = GetDeclaredContentTypes(responseNode),
                Schema = schemaNode is not null ? ExtractSchema(schemaNode) : null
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
    private static JsonObject? ResolveResponseNode(
        JsonObject node,
        JsonObject? componentResponses,
        out string? unresolvedReference)
    {
        unresolvedReference = null;
        var visited = new HashSet<string>(StringComparer.Ordinal);

        while (GetString(node, "$ref") is { } refValue)
        {
            if (!refValue.StartsWith(ComponentResponsesPrefix, StringComparison.Ordinal)
                || !visited.Add(refValue)
                || componentResponses is null
                || GetObject(componentResponses, refValue.Substring(ComponentResponsesPrefix.Length)) is not { } target)
            {
                unresolvedReference = refValue;
                return null;
            }

            node = target;
        }

        return node;
    }

    private static List<string> GetDeclaredContentTypes(JsonObject responseNode)
    {
        var contentNode = GetObject(responseNode, "content");
        if (contentNode is null) return [];

        return contentNode
            .Select(entry => entry.Key)
            .Where(mediaType => !string.IsNullOrEmpty(mediaType))
            .ToList();
    }

    /// <summary>
    /// Selects the response media type the generator supports: <c>application/json</c> first,
    /// then <c>application/problem+json</c>, then the first binary/file media type in document order.
    /// </summary>
    private static bool TryGetSupportedResponseContent(
        JsonObject responseNode,
        out string? contentType,
        out JsonObject? mediaTypeNode)
    {
        contentType = null;
        mediaTypeNode = null;

        var contentNode = GetObject(responseNode, "content");
        if (contentNode is null) return false;

        if (GetObject(contentNode, "application/json") is { } jsonNode)
        {
            contentType = "application/json";
            mediaTypeNode = jsonNode;
            return true;
        }

        if (GetObject(contentNode, "application/problem+json") is { } problemNode)
        {
            contentType = "application/problem+json";
            mediaTypeNode = problemNode;
            return true;
        }

        foreach (var entry in contentNode)
        {
            var mediaType = entry.Key;
            if (string.IsNullOrEmpty(mediaType)) continue;

            var node = entry.Value as JsonObject;
            var schemaNode = node is not null ? GetObject(node, "schema") : null;
            var isBinarySchema = schemaNode is not null
                && string.Equals(GetTypeInfo(schemaNode).type, "string", StringComparison.OrdinalIgnoreCase)
                && string.Equals(GetString(schemaNode, "format"), "binary", StringComparison.OrdinalIgnoreCase);

            if (!IsFileResponseMediaType(mediaType, isBinarySchema)) continue;

            contentType = mediaType;
            mediaTypeNode = node ?? new JsonObject();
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

    // ── System.Text.Json helpers ──────────────────────────────────────────

    /// <summary>
    /// Returns the resolved type name and whether the type array contained <c>"null"</c>.
    /// Handles both a plain string <c>"type": "string"</c> (3.0) and the JSON Schema 2020-12
    /// array form <c>"type": ["string", "null"]</c> (3.1).
    /// </summary>
    private static (string? type, bool nullableFromTypeArray) GetTypeInfo(JsonObject node)
    {
        if (!node.TryGetPropertyValue("type", out var typeNode) || typeNode is null)
            return (null, false);

        if (typeNode.GetValueKind() == JsonValueKind.String)
            return (typeNode.GetValue<string>(), false);

        // OpenAPI 3.1 type array: e.g. ["string", "null"]
        if (typeNode is JsonArray typeArray)
        {
            var types = new List<string>();
            foreach (var item in typeArray)
            {
                if (item?.GetValueKind() == JsonValueKind.String)
                    types.Add(item.GetValue<string>());
            }
            var hasNull = types.Remove("null");
            return (types.Count > 0 ? types[0] : null, hasNull);
        }

        return (null, false);
    }

    private static string? GetString(JsonObject node, params string[] path)
    {
        JsonNode? current = node;
        foreach (var key in path)
        {
            if (current is not JsonObject obj) return null;
            if (!obj.TryGetPropertyValue(key, out current)) return null;
        }
        return current?.GetValue<string>();
    }

    private static bool GetBool(JsonObject node, string key)
    {
        if (!node.TryGetPropertyValue(key, out var value) || value is null)
            return false;
        return value.GetValueKind() == JsonValueKind.True;
    }

    private static int? GetNullableInt(JsonObject node, string key)
    {
        if (!node.TryGetPropertyValue(key, out var value) || value is null)
            return null;
        return value.GetValueKind() == JsonValueKind.Number ? value.GetValue<int>() : null;
    }

    private static double? GetNullableDouble(JsonObject node, string key)
    {
        if (!node.TryGetPropertyValue(key, out var value) || value is null)
            return null;
        return value.GetValueKind() == JsonValueKind.Number ? value.GetValue<double>() : null;
    }

    private static string? GetNumericLiteral(JsonObject node, string key)
        => node.TryGetPropertyValue(key, out var value) && value?.GetValueKind() == JsonValueKind.Number
            ? value.ToJsonString()
            : null;

    private static JsonObject? GetObject(JsonObject node, params string[] path)
    {
        JsonNode? current = node;
        foreach (var key in path)
        {
            if (current is not JsonObject obj) return null;
            if (!obj.TryGetPropertyValue(key, out current)) return null;
        }
        return current as JsonObject;
    }

    private static JsonArray? GetArray(JsonObject node, string key)
    {
        if (!node.TryGetPropertyValue(key, out var value)) return null;
        return value as JsonArray;
    }

    private static bool AllowsSchemaReferenceSiblings(JsonObject node)
        => node.ContainsKey("default") && node.Root is JsonObject root
            && ParseVersion(GetString(root, "openapi")) is { Major: 3, Minor: 1 };

    private static bool HasNonScalarDefault(JsonObject node)
        => node.TryGetPropertyValue("default", out var value) && value is null or JsonArray or JsonObject;

    private static SchemaDefaultKind? GetDefaultKind(JsonObject node) => GetScalarKind(node, "default");

    private static SchemaDefaultKind? GetScalarKind(JsonObject node, string key) => node[key]?.GetValueKind() switch
    {
        JsonValueKind.String => SchemaDefaultKind.String,
        JsonValueKind.Number => SchemaDefaultKind.Number,
        JsonValueKind.True or JsonValueKind.False => SchemaDefaultKind.Boolean,
        _ => null
    };

    private static string? GetDefaultAsString(JsonObject node) => GetScalarAsString(node, "default");

    private static string? GetScalarAsString(JsonObject node, string key)
    {
        if (!node.TryGetPropertyValue(key, out var value) || value is null)
            return null;

        return value.GetValueKind() switch
        {
            JsonValueKind.String => value.GetValue<string>(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Number => value.ToJsonString(),
            _ => null
        };
    }

    // ── Utilities ─────────────────────────────────────────────────────────

    private static string BuildOperationId(string method, string route)
    {
        var parts = route.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
        var name = string.Concat(Array.ConvertAll(parts, p =>
        {
            if (string.IsNullOrEmpty(p) || (p.StartsWith("{", StringComparison.Ordinal) && p.EndsWith("}", StringComparison.Ordinal)))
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