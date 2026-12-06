using System.Globalization;

using MinimalOpenAPI.Abstractions.Models;

namespace MinimalOpenAPI.Generator.CodeGen;

/// <summary>
/// Resolves a C# type name for an inline (non-<c>$ref</c>) object schema.
/// Implementations differ by context: the handler base class uses the short nested type
/// name (e.g. <c>"Request"</c>), while the endpoint mapping uses the fully-qualified
/// outer-class path (e.g. <c>"global::Ns.Endpoints.CreateOrderEndpointBase.Request"</c>).
/// Returns <see langword="null"/> when the schema is not an inline object that this
/// resolver handles.
/// </summary>
internal delegate string? InlineSchemaResolver(OpenApiSchema schema);

/// <summary>
/// Resolves the generated form-specific C# type name for a multipart property schema.
/// Used inside <c>AppendMultipartFormRecord</c> to look up nested form record types by
/// original property schema identity.  Returns <see langword="null"/> when the property
/// schema does not correspond to a nested form object type.
/// </summary>
internal delegate string? FormTypeResolver(OpenApiSchema propSchema);

/// <summary>
/// Shared utilities for mapping OpenAPI concepts to C# types and identifiers.
/// </summary>
internal static class TypeMapper
{
    internal sealed record HttpStatusCodeMapping(
        int StatusCode,
        string ResponseName,
        string? ProblemName,
        string? TypedResultName,
        string StatusCodeExpression,
        bool SupportsTypedPayload = false);

    /// <summary>
    /// A synthetic type name used as a sentinel to mark a property that could not be
    /// resolved during <c>allOf</c> flattening due to incompatible definitions across branches.
    /// <see cref="MapSchema"/> maps any schema carrying this type to
    /// <c>global::System.Text.Json.JsonElement</c> so that the property is still usable
    /// (callers can inspect the raw JSON value) without implying arbitrary CLR object semantics.
    /// </summary>
    internal const string RawJsonSentinelType = "x-raw-json";

    /// <summary>The tool name used in <c>[GeneratedCode]</c> attributes on all generated types.</summary>
    public const string GeneratorName = "MinimalOpenAPI.Generator";

    /// <summary>The tool version used in <c>[GeneratedCode]</c> attributes on all generated types.</summary>
    public const string GeneratorVersion = "1.0.0";

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="schema"/> represents a single
    /// file upload field — i.e. <c>type: string</c> with <c>format: binary</c>.
    /// Only used in the <c>multipart/form-data</c> request-body context; the <c>string/binary</c>
    /// mapping is <em>not</em> applied globally by <see cref="MapSchema"/>.
    /// </summary>
    public static bool IsFormFileSchema(OpenApiSchema schema)
        => string.Equals(schema.Type, "string", StringComparison.OrdinalIgnoreCase)
           && string.Equals(schema.Format, "binary", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="schema"/> is an array whose
    /// items are file upload fields (<c>type: string</c>, <c>format: binary</c>).
    /// Maps to <c>IReadOnlyList&lt;IFormFile&gt;</c> in multipart context.
    /// </summary>
    public static bool IsFormFileArraySchema(OpenApiSchema schema)
        => string.Equals(schema.Type, "array", StringComparison.OrdinalIgnoreCase)
           && schema.Items is not null
           && IsFormFileSchema(schema.Items);

    /// <summary>
    /// Maps a single <c>multipart/form-data</c> field schema to its C# type name.
    /// <list type="bullet">
    ///   <item><c>string/binary</c> → <c>global::Microsoft.AspNetCore.Http.IFormFile</c></item>
    ///   <item><c>array</c> of <c>string/binary</c> → <c>global::System.Collections.Generic.IReadOnlyList&lt;IFormFile&gt;</c></item>
    ///   <item>all other scalars → delegated to <see cref="MapSchema"/></item>
    /// </list>
    /// </summary>
    public static string MapFormFieldSchema(
        OpenApiSchema schema,
        bool nullable = false,
        string? contractsNamespace = null,
        SchemaReferenceResolver? resolveReference = null)
    {
        const string iFormFile = "global::Microsoft.AspNetCore.Http.IFormFile";
        const string iFormFileList = "global::System.Collections.Generic.IReadOnlyList<global::Microsoft.AspNetCore.Http.IFormFile>";

        if (IsFormFileSchema(schema))
            return nullable ? $"{iFormFile}?" : iFormFile;

        if (IsFormFileArraySchema(schema))
            return nullable ? $"{iFormFileList}?" : iFormFileList;

        return MapSchema(schema, nullable: nullable, contractsNamespace: contractsNamespace, resolveReference: resolveReference);
    }

    /// <summary>
    /// Returns <see langword="true"/> when the schema represents a free-form map —
    /// i.e. it has no named <c>properties</c> and either has a typed
    /// <c>additionalProperties</c> schema or has <c>additionalProperties: true</c>.
    /// Such schemas map to <c>Dictionary&lt;string, T&gt;</c> rather than a generated record.
    /// </summary>
    public static bool IsDictionarySchema(OpenApiSchema schema)
        => schema.Reference is null
            && schema.Properties.Count == 0
            && (schema.AdditionalProperties is not null || schema.AdditionalPropertiesAllowed);

    public static bool IsUnionSchema(OpenApiSchema schema)
        => schema.OneOf is not null || schema.AnyOf is not null;

    /// <summary>
    /// Returns <see langword="true"/> when values of <paramref name="schema"/> may be <c>null</c>:
    /// the schema itself is nullable, or it is a <c>$ref</c> (or chain of them) to a component that is
    /// nullable (OpenAPI 3.0 <c>nullable: true</c> or an OpenAPI 3.1 <c>"null"</c> type).
    /// </summary>
    public static bool IsNullableSchema(OpenApiSchema schema, IReadOnlyDictionary<string, OpenApiSchema> components)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var current = schema;
        while (true)
        {
            if (current.Nullable)
                return true;

            if (current.Reference is null
                || !visited.Add(current.Reference)
                || !components.TryGetValue(current.Reference, out var referenced))
                return false;

            current = referenced;
        }
    }

    /// <summary>
    /// Returns <see langword="true"/> when the schema is an inline object definition —
    /// i.e. it declares properties, an explicit <c>object</c> type, or one or more
    /// <c>allOf</c> entries, but has no <c>$ref</c> and is not a pure dictionary schema
    /// (see <see cref="IsDictionarySchema"/>).
    /// </summary>
    public static bool IsInlineObject(OpenApiSchema schema)
        => schema.Reference is null
            && !IsDictionarySchema(schema)
            && (schema.Type?.ToLowerInvariant() == "object" || schema.Properties.Count > 0 || schema.AllOf.Count > 0);

    /// <summary>Returns the nested record name used for an inline request-body schema.</summary>
    public static string GetInlineRequestBodyTypeName() => "Request";

    /// <summary>Returns the nested record name used for an inline response schema with the given status code.</summary>
    public static string GetInlineResponseTypeName(int statusCode) => $"{GetHttpStatusCodeMapping(statusCode).ResponseName}Response";

    public static string GetProblemResultTypeName(int statusCode)
    {
        var mapping = GetHttpStatusCodeMapping(statusCode);
        return $"{mapping.ProblemName ?? $"Status{statusCode}"}Problem";
    }

    public static string GetStatusCodeExpression(int statusCode) => GetHttpStatusCodeMapping(statusCode).StatusCodeExpression;

    public static bool IsProblemResponse(OpenApiResponse response)
        => string.Equals(response.ContentType, "application/problem+json", StringComparison.OrdinalIgnoreCase);

    /// <summary>Returns the generated file result wrapper name for a binary/file response with the given status code.</summary>
    public static string GetFileResultTypeName(int statusCode)
    {
        var mapping = GetHttpStatusCodeMapping(statusCode);
        return $"{mapping.ProblemName ?? $"Status{statusCode}"}File";
    }

    /// <summary>
    /// Returns <see langword="true"/> when the response's selected media type is a binary/file type:
    /// <c>application/octet-stream</c>, <c>application/pdf</c>, <c>image/*</c>, <c>audio/*</c> or
    /// <c>video/*</c>, or any other non-JSON, non-multipart media type whose schema is
    /// <c>type: string, format: binary</c>.
    /// </summary>
    public static bool IsFileResponse(OpenApiResponse response)
    {
        if (response.ContentType is not { Length: > 0 } contentType)
            return false;

        var essence = GetMediaTypeEssence(contentType);
        if (essence is "application/octet-stream" or "application/pdf"
            || essence.StartsWith("image/", StringComparison.Ordinal)
            || essence.StartsWith("audio/", StringComparison.Ordinal)
            || essence.StartsWith("video/", StringComparison.Ordinal))
            return true;

        return response.Schema is { } schema
            && IsFormFileSchema(schema)
            && essence != "application/json"
            && !essence.EndsWith("+json", StringComparison.Ordinal)
            && !essence.StartsWith("multipart/", StringComparison.Ordinal);
    }

    /// <summary>
    /// Returns the lowercase <c>type/subtype</c> part of a media type, without parameters.
    /// </summary>
    public static string GetMediaTypeEssence(string mediaType)
        => mediaType.Split(';')[0].Trim().ToLowerInvariant();

    /// <summary>
    /// Returns <see langword="true"/> when the request body should produce a generated JSON DTO
    /// and handler parameter.  Covers <c>application/json</c> bodies and bodies with no resolved
    /// content type (backward-compatibility for specs parsed before content-type tracking was added).
    /// </summary>
    public static bool ShouldGenerateJsonBody(OpenApiRequestBody? requestBody)
        => requestBody?.Schema is not null
           && (requestBody.ContentType is null
               || string.Equals(requestBody.ContentType, "application/json", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Returns <see langword="true"/> when the request body should produce a generated multipart
    /// form-data DTO and handler parameter.  Requires <c>ContentType == "multipart/form-data"</c>
    /// and a schema of <c>type: object</c>.
    /// </summary>
    public static bool ShouldGenerateMultipartFormBody(OpenApiRequestBody? requestBody)
        => requestBody?.Schema is not null
           && string.Equals(requestBody.ContentType, "multipart/form-data", StringComparison.OrdinalIgnoreCase)
           && string.Equals(requestBody.Schema!.Type, "object", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Returns <see langword="true"/> when the request body should produce a generated DTO and
    /// handler parameter — either as a JSON body (see <see cref="ShouldGenerateJsonBody"/>) or as
    /// a multipart form-data body (see <see cref="ShouldGenerateMultipartFormBody"/>).
    /// </summary>
    public static bool ShouldGenerateBody(OpenApiRequestBody? requestBody)
        => ShouldGenerateJsonBody(requestBody) || ShouldGenerateMultipartFormBody(requestBody);

    /// <summary>Returns the C# default-value expression for <paramref name="typeName"/>.</summary>
    public static string GetDefaultValue(string typeName) => typeName switch
    {
        "string" => "string.Empty",
        "bool" => "false",
        "int" => "0",
        "long" => "0",
        "float" => "0f",
        "double" => "0.0",
        "global::System.Guid" => "global::System.Guid.Empty",
        "global::System.DateTimeOffset" => "default",
        _ => "default!"
    };

    /// <summary>Maps an OpenAPI schema to the C# type name.</summary>
    /// <param name="schema">The schema to map.</param>
    /// <param name="nullable">Whether the resulting type should be nullable.</param>
    /// <param name="contractsNamespace">
    /// When provided, <c>$ref</c> schema names are qualified as
    /// <c>global::{contractsNamespace}.{Name}</c> so they resolve correctly from
    /// outside the Contracts namespace (e.g. in handler bases and endpoint mappings).
    /// </param>
    /// <param name="resolveInline">
    /// When provided, inline object schemas (those without a <c>$ref</c>) are passed
    /// to this delegate to obtain their C# type name (e.g. a nested record name).
    /// If the delegate returns <see langword="null"/>, the schema falls through to the
    /// normal primitive-type mapping.
    /// </param>
    public static string MapSchema(
        OpenApiSchema schema,
        bool nullable = false,
        string? contractsNamespace = null,
        InlineSchemaResolver? resolveInline = null,
        SchemaReferenceResolver? resolveReference = null)
        => MapSchema(schema, nullable, contractsNamespace, resolveInline, resolveReference, aliasChain: null);

    private static string MapSchema(
        OpenApiSchema schema,
        bool nullable,
        string? contractsNamespace,
        InlineSchemaResolver? resolveInline,
        SchemaReferenceResolver? resolveReference,
        string? aliasChain)
    {
        // Explicit raw-JSON sentinel: emitted when allOf flattening encounters incompatible
        // property definitions. Map directly to JsonElement rather than falling through to
        // the default 'object' branch to be consistent with how we represent unknown JSON
        // shapes (e.g. additionalProperties: true).
        if (schema.Type == RawJsonSentinelType)
        {
            const string je = "global::System.Text.Json.JsonElement";
            return nullable || schema.Nullable ? $"{je}?" : je;
        }

        if (schema.Reference is not null)
        {
            nullable |= schema.Nullable;

            // A component mapped to an existing CLR type (<MinimalOpenApiType>) is that type, in every
            // scope; usage-site nullability still applies (Nullable<T> for value types).
            if (resolveReference?.ResolveMapped(schema.Reference) is { } mapped)
                return nullable ? mapped.TypeName + "?" : mapped.TypeName;

            // A named scalar, array or dictionary component generates no type: map its schema instead.
            if (resolveReference?.ResolveAlias(schema.Reference) is { } alias)
            {
                // An alias that (indirectly) contains itself, e.g. an array of itself, has no finite
                // C# type: represent the recursive part as raw JSON.
                var marker = $"|{schema.Reference}|";
                if (aliasChain is not null && aliasChain.Contains(marker))
                    return nullable ? "global::System.Text.Json.JsonElement?" : "global::System.Text.Json.JsonElement";

                return MapSchema(alias, nullable, contractsNamespace, resolveInline, resolveReference, (aliasChain ?? "|") + schema.Reference + "|");
            }

            var referenceName = resolveReference is not null
                ? resolveReference.ResolveTypeName(schema.Reference)
                : schema.Reference;
            var typeName = contractsNamespace is not null
                ? $"global::{contractsNamespace}.{referenceName}"
                : referenceName;
            return nullable ? $"{typeName}?" : typeName;
        }

        if (IsUnionSchema(schema))
        {
            var unionName = resolveInline?.Invoke(schema)
                ?? throw new InvalidOperationException("No generated type was registered for an inline schema union.");
            return nullable ? $"{unionName}?" : unionName;
        }

        if (schema.Type?.ToLowerInvariant() == "array")
        {
            var itemType = schema.Items is not null
                ? MapSchema(schema.Items, false, contractsNamespace, resolveInline, resolveReference, aliasChain)
                : "object";
            var arrayType = $"{itemType}[]";
            return nullable ? $"{arrayType}?" : arrayType;
        }

        // Dictionary schema: no named properties AND either a typed additionalProperties schema
        // or additionalProperties:true (allow-any).
        if (IsDictionarySchema(schema))
        {
            string valueType;
            if (schema.AdditionalProperties is not null)
                valueType = MapSchema(schema.AdditionalProperties, false, contractsNamespace, resolveInline, resolveReference, aliasChain);
            else
                valueType = "global::System.Text.Json.JsonElement"; // additionalProperties: true — payloads are assumed to be JSON
            var dictType = $"global::System.Collections.Generic.Dictionary<string, {valueType}>";
            return nullable || schema.Nullable ? $"{dictType}?" : dictType;
        }

        // Inline object schema: ask the resolver for the type name (e.g. a nested record).
        if (IsInlineObject(schema) && resolveInline is not null)
        {
            var resolved = resolveInline(schema);
            if (resolved is not null)
                return nullable ? $"{resolved}?" : resolved;
        }

        // Inline enum schema: ask the resolver for the generated enum type name.
        if (schema.Enum is not null && resolveInline is not null)
        {
            var resolved = resolveInline(schema);
            if (resolved is not null)
                return nullable ? $"{resolved}?" : resolved;
        }

        var baseType = (schema.Type?.ToLowerInvariant(), schema.Format?.ToLowerInvariant()) switch
        {
            ("string", "uuid") => "global::System.Guid",
            ("string", "date-time") => "global::System.DateTimeOffset",
            ("string", "date") => "global::System.DateOnly",
            ("string", _) => "string",
            ("integer", "int64") => "long",
            ("integer", _) => "int",
            ("number", "float") => "float",
            ("number", _) => "double",
            ("boolean", _) => "bool",
            _ => "object"
        };

        if (nullable || schema.Nullable)
            return baseType + "?";

        return baseType;
    }

    /// <summary>Maps an HTTP status code to the TypedResults type name.</summary>
    public static string MapStatusCode(
        int statusCode,
        OpenApiSchema? schema,
        string? contractsNamespace = null,
        InlineSchemaResolver? resolveInline = null,
        SchemaReferenceResolver? resolveReference = null)
    {
        var responseType = schema is not null
            ? MapSchema(schema, contractsNamespace: contractsNamespace, resolveInline: resolveInline, resolveReference: resolveReference)
            : null;

        var mapping = GetHttpStatusCodeMapping(statusCode);
        if (responseType is not null && responseType != "object")
            return mapping.SupportsTypedPayload
                ? $"global::Microsoft.AspNetCore.Http.HttpResults.{mapping.ResponseName}<{responseType}>"
                : "global::Microsoft.AspNetCore.Http.IResult";

        return mapping.TypedResultName is not null
            ? $"global::Microsoft.AspNetCore.Http.HttpResults.{mapping.TypedResultName}"
            : "global::Microsoft.AspNetCore.Http.IResult";
    }

    public static string MapResponseResultType(
        OpenApiResponse response,
        string? contractsNamespace = null,
        InlineSchemaResolver? resolveInline = null,
        SchemaReferenceResolver? resolveReference = null)
    {
        if (IsProblemResponse(response))
            return GetProblemResultTypeName(response.StatusCode);

        if (IsFileResponse(response))
            return GetFileResultTypeName(response.StatusCode);

        return MapStatusCode(response.StatusCode, response.Schema, contractsNamespace, resolveInline, resolveReference);
    }

    /// <summary>Builds the return type for a handler, nesting framework result unions when necessary.</summary>
    public static string BuildReturnType(
        List<OpenApiResponse> responses,
        string? contractsNamespace = null,
        InlineSchemaResolver? resolveInline = null,
        SchemaReferenceResolver? resolveReference = null)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var types = responses
            .Select(r => MapResponseResultType(r, contractsNamespace, resolveInline, resolveReference))
            .Where(seen.Add)
            .ToList();

        if (types.Count == 0)
            return "global::Microsoft.AspNetCore.Http.IResult";

        return BuildResultUnion(types, 0);
    }

    private static string BuildResultUnion(IReadOnlyList<string> types, int start)
    {
        var remaining = types.Count - start;
        if (remaining == 1)
            return types[start];

        const string union = "global::Microsoft.AspNetCore.Http.HttpResults.Results";
        if (remaining <= 6)
            return $"{union}<{string.Join(", ", types.Skip(start))}>";

        return $"{union}<{string.Join(", ", types.Skip(start).Take(5))}, {BuildResultUnion(types, start + 5)}>";
    }

    /// <summary>
    /// Normalizes an OpenAPI component schema name to a valid C# type identifier.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every character that is not an ASCII letter or digit is treated as a word separator.
    /// The first letter of each resulting segment is uppercased (PascalCase); the rest of the
    /// segment is preserved as-is.  Segments that consist entirely of digits are not
    /// capitalized (digits have no case).
    /// </para>
    /// <para>
    /// If the concatenated result begins with a digit it is prefixed with <c>"Value"</c>
    /// to produce a valid C# identifier.
    /// </para>
    /// <para>
    /// Returns <see langword="null"/> when the input is empty or consists entirely of
    /// separator characters, indicating that no valid identifier can be produced.
    /// </para>
    /// <list type="table">
    ///   <listheader><term>OpenAPI name</term><description>Generated C# type</description></listheader>
    ///   <item><term><c>Invoice</c></term><description><c>Invoice</c></description></item>
    ///   <item><term><c>billing.invoice</c></term><description><c>BillingInvoice</c></description></item>
    ///   <item><term><c>billing-invoice</c></term><description><c>BillingInvoice</c></description></item>
    ///   <item><term><c>billing_invoice</c></term><description><c>BillingInvoice</c></description></item>
    ///   <item><term><c>Acme.Platform.ErrorResponse</c></term><description><c>AcmePlatformErrorResponse</c></description></item>
    ///   <item><term><c>123-invoice</c></term><description><c>Value123Invoice</c></description></item>
    ///   <item><term><c>class</c></term><description><c>Class</c></description></item>
    /// </list>
    /// </remarks>
    public static string? NormalizeSchemaTypeName(string openApiName)
    {
        if (string.IsNullOrEmpty(openApiName)) return null;

        var sb = new System.Text.StringBuilder(openApiName.Length);
        bool capitalizeNext = true;

        foreach (var c in openApiName)
        {
            if (char.IsLetter(c))
            {
                sb.Append(capitalizeNext ? char.ToUpperInvariant(c) : c);
                capitalizeNext = false;
            }
            else if (char.IsDigit(c))
            {
                sb.Append(c);
                capitalizeNext = false;
            }
            else
            {
                // Any non-alphanumeric character (., -, _, whitespace, etc.) is a word separator.
                // Only trigger capitalization if we have already written content
                // (so leading separators do not inject spurious boundaries).
                if (sb.Length > 0)
                    capitalizeNext = true;
            }
        }

        if (sb.Length == 0) return null;

        var result = sb.ToString();

        // C# identifiers cannot start with a digit; prefix with "Value" for readability.
        if (char.IsDigit(result[0]))
            result = "Value" + result;

        return result;
    }

    /// <summary>Converts an OpenAPI enum value to a valid C# enum member name (PascalCase).</summary>
    /// <remarks>
    /// Word separators (<c>-</c>, <c>_</c>, space, <c>.</c>) produce PascalCase segments.
    /// Any remaining characters that are not valid in a C# identifier (letters, digits,
    /// or underscores) are stripped.  If the result starts with a digit it is prefixed
    /// with <c>Value</c> (e.g. <c>"0"</c> → <c>"Value0"</c>).  An empty or all-punctuation
    /// value falls back to <c>"Empty"</c>.
    /// </remarks>
    public static string ToEnumMemberName(string value)
    {
        if (string.IsNullOrEmpty(value)) return "Empty";

        // Split on common word separators and join as PascalCase.
        var parts = value.Split(new[] { '-', '_', ' ', '.' }, StringSplitOptions.RemoveEmptyEntries);
        var joined = string.Concat(Array.ConvertAll(parts, ToPascalCase));

        // Strip any character that is not a valid C# identifier character.
        var name = new string(System.Array.FindAll(joined.ToCharArray(),
            c => char.IsLetterOrDigit(c) || c == '_'));

        if (string.IsNullOrEmpty(name)) return "Empty";

        // C# identifiers cannot start with a digit; prefix with "Value" for readability.
        if (char.IsDigit(name[0]))
            return "Value" + name;

        return name;
    }

    /// <summary>Converts an operationId to a PascalCase class name suffix (e.g. "getClient" → "GetClient").</summary>
    /// <remarks>
    /// Handles camelCase, PascalCase, snake_case, and kebab-case inputs:
    /// word boundaries are detected at <c>_</c>, <c>-</c>, and lower-to-upper transitions.
    /// Each word segment is emitted with its first letter uppercased.
    /// </remarks>
    public static string ToPascalCase(string name)
    {
        if (string.IsNullOrEmpty(name)) return name;

        var sb = new System.Text.StringBuilder(name.Length);
        bool capitalizeNext = true;

        for (int i = 0; i < name.Length; i++)
        {
            var c = name[i];

            if (c == '_' || c == '-')
            {
                capitalizeNext = true;
                continue;
            }

            // Detect a camelCase / PascalCase word boundary: lower→upper transition.
            if (i > 0 && char.IsUpper(c) && !char.IsUpper(name[i - 1]))
                capitalizeNext = true;

            sb.Append(capitalizeNext ? char.ToUpperInvariant(c) : c);
            capitalizeNext = false;
        }

        return sb.ToString();
    }

    /// <summary>Converts a parameter name to a valid C# identifier (camelCase).</summary>
    public static string ToCamelCase(string name)
    {
        var pascal = ToPascalCase(name);
        if (string.IsNullOrEmpty(pascal)) return pascal;
        return char.ToLowerInvariant(pascal[0]) + pascal.Substring(1);
    }

    /// <summary>Returns the handler base class name for an operation.</summary>
    public static string HandlerClassName(string operationId) =>
        ToPascalCase(operationId) + "EndpointBase";

    /// <summary>Returns the endpoint configuration base class name for an operation.</summary>
    public static string EndpointConfigurationBaseClassName(string operationId) =>
        ToPascalCase(operationId) + "EndpointConfigurationBase";

    /// <summary>
    /// Emits the standard generated-code attribute lines that must appear on every
    /// generated type: <c>[ExcludeFromCodeCoverage]</c> and <c>[GeneratedCode]</c>.
    /// </summary>
    public static void AppendGeneratedAttributes(System.Text.StringBuilder sb, string indent = "")
    {
        sb.AppendLine($"{indent}[global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]");
        sb.AppendLine($"{indent}[global::System.CodeDom.Compiler.GeneratedCode(\"{GeneratorName}\", \"{GeneratorVersion}\")]");
    }

    /// <summary>Builds a route with type constraints for path parameters.</summary>
    public static string BuildConstrainedRoute(string route, List<OpenApiParameter> parameters)
    {
        var result = route;
        foreach (var p in parameters.Where(p => p.Location == ParameterLocation.Path))
        {
            var constraint = GetRouteConstraint(p.Schema);
            if (constraint is not null)
            {
                result = result.Replace($"{{{p.Name}}}", $"{{{p.Name}:{constraint}}}");
            }
        }
        return result;
    }

    private static string? GetRouteConstraint(OpenApiSchema schema)
    {
        return (schema.Type?.ToLowerInvariant(), schema.Format?.ToLowerInvariant()) switch
        {
            ("string", "uuid") => "guid",
            ("integer", "int64") => "long",
            ("integer", _) => "int",
            _ => null
        };
    }

    private static HttpStatusCodeMapping GetHttpStatusCodeMapping(int statusCode) => statusCode switch
    {
        200 => new HttpStatusCodeMapping(200, "Ok", "Ok", "Ok", "global::Microsoft.AspNetCore.Http.StatusCodes.Status200OK", SupportsTypedPayload: true),
        201 => new HttpStatusCodeMapping(201, "Created", "Created", "Created", "global::Microsoft.AspNetCore.Http.StatusCodes.Status201Created", SupportsTypedPayload: true),
        202 => new HttpStatusCodeMapping(202, "Accepted", "Accepted", "Accepted", "global::Microsoft.AspNetCore.Http.StatusCodes.Status202Accepted", SupportsTypedPayload: true),
        204 => new HttpStatusCodeMapping(204, "NoContent", "NoContent", "NoContent", "global::Microsoft.AspNetCore.Http.StatusCodes.Status204NoContent"),
        302 => new HttpStatusCodeMapping(302, "Redirect", null, null, "global::Microsoft.AspNetCore.Http.StatusCodes.Status302Found"),
        400 => new HttpStatusCodeMapping(400, "BadRequest", "BadRequest", "BadRequest", "global::Microsoft.AspNetCore.Http.StatusCodes.Status400BadRequest", SupportsTypedPayload: true),
        401 => new HttpStatusCodeMapping(401, "Unauthorized", "Unauthorized", "UnauthorizedHttpResult", "global::Microsoft.AspNetCore.Http.StatusCodes.Status401Unauthorized"),
        403 => new HttpStatusCodeMapping(403, "Forbidden", "Forbidden", "ForbidHttpResult", "global::Microsoft.AspNetCore.Http.StatusCodes.Status403Forbidden"),
        404 => new HttpStatusCodeMapping(404, "NotFound", "NotFound", "NotFound", "global::Microsoft.AspNetCore.Http.StatusCodes.Status404NotFound", SupportsTypedPayload: true),
        409 => new HttpStatusCodeMapping(409, "Conflict", "Conflict", "Conflict", "global::Microsoft.AspNetCore.Http.StatusCodes.Status409Conflict", SupportsTypedPayload: true),
        422 => new HttpStatusCodeMapping(422, "UnprocessableEntity", "UnprocessableEntity", "UnprocessableEntity", "global::Microsoft.AspNetCore.Http.StatusCodes.Status422UnprocessableEntity", SupportsTypedPayload: true),
        500 => new HttpStatusCodeMapping(500, "InternalServerError", "InternalServerError", "InternalServerError", "global::Microsoft.AspNetCore.Http.StatusCodes.Status500InternalServerError", SupportsTypedPayload: true),
        _ => new HttpStatusCodeMapping(statusCode, $"Status{statusCode}", null, null, statusCode.ToString(CultureInfo.InvariantCulture))
    };
}