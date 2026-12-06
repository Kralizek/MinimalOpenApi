using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

using MinimalOpenAPI.Abstractions.Models;

namespace MinimalOpenAPI.Generator.CodeGen;

internal enum ReadWriteSchemaHandling
{
    Ignore,
    Auto,
    Split
}

internal enum SchemaGenerationScope
{
    Neutral,
    Request,
    Response
}

internal sealed class SchemaDirectionalityAnalysis
{
    private readonly ReadWriteSchemaHandling _handling;
    private readonly IReadOnlyDictionary<string, OpenApiSchema> _schemas;
    private readonly HashSet<string> _directionalSchemas;
    private readonly HashSet<string> _requestScopedSchemas;
    private readonly HashSet<string> _responseScopedSchemas;
    private readonly SchemaNameMap _schemaNameMap;

    private SchemaDirectionalityAnalysis(
        ReadWriteSchemaHandling handling,
        IReadOnlyDictionary<string, OpenApiSchema> schemas,
        HashSet<string> directionalSchemas,
        HashSet<string> requestScopedSchemas,
        HashSet<string> responseScopedSchemas,
        SchemaNameMap schemaNameMap)
    {
        _handling = handling;
        _schemas = schemas;
        _directionalSchemas = directionalSchemas;
        _requestScopedSchemas = requestScopedSchemas;
        _responseScopedSchemas = responseScopedSchemas;
        _schemaNameMap = schemaNameMap;
    }

    public ReadWriteSchemaHandling Handling => _handling;

    public static SchemaDirectionalityAnalysis Create(
        IReadOnlyDictionary<string, OpenApiSchema> schemas,
        IReadOnlyList<OpenApiOperation> operations,
        ReadWriteSchemaHandling handling,
        SchemaNameMap schemaNameMap,
        IReadOnlyDictionary<string, MappedClrType>? mappedTypes = null)
    {
        // A component mapped to an existing CLR type is opaque: it has no directional variants, its
        // readOnly/writeOnly properties do not make the schemas referencing it directional, and the
        // scope traversal does not look into it.
        var analysedSchemas = mappedTypes is { Count: > 0 }
            ? schemas.Where(s => !mappedTypes.ContainsKey(s.Key)).ToDictionary(s => s.Key, s => s.Value, StringComparer.Ordinal)
            : schemas;

        var directionalSchemas = handling == ReadWriteSchemaHandling.Ignore
            ? new HashSet<string>(StringComparer.Ordinal)
            : ComputeDirectionalSchemas(analysedSchemas);

        var requestScopedSchemas = new HashSet<string>(StringComparer.Ordinal);
        var responseScopedSchemas = new HashSet<string>(StringComparer.Ordinal);

        if (handling != ReadWriteSchemaHandling.Ignore)
        {
            foreach (var operation in operations)
            {
                // Only traverse request-body schemas that the generator will actually emit
                // (application/json, multipart/form-data, or no recognised content type).
                // ShouldGenerateBody guarantees requestBody and Schema are both non-null when true.
                OpenApiSchema? requestBodySchema = null;
                if (TypeMapper.ShouldGenerateBody(operation.RequestBody)
                    && operation.RequestBody?.Schema is { } bodySchema)
                {
                    requestBodySchema = bodySchema;
                }

                TraverseOperationSchemaGraph(
                    requestBodySchema,
                    SchemaGenerationScope.Request,
                    handling,
                    analysedSchemas,
                    directionalSchemas,
                    requestScopedSchemas,
                    responseScopedSchemas);

                foreach (var response in operation.Responses)
                {
                    TraverseOperationSchemaGraph(
                        response.Schema,
                        SchemaGenerationScope.Response,
                        handling,
                        analysedSchemas,
                        directionalSchemas,
                        requestScopedSchemas,
                        responseScopedSchemas);
                }
            }
        }

        return new SchemaDirectionalityAnalysis(
            handling,
            schemas,
            directionalSchemas,
            requestScopedSchemas,
            responseScopedSchemas,
            schemaNameMap)
        {
            _mappedTypes = mappedTypes ?? new Dictionary<string, MappedClrType>(StringComparer.Ordinal),
        };
    }

    private IReadOnlyDictionary<string, MappedClrType> _mappedTypes = new Dictionary<string, MappedClrType>(StringComparer.Ordinal);

    /// <summary>
    /// The existing CLR type a component is mapped to through <c>&lt;MinimalOpenApiType&gt;</c>, or
    /// <see langword="null"/>. Mapped components generate no type of their own.
    /// </summary>
    public MappedClrType? ResolveMapped(string schemaName)
        => _mappedTypes.TryGetValue(schemaName, out var mapped) ? mapped : null;

    /// <summary>Whether a component is mapped to an existing CLR type.</summary>
    public bool IsMapped(string schemaName) => _mappedTypes.ContainsKey(schemaName);

    public bool ShouldFilterProperties(SchemaGenerationScope scope)
        => _handling != ReadWriteSchemaHandling.Ignore && scope != SchemaGenerationScope.Neutral;

    public bool ShouldIncludeProperty(OpenApiSchema propertySchema, SchemaGenerationScope scope)
    {
        if (!ShouldFilterProperties(scope))
            return true;

        return scope switch
        {
            SchemaGenerationScope.Request => !propertySchema.ReadOnly,
            SchemaGenerationScope.Response => !propertySchema.WriteOnly,
            _ => true
        };
    }

    public bool ShouldGenerateScope(string schemaName, SchemaGenerationScope scope) => scope switch
    {
        SchemaGenerationScope.Request => _requestScopedSchemas.Contains(schemaName) && IsScopeEligible(schemaName),
        SchemaGenerationScope.Response => _responseScopedSchemas.Contains(schemaName) && IsScopeEligible(schemaName),
        _ => true
    };

    /// <summary>
    /// Whether values of <paramref name="schema"/> may be <c>null</c>, following <c>$ref</c>s to the
    /// document's component schemas (see <see cref="TypeMapper.IsNullableSchema"/>).
    /// </summary>
    public bool IsNullable(OpenApiSchema schema) => TypeMapper.IsNullableSchema(schema, _schemas);

    /// <summary>
    /// Resolves a <c>$ref</c> schema name to the C# type name that will be emitted for
    /// <paramref name="scope"/>.  The returned name is always a valid normalised C# identifier
    /// (e.g. <c>BillingInvoiceStatus</c> rather than the raw OpenAPI key
    /// <c>Billing.InvoiceStatus</c>).
    /// </summary>
    /// <summary>The reference resolver to use when mapping schemas in <paramref name="scope"/>.</summary>
    public SchemaReferenceResolver References(SchemaGenerationScope scope) => scope switch
    {
        SchemaGenerationScope.Request => _requestReferences ??= CreateResolver(SchemaGenerationScope.Request),
        SchemaGenerationScope.Response => _responseReferences ??= CreateResolver(SchemaGenerationScope.Response),
        _ => _neutralReferences ??= CreateResolver(SchemaGenerationScope.Neutral),
    };

    private SchemaReferenceResolver? _neutralReferences;
    private SchemaReferenceResolver? _requestReferences;
    private SchemaReferenceResolver? _responseReferences;

    private SchemaReferenceResolver CreateResolver(SchemaGenerationScope scope)
        => new(referenceName => ResolveSchemaReference(referenceName, scope), ResolveAlias, ResolveMapped,
            name => _schemas.TryGetValue(name, out var component) ? component : null);

    /// <summary>
    /// The schema of a referenced component that generates no C# type (a named scalar, array or pure
    /// dictionary), or <see langword="null"/> when it generates one or is unknown.
    /// </summary>
    public OpenApiSchema? ResolveAlias(string referenceName)
    {
        if (_aliases.TryGetValue(referenceName, out var cached))
            return cached;

        var alias = _schemas.TryGetValue(referenceName, out var schema) && !DtoGenerator.GeneratesType(referenceName, schema, _schemas)
            ? schema
            : null;
        _aliases[referenceName] = alias;
        return alias;
    }

    private readonly Dictionary<string, OpenApiSchema?> _aliases = new(StringComparer.Ordinal);

    public string ResolveSchemaReference(string referenceName, SchemaGenerationScope scope)
    {
        var normalizedBase = _schemaNameMap.GetTypeName(referenceName);

        if (scope == SchemaGenerationScope.Request
            && _requestScopedSchemas.Contains(referenceName)
            && IsScopeEligible(referenceName))
            return normalizedBase + "Request";

        if (scope == SchemaGenerationScope.Response
            && _responseScopedSchemas.Contains(referenceName)
            && IsScopeEligible(referenceName))
            return normalizedBase + "Response";

        return normalizedBase;
    }

    private bool IsScopeEligible(string schemaName)
        => _schemas.TryGetValue(schemaName, out var schema) && schema.Enum is null;

    public static string ScopedSchemaName(string schemaName, SchemaGenerationScope scope) => scope switch
    {
        SchemaGenerationScope.Request => $"{schemaName}Request",
        SchemaGenerationScope.Response => $"{schemaName}Response",
        _ => schemaName
    };

    private static HashSet<string> ComputeDirectionalSchemas(IReadOnlyDictionary<string, OpenApiSchema> schemas)
    {
        var directionalSchemas = new HashSet<string>(StringComparer.Ordinal);
        var memo = new Dictionary<string, bool>(StringComparer.Ordinal);
        var visiting = new HashSet<string>(StringComparer.Ordinal);

        foreach (var schemaName in schemas.Keys)
        {
            if (NeedsDirectionality(schemaName, schemas, memo, visiting))
                directionalSchemas.Add(schemaName);
        }

        return directionalSchemas;
    }

    private static bool NeedsDirectionality(
        string schemaName,
        IReadOnlyDictionary<string, OpenApiSchema> schemas,
        Dictionary<string, bool> memo,
        HashSet<string> visiting)
    {
        if (!schemas.TryGetValue(schemaName, out var schema))
            return false;

        if (memo.TryGetValue(schemaName, out var cached))
            return cached;

        if (!visiting.Add(schemaName))
            return false;

        var inlineVisiting = new HashSet<OpenApiSchema>(ReferenceEqualityComparer.Instance);
        var needsDirectionality = NeedsDirectionality(schema, schemas, memo, visiting, inlineVisiting);

        visiting.Remove(schemaName);
        memo[schemaName] = needsDirectionality;
        return needsDirectionality;
    }

    private static bool NeedsDirectionality(
        OpenApiSchema schema,
        IReadOnlyDictionary<string, OpenApiSchema> schemas,
        Dictionary<string, bool> memo,
        HashSet<string> visitingRefs,
        HashSet<OpenApiSchema> visitingInline)
    {
        if (!visitingInline.Add(schema))
            return false;

        if (schema.Properties.Any(p => p.Value.ReadOnly || p.Value.WriteOnly))
            return true;

        foreach (var child in EnumerateChildSchemas(schema))
        {
            if (child.Reference is { } reference)
            {
                if (NeedsDirectionality(reference, schemas, memo, visitingRefs))
                    return true;
                continue;
            }

            if (NeedsDirectionality(child, schemas, memo, visitingRefs, visitingInline))
                return true;
        }

        return false;
    }

    private static void TraverseOperationSchemaGraph(
        OpenApiSchema? schema,
        SchemaGenerationScope scope,
        ReadWriteSchemaHandling handling,
        IReadOnlyDictionary<string, OpenApiSchema> schemas,
        HashSet<string> directionalSchemas,
        HashSet<string> requestScopedSchemas,
        HashSet<string> responseScopedSchemas)
    {
        var visitedRefs = new HashSet<(string Name, SchemaGenerationScope Scope)>();
        var visitedInline = new HashSet<OpenApiSchema>(ReferenceEqualityComparer.Instance);
        TraverseSchema(
            schema,
            scope,
            handling,
            schemas,
            directionalSchemas,
            requestScopedSchemas,
            responseScopedSchemas,
            visitedRefs,
            visitedInline);
    }

    private static void TraverseSchema(
        OpenApiSchema? schema,
        SchemaGenerationScope scope,
        ReadWriteSchemaHandling handling,
        IReadOnlyDictionary<string, OpenApiSchema> schemas,
        HashSet<string> directionalSchemas,
        HashSet<string> requestScopedSchemas,
        HashSet<string> responseScopedSchemas,
        HashSet<(string Name, SchemaGenerationScope Scope)> visitedRefs,
        HashSet<OpenApiSchema> visitedInline)
    {
        if (schema is null)
            return;

        if (schema.Reference is { } reference)
        {
            if (!visitedRefs.Add((reference, scope)))
                return;

            if (scope == SchemaGenerationScope.Request
                && (handling == ReadWriteSchemaHandling.Split || directionalSchemas.Contains(reference)))
            {
                requestScopedSchemas.Add(reference);
            }

            if (scope == SchemaGenerationScope.Response
                && (handling == ReadWriteSchemaHandling.Split || directionalSchemas.Contains(reference)))
            {
                responseScopedSchemas.Add(reference);
            }

            if (schemas.TryGetValue(reference, out var targetSchema))
            {
                TraverseSchema(
                    targetSchema,
                    scope,
                    handling,
                    schemas,
                    directionalSchemas,
                    requestScopedSchemas,
                    responseScopedSchemas,
                    visitedRefs,
                    visitedInline);
            }

            return;
        }

        if (!visitedInline.Add(schema))
            return;

        foreach (var child in EnumerateChildSchemas(schema))
        {
            TraverseSchema(
                child,
                scope,
                handling,
                schemas,
                directionalSchemas,
                requestScopedSchemas,
                responseScopedSchemas,
                visitedRefs,
                visitedInline);
        }
    }

    private static IEnumerable<OpenApiSchema> EnumerateChildSchemas(OpenApiSchema schema)
    {
        foreach (var property in schema.Properties.Values)
            yield return property;

        if (schema.Items is not null)
            yield return schema.Items;

        if (schema.AdditionalProperties is not null)
            yield return schema.AdditionalProperties;

        foreach (var allOfSchema in schema.AllOf)
            yield return allOfSchema;

        if (schema.OneOf is { } oneOf)
        {
            foreach (var alternative in oneOf)
                yield return alternative;
        }

        if (schema.AnyOf is { } anyOf)
        {
            foreach (var alternative in anyOf)
                yield return alternative;
        }
    }

    private sealed class ReferenceEqualityComparer : IEqualityComparer<OpenApiSchema>
    {
        public static readonly ReferenceEqualityComparer Instance = new();

        public bool Equals(OpenApiSchema? x, OpenApiSchema? y) => ReferenceEquals(x, y);

        public int GetHashCode(OpenApiSchema obj) => RuntimeHelpers.GetHashCode(obj);
    }
}