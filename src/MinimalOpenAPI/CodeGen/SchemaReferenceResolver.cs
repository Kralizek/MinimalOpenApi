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

    /// <summary>
    /// The existing CLR type a referenced component is mapped to through <c>&lt;MinimalOpenApiType&gt;</c>,
    /// or <see langword="null"/> when it is not mapped.
    /// </summary>
    public MappedClrType? ResolveMapped(string referenceName) => _resolveMapped(referenceName);

    /// <summary>The generated type name (without namespace) of a referenced component.</summary>
    public string ResolveTypeName(string referenceName) => _resolveTypeName(referenceName);

    /// <summary>
    /// The schema of a referenced component that generates no C# type, or <see langword="null"/> when
    /// the component generates one.
    /// </summary>
    public OpenApiSchema? ResolveAlias(string referenceName) => _resolveAlias(referenceName);

    public OpenApiSchema? ResolveComponent(string referenceName) => _resolveComponent(referenceName);
}