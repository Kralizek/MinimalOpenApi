using System.Collections.Immutable;

using Microsoft.CodeAnalysis;

namespace MinimalOpenAPI.Generator.CodeGen;

/// <summary>A <c>&lt;MinimalOpenApiType&gt;</c> item: a component schema mapped to an existing CLR type.</summary>
internal sealed record TypeMappingItem(string? OpenApiFile, string? Include, string? ClrType);

/// <summary>An existing CLR type that replaces the generated type of a component schema.</summary>
/// <param name="TypeName">The fully qualified (<c>global::</c>) C# type name.</param>
/// <param name="IsValueType">Whether the type is a value type (so a nullable usage becomes <c>Nullable&lt;T&gt;</c>).</param>
internal sealed record MappedClrType(string TypeName, bool IsValueType);

/// <summary>A <see cref="TypeMappingItem"/> with its <c>ClrType</c> resolved against the compilation.</summary>
/// <param name="Item">The configured item.</param>
/// <param name="Type">The resolved type, or <see langword="null"/> when <paramref name="Error"/> is set.</param>
/// <param name="Error">Why <c>ClrType</c> could not be resolved, phrased to follow "which ...".</param>
internal sealed record ResolvedTypeMapping(TypeMappingItem Item, MappedClrType? Type, string? Error);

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

        var candidates = compilation.GetTypesByMetadataName(metadataName);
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

        return new ResolvedTypeMapping(
            item,
            new MappedClrType(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), type.IsValueType),
            null);

        ResolvedTypeMapping Failed(string error) => new(item, null, error);
    }
}