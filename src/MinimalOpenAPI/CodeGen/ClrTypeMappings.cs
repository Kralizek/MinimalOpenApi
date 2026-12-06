using System.Collections.Immutable;

using Microsoft.CodeAnalysis;

namespace MinimalOpenAPI.Generator.CodeGen;

/// <summary>A <c>&lt;MinimalOpenApiType&gt;</c> item: a component schema mapped to an existing CLR type.</summary>
internal sealed record TypeMappingItem(string? OpenApiFile, string? Include, string? ClrType);

/// <summary>An existing CLR type that replaces the generated type of a component schema.</summary>
/// <param name="TypeName">The fully qualified (<c>global::</c>) C# type name.</param>
/// <param name="IsValueType">Whether the type is a value type (so a nullable usage becomes <c>Nullable&lt;T&gt;</c>).</param>
/// <param name="IsStringEnum">
/// Whether the type is an enum that declares a System.Text.Json string enum converter with
/// <c>[JsonConverter]</c>, so it reads and writes JSON strings wherever it is used.
/// </param>
internal sealed record MappedClrType(string TypeName, bool IsValueType, bool IsStringEnum = false)
{
    private const string JsonConverterAttributeName = "System.Text.Json.Serialization.JsonConverterAttribute";
    private const string JsonStringEnumConverterName = "System.Text.Json.Serialization.JsonStringEnumConverter";

    /// <summary>Whether the cookie binder can parse this type; unknown until its symbol is available.</summary>
    public bool? SupportsCookieBinding { get; init; }

    /// <summary>Describes <paramref name="type"/> as a mapped CLR type.</summary>
    public static MappedClrType FromSymbol(ITypeSymbol type)
        => new(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), type.IsValueType, IsStringEnumType(type))
        {
            SupportsCookieBinding = type is INamedTypeSymbol named && SupportsCookieParser(named),
        };

    private static bool SupportsCookieParser(INamedTypeSymbol type)
    {
        if (type.SpecialType is SpecialType.System_String or SpecialType.System_Boolean)
            return true;

        for (var declaring = type; declaring is not null; declaring = declaring.BaseType)
        {
            foreach (var method in declaring.GetMembers("TryParse").OfType<IMethodSymbol>())
            {
                if (!method.IsStatic || method.IsAbstract || method.IsGenericMethod
                    || method.DeclaredAccessibility != Accessibility.Public || method.ReturnType.SpecialType != SpecialType.System_Boolean
                    || method.Parameters is not [var raw, var provider, var result])
                    continue;

                if (raw is { RefKind: RefKind.None, Type.SpecialType: SpecialType.System_String }
                    && provider.RefKind == RefKind.None
                    && provider.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) == "global::System.IFormatProvider"
                    && result.RefKind == RefKind.Out && SymbolEqualityComparer.Default.Equals(result.Type, type))
                    return true;
            }
        }

        return false;
    }

    private static bool IsStringEnumType(ITypeSymbol type)
        => type.TypeKind == TypeKind.Enum
           && type.GetAttributes().Any(attribute =>
               attribute.AttributeClass?.ToDisplayString() == JsonConverterAttributeName
               && attribute.ConstructorArguments is [{ Value: ITypeSymbol converter }]
               && IsStringEnumConverter(converter));

    private static bool IsStringEnumConverter(ITypeSymbol converter)
    {
        for (var current = converter as INamedTypeSymbol; current is not null; current = current.BaseType)
        {
            var definition = current.OriginalDefinition;
            var name = definition.ContainingNamespace is null
                ? definition.MetadataName
                : $"{definition.ContainingNamespace.ToDisplayString()}.{definition.MetadataName}";
            if (name is JsonStringEnumConverterName or JsonStringEnumConverterName + "`1")
                return true;
        }

        return false;
    }
}

/// <summary>A <see cref="TypeMappingItem"/> with its <c>ClrType</c> resolved against the compilation.</summary>
/// <param name="Item">The configured item.</param>
/// <param name="Type">The resolved type, or <see langword="null"/> when <paramref name="Error"/> is set.</param>
/// <param name="Error">Why <c>ClrType</c> could not be resolved, phrased to follow "which ...".</param>
internal sealed record ResolvedTypeMapping(TypeMappingItem Item, MappedClrType? Type, string? Error)
{
    /// <summary>
    /// The type's construction-relevant members, inspected in the regular phase only (the pre-compilation phase cannot
    /// see the consumer's types), to construct mapped multipart components; <see langword="null"/> when not inspected.
    /// </summary>
    public ClrConstructionShape? Construction { get; init; }
}

/// <summary>Equatable, ordered list of resolved type mappings.</summary>
internal sealed class ResolvedTypeMappings(IReadOnlyList<ResolvedTypeMapping> items) : IEquatable<ResolvedTypeMappings>
{
    public IReadOnlyList<ResolvedTypeMapping> Items { get; } = items;

    public bool Equals(ResolvedTypeMappings? other) => other is not null && Items.SequenceEqual(other.Items);

    public override bool Equals(object? obj) => Equals(obj as ResolvedTypeMappings);

    public override int GetHashCode()
    {
        var hash = 17;
        foreach (var item in Items)
            hash = unchecked((hash * 31) + item.GetHashCode());
        return hash;
    }
}

/// <summary>
/// Resolves the <c>ClrType</c> of <c>&lt;MinimalOpenApiType&gt;</c> items to types declared in the
/// consuming project or in the assemblies it references.
/// </summary>
internal static class ClrTypeMappingResolver
{
    public static ResolvedTypeMappings Resolve(ImmutableArray<TypeMappingItem> items, Compilation compilation, CancellationToken cancellationToken)
    {
        var resolved = new List<ResolvedTypeMapping>(items.Length);
        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            resolved.Add(Resolve(item, compilation));
        }

        return new ResolvedTypeMappings(resolved);
    }

    private static ResolvedTypeMapping Resolve(TypeMappingItem item, Compilation compilation)
    {
        if (string.IsNullOrWhiteSpace(item.ClrType))
            return new ResolvedTypeMapping(item, null, null);

        var metadataName = item.ClrType!.Trim();
        if (metadataName.StartsWith("global::", StringComparison.Ordinal))
            metadataName = metadataName.Substring("global::".Length);

        // Types generated by MinimalOpenAPI for this project are not mapping targets. With pre-compilation
        // output they are part of the compilation; without it they are not. Ignoring them keeps MOA024 the same.
        var candidates = compilation.GetTypesByMetadataName(metadataName).RemoveAll(IsGeneratedByMinimalOpenApi);
        if (candidates.IsEmpty)
            return Failed("could not be found in this project or the assemblies it references (use the namespace-qualified metadata name; nested types use '+')");

        var accessible = candidates.Where(t => compilation.IsSymbolAccessibleWithin(t, compilation.Assembly)).ToList();
        if (accessible.Count == 0)
            return Failed("is not accessible from this project");

        // Like Compilation.GetTypeByMetadataName: a type declared in this project wins over referenced ones.
        var own = accessible.Where(t => SymbolEqualityComparer.Default.Equals(t.ContainingAssembly, compilation.Assembly)).ToList();
        var chosen = own.Count == 1 ? own : accessible;
        if (chosen.Count > 1)
        {
            return Failed("is ambiguous: it is declared in " +
                string.Join(", ", chosen.Select(t => $"'{t.ContainingAssembly?.Name}'").OrderBy(n => n, StringComparer.Ordinal)));
        }

        var type = chosen[0];
        if (type.IsGenericType)
            return Failed("is a generic type, which MinimalOpenApiType does not support");

        return new ResolvedTypeMapping(item, MappedClrType.FromSymbol(type), null)
        {
            Construction = ClrConstructionShape.FromSymbol(type, compilation),
        };

        ResolvedTypeMapping Failed(string error) => new(item, null, error);
    }

    /// <summary>
    /// Whether <paramref name="type"/> is declared only in sources this generator added to the compilation
    /// (generated trees are placed under the generator's assembly and type name).
    /// </summary>
    private static bool IsGeneratedByMinimalOpenApi(INamedTypeSymbol type)
    {
        var references = type.DeclaringSyntaxReferences;
        if (references.IsEmpty)
            return false;

        foreach (var reference in references)
        {
            var path = reference.SyntaxTree.FilePath.Replace('\\', '/');
            if (path.IndexOf(GeneratedTreeSegment, StringComparison.Ordinal) < 0)
                return false;
        }

        return true;
    }

    private static readonly string GeneratedTreeSegment = typeof(MinimalOpenApiGenerator).FullName + "/";
}