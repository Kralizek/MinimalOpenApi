using MinimalOpenAPI.Abstractions.Models;

namespace MinimalOpenAPI.Generator.CodeGen;

/// <summary>
/// Resolves <c>$ref</c>s to component schemas while mapping schemas to C# types.
/// <para>
/// A referenced component either generates a C# type (an object record or an enum), in which case
/// the reference maps to that type's (scope-specific) name, or it is an <em>alias</em>: a named scalar,
/// array or pure dictionary schema that generates no type, in which case the reference maps to the
/// C# type of the component's own schema. A component mapped to an existing CLR type through
/// <c>&lt;MinimalOpenApiType&gt;</c> maps to that type, before either of the above.
/// </para>
/// </summary>
internal sealed class SchemaReferenceResolver
{
    private readonly Func<string, string> _resolveTypeName;
    private readonly Func<string, OpenApiSchema?> _resolveAlias;
    private readonly Func<string, MappedClrType?> _resolveMapped;
    private readonly Func<string, OpenApiSchema?> _resolveComponent;

    public SchemaReferenceResolver(
        Func<string, string> resolveTypeName,
        Func<string, OpenApiSchema?>? resolveAlias = null,
        Func<string, MappedClrType?>? resolveMapped = null,
        Func<string, OpenApiSchema?>? resolveComponent = null)
    {
        _resolveTypeName = resolveTypeName;
        _resolveAlias = resolveAlias ?? (static _ => null);
        _resolveMapped = resolveMapped ?? (static _ => null);
        _resolveComponent = resolveComponent ?? (static _ => null);
    }

    /// <summary>The generated type name (without namespace) of a referenced component.</summary>
    public string ResolveTypeName(string referenceName) => _resolveTypeName(referenceName);

    /// <summary>Resolves the schema and its CLR identity together, retaining the nearest authored default.</summary>
    public EffectiveSchema Resolve(OpenApiSchema schema)
    {
        HashSet<string>? visited = null;
        string? namedReference = null;
        string? terminalReference = null;
        MappedClrType? mapping = null;
        OpenApiSchema? authoredDefault = null;
        var nullable = false;
        var clrNullable = false;

        while (true)
        {
            nullable |= schema.Nullable;
            // Named and mapped CLR types keep their existing nullability at the reference site.
            if (namedReference is null && mapping is null)
                clrNullable |= schema.Nullable;
            if (authoredDefault is null && (schema.Default is not null || schema.HasNonScalarDefault))
                authoredDefault = schema;

            if (schema.Reference is not { } reference)
                return new(schema, namedReference, terminalReference, mapping, authoredDefault, nullable, clrNullable, IsResolved: true);

            visited ??= new(StringComparer.Ordinal);
            if (!visited.Add(reference))
                return new(schema, namedReference, terminalReference, mapping, authoredDefault, nullable, clrNullable, IsResolved: false);

            var alias = _resolveAlias(reference);
            if (namedReference is null && mapping is null)
            {
                mapping = _resolveMapped(reference);
                if (mapping is null && alias is null)
                    namedReference = reference;
            }

            terminalReference = reference;
            if ((alias ?? _resolveComponent(reference)) is not { } target)
                return new(schema, namedReference, terminalReference, mapping, authoredDefault, nullable, clrNullable, IsResolved: false);
            schema = target;
        }
    }

    internal readonly record struct EffectiveSchema(
        OpenApiSchema Schema,
        string? NamedReference,
        string? TerminalReference,
        MappedClrType? Mapping,
        OpenApiSchema? AuthoredDefault,
        bool Nullable,
        bool ClrNullable,
        bool IsResolved);
}