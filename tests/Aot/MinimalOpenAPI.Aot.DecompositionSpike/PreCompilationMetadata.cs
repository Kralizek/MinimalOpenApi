using System.Collections.Immutable;
using System.Reflection.Metadata;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AotProbe.DecompositionSpike;

/// <summary>What a mapped CLR type contributes to generated code (MinimalOpenAPI's <c>MappedClrType</c>).</summary>
/// <param name="IsValueType"><see langword="null"/> when it cannot be known before compilation.</param>
/// <param name="IsStringEnum"><see langword="null"/> when it cannot be known before compilation.</param>
/// <param name="Source">Where the facts came from: <c>metadata</c>, <c>compilation-reference</c> or <c>declaration</c>.</param>
public sealed record MappedTypeFacts(string TypeName, bool? IsValueType, bool? IsStringEnum, string Source);

/// <summary>A <c>MinimalOpenApiContracts</c> marker of a referenced assembly, with its mapped types.</summary>
public sealed record ReferencedContractsFacts(
    string SpecName,
    string ContractsNamespace,
    string DocumentHash,
    EquatableArray<MappedSchemaFacts> MappedTypes,
    string ReferenceKind);

public sealed record MappedSchemaFacts(string Schema, MappedTypeFacts Facts);

/// <summary>
/// Prototype of what a pre-compilation phase can learn from metadata references, with supported Roslyn
/// APIs only and without file I/O:
/// <list type="bullet">
///   <item><see cref="PortableExecutableReference"/> (file-backed or in-memory): <c>GetMetadata()</c> and
///   System.Reflection.Metadata, the reader Roslyn itself exposes through <see cref="ModuleMetadata"/>.</item>
///   <item><see cref="CompilationReference"/>: the referenced compilation's symbols. Only the consumer's own
///   compilation is unavailable before compilation, not the compilations it references.</item>
/// </list>
/// </summary>
public static class PreCompilationMetadata
{
    private const string ContractsAttribute = "MinimalOpenAPI.MinimalOpenApiContractsAttribute";
    private const string JsonConverterAttribute = "System.Text.Json.Serialization.JsonConverterAttribute";
    private const string JsonStringEnumConverter = "System.Text.Json.Serialization.JsonStringEnumConverter";

    /// <summary>Reads the contracts markers of one reference, resolving mapped types against <paramref name="all"/>.</summary>
    public static ImmutableArray<ReferencedContractsFacts> ReadContracts(MetadataReference reference, ImmutableArray<MetadataReference> all)
        => reference switch
        {
            CompilationReference compilation => ReadContracts(compilation.Compilation),
            PortableExecutableReference pe => ReadContracts(pe, all),
            _ => [],
        };

    /// <summary>Resolves a <c>ClrType</c> metadata name against the references, as the pre-compilation phase would.</summary>
    public static MappedTypeFacts ResolveClrType(string clrType, ImmutableArray<MetadataReference> references)
    {
        var metadataName = clrType.Trim();
        if (metadataName.StartsWith("global::", StringComparison.Ordinal))
        {
            metadataName = metadataName["global::".Length..];
        }

        foreach (var reference in references)
        {
            switch (reference)
            {
                case CompilationReference compilation when compilation.Compilation.Assembly.GetTypeByMetadataName(metadataName) is { } symbol:
                    return FromSymbol(symbol, "compilation-reference");
                case PortableExecutableReference pe when Index(pe).TryGetValue(metadataName, out var type):
                    return FromMetadata(type, references);
            }
        }

        // Declared in the consuming compilation, which does not exist yet: only the declaration is known.
        return new MappedTypeFacts(DisplayName(metadataName), null, null, "declaration");
    }

    /// <summary>Exactly what MinimalOpenAPI's <c>MappedClrType.FromSymbol</c> computes today.</summary>
    public static MappedTypeFacts FromSymbol(ITypeSymbol type, string source = "symbol")
        => new(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), type.IsValueType, IsStringEnum(type), source);

    private static ImmutableArray<ReferencedContractsFacts> ReadContracts(Compilation compilation)
    {
        var result = ImmutableArray.CreateBuilder<ReferencedContractsFacts>();
        foreach (var attribute in compilation.Assembly.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() != ContractsAttribute || attribute.ConstructorArguments.Length != 3)
            {
                continue;
            }

            var schemas = attribute.NamedArguments.FirstOrDefault(static a => a.Key == "MappedSchemas").Value;
            var types = attribute.NamedArguments.FirstOrDefault(static a => a.Key == "MappedTypes").Value;
            var mapped = schemas.IsNull || types.IsNull
                ? []
                : schemas.Values.Zip(types.Values, static (s, t) => new MappedSchemaFacts((string)s.Value!, FromSymbol((ITypeSymbol)t.Value!, "compilation-reference"))).ToImmutableArray();
            result.Add(new ReferencedContractsFacts(
                (string)attribute.ConstructorArguments[0].Value!,
                (string)attribute.ConstructorArguments[1].Value!,
                (string)attribute.ConstructorArguments[2].Value!,
                new EquatableArray<MappedSchemaFacts>(mapped),
                "CompilationReference"));
        }

        return result.ToImmutable();
    }

    private static ImmutableArray<ReferencedContractsFacts> ReadContracts(PortableExecutableReference reference, ImmutableArray<MetadataReference> all)
    {
        var result = ImmutableArray.CreateBuilder<ReferencedContractsFacts>();
        foreach (var (_, reader) in Readers(reference))
        {
            foreach (var handle in reader.GetAssemblyDefinition().GetCustomAttributes())
            {
                var attribute = reader.GetCustomAttribute(handle);
                if (AttributeTypeName(reader, attribute) != ContractsAttribute)
                {
                    continue;
                }

                var value = attribute.DecodeValue(TypeNameProvider.Instance);
                var schemas = NamedArray(value, "MappedSchemas");
                var types = NamedArray(value, "MappedTypes");
                var mapped = schemas.Zip(types, (s, t) =>
                    new MappedSchemaFacts(s, ResolveSerializedType(t, all))).ToImmutableArray();
                result.Add(new ReferencedContractsFacts(
                    (string)value.FixedArguments[0].Value!,
                    (string)value.FixedArguments[1].Value!,
                    (string)value.FixedArguments[2].Value!,
                    new EquatableArray<MappedSchemaFacts>(mapped),
                    reference.FilePath is null ? "PortableExecutableReference (in memory)" : "PortableExecutableReference (file)"));
            }
        }

        return result.ToImmutable();
    }

    /// <summary>A <c>typeof</c> attribute argument is stored as its serialized (assembly-qualified) name.</summary>
    private static MappedTypeFacts ResolveSerializedType(string serializedName, ImmutableArray<MetadataReference> all)
    {
        var comma = serializedName.IndexOf(',');
        var metadataName = comma < 0 ? serializedName : serializedName[..comma];
        var facts = ResolveClrType(metadataName, all);
        return facts with { Source = facts.Source == "declaration" ? "unresolved" : facts.Source };
    }

    private static MappedTypeFacts FromMetadata(MetadataType type, ImmutableArray<MetadataReference> references)
    {
        var definition = type.Reader.GetTypeDefinition(type.Handle);
        var baseType = BaseTypeName(type.Reader, definition.BaseType);
        var isEnum = baseType == "System.Enum";
        var isValueType = isEnum || baseType == "System.ValueType";
        var isStringEnum = isEnum && definition.GetCustomAttributes()
            .Select(type.Reader.GetCustomAttribute)
            .Where(attribute => AttributeTypeName(type.Reader, attribute) == JsonConverterAttribute)
            .Select(attribute => attribute.DecodeValue(TypeNameProvider.Instance))
            .Any(value => value.FixedArguments is [{ Value: string converter }] && IsStringEnumConverter(converter, references));
        return new MappedTypeFacts(DisplayName(type.MetadataName), isValueType, isStringEnum, "metadata");
    }

    private static bool IsStringEnumConverter(string serializedName, ImmutableArray<MetadataReference> references)
    {
        // Walk the converter's base types through the referenced metadata.
        var name = StripAssembly(serializedName);
        for (var depth = 0; depth < 16 && name is not null; depth++)
        {
            var open = GenericDefinitionName(name);
            if (open is JsonStringEnumConverter or JsonStringEnumConverter + "`1")
            {
                return true;
            }

            var found = references.OfType<PortableExecutableReference>()
                .Select(r => Index(r).TryGetValue(open, out var t) ? t : null)
                .FirstOrDefault(static t => t is not null);
            name = found is null ? null : BaseTypeName(found.Reader, found.Reader.GetTypeDefinition(found.Handle).BaseType);
        }

        return false;
    }

    private static bool IsStringEnum(ITypeSymbol type)
        => type.TypeKind == TypeKind.Enum
           && type.GetAttributes().Any(static attribute =>
               attribute.AttributeClass?.ToDisplayString() == JsonConverterAttribute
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
            if (name is JsonStringEnumConverter or JsonStringEnumConverter + "`1")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The C# name <c>SymbolDisplayFormat.FullyQualifiedFormat</c> gives a metadata name.</summary>
    public static string DisplayName(string metadataName)
    {
        if (SpecialTypes.TryGetValue(metadataName, out var keyword))
        {
            return keyword;
        }

        var segments = metadataName.Replace('+', '.').Split('.')
            .Select(static segment => SyntaxFacts.GetKeywordKind(segment) != SyntaxKind.None ? "@" + segment : segment);
        return "global::" + string.Join(".", segments);
    }

    private static readonly Dictionary<string, string> SpecialTypes = new(StringComparer.Ordinal)
    {
        ["System.Boolean"] = "bool",
        ["System.Byte"] = "byte",
        ["System.SByte"] = "sbyte",
        ["System.Char"] = "char",
        ["System.Decimal"] = "decimal",
        ["System.Double"] = "double",
        ["System.Single"] = "float",
        ["System.Int16"] = "short",
        ["System.UInt16"] = "ushort",
        ["System.Int32"] = "int",
        ["System.UInt32"] = "uint",
        ["System.Int64"] = "long",
        ["System.UInt64"] = "ulong",
        ["System.String"] = "string",
        ["System.Object"] = "object",
    };

    /// <summary>A type definition. <paramref name="Owner"/> keeps the metadata that backs <paramref name="Reader"/> alive: the index keeps readers, so it must keep their owner reachable too.</summary>
    private sealed record MetadataType(Metadata Owner, MetadataReader Reader, TypeDefinitionHandle Handle, string MetadataName);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PortableExecutableReference, Dictionary<string, MetadataType>> Indexes = new();

    /// <summary>Every type definition of a reference, by metadata name (nested types with <c>+</c>).</summary>
    private static Dictionary<string, MetadataType> Index(PortableExecutableReference reference)
        => Indexes.GetValue(reference, static r =>
        {
            var index = new Dictionary<string, MetadataType>(StringComparer.Ordinal);
            foreach (var (owner, reader) in Readers(r))
            {
                foreach (var handle in reader.TypeDefinitions)
                {
                    index.TryAdd(MetadataName(reader, handle), new MetadataType(owner, reader, handle, MetadataName(reader, handle)));
                }
            }

            return index;
        });

    private static IEnumerable<(Metadata Owner, MetadataReader Reader)> Readers(PortableExecutableReference reference)
    {
        Metadata metadata;
        try
        {
            metadata = reference.GetMetadata();
        }
        catch (Exception ex) when (ex is BadImageFormatException or IOException)
        {
            yield break;
        }

        var modules = metadata is AssemblyMetadata assembly ? assembly.GetModules() : [(ModuleMetadata)metadata];
        foreach (var module in modules)
        {
            yield return (metadata, module.GetMetadataReader());
        }
    }

    private static string MetadataName(MetadataReader reader, TypeDefinitionHandle handle)
    {
        var definition = reader.GetTypeDefinition(handle);
        var name = reader.GetString(definition.Name);
        var declaring = definition.GetDeclaringType();
        if (!declaring.IsNil)
        {
            return MetadataName(reader, declaring) + "+" + name;
        }

        var ns = reader.GetString(definition.Namespace);
        return ns.Length == 0 ? name : ns + "." + name;
    }

    /// <summary>The metadata name of a base type, or <see langword="null"/> for none (System.Object and interfaces have a nil base).</summary>
    private static string? BaseTypeName(MetadataReader reader, EntityHandle handle)
        => handle.IsNil ? null : handle.Kind switch
        {
            HandleKind.TypeDefinition => MetadataName(reader, (TypeDefinitionHandle)handle),
            HandleKind.TypeReference => TypeReferenceName(reader, (TypeReferenceHandle)handle),
            HandleKind.TypeSpecification => GenericBaseName(reader, (TypeSpecificationHandle)handle),
            _ => null,
        };

    private static string TypeReferenceName(MetadataReader reader, TypeReferenceHandle handle)
    {
        var reference = reader.GetTypeReference(handle);
        var name = reader.GetString(reference.Name);
        if (reference.ResolutionScope.Kind == HandleKind.TypeReference)
        {
            return TypeReferenceName(reader, (TypeReferenceHandle)reference.ResolutionScope) + "+" + name;
        }

        var ns = reader.GetString(reference.Namespace);
        return ns.Length == 0 ? name : ns + "." + name;
    }

    private static string? GenericBaseName(MetadataReader reader, TypeSpecificationHandle handle)
    {
        // A generic instantiation (for example JsonStringEnumConverter<TEnum>): its open definition.
        var blob = reader.GetBlobReader(reader.GetTypeSpecification(handle).Signature);
        if (blob.ReadSignatureTypeCode() != SignatureTypeCode.GenericTypeInstance)
        {
            return null;
        }

        blob.ReadSignatureTypeCode(); // class or value type
        var definition = blob.ReadTypeHandle();
        return BaseTypeName(reader, definition);
    }

    private static string? AttributeTypeName(MetadataReader reader, CustomAttribute attribute)
        => attribute.Constructor.Kind switch
        {
            HandleKind.MethodDefinition => MetadataName(reader, reader.GetMethodDefinition((MethodDefinitionHandle)attribute.Constructor).GetDeclaringType()),
            HandleKind.MemberReference => reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent is { Kind: HandleKind.TypeReference } parent
                ? TypeReferenceName(reader, (TypeReferenceHandle)parent)
                : null,
            _ => null,
        };

    private static IEnumerable<string> NamedArray(CustomAttributeValue<string> value, string name)
        => value.NamedArguments
            .Where(argument => argument.Name == name && argument.Value is ImmutableArray<CustomAttributeTypedArgument<string>>)
            .SelectMany(static argument => (ImmutableArray<CustomAttributeTypedArgument<string>>)argument.Value!)
            .Select(static item => (string)item.Value!);

    private static string StripAssembly(string serializedName)
    {
        // "Ns.Type`1[[Arg, Asm]], Asm" -> "Ns.Type`1[[Arg, Asm]]"; plain names lose the assembly part.
        var depth = 0;
        for (var i = 0; i < serializedName.Length; i++)
        {
            depth += serializedName[i] switch { '[' => 1, ']' => -1, _ => 0 };
            if (serializedName[i] == ',' && depth == 0)
            {
                return serializedName[..i];
            }
        }

        return serializedName;
    }

    private static string GenericDefinitionName(string name)
    {
        var bracket = name.IndexOf('[');
        return bracket < 0 ? name : name[..bracket];
    }

    /// <summary>Decodes attribute arguments, representing types by their (serialized) names.</summary>
    private sealed class TypeNameProvider : ICustomAttributeTypeProvider<string>
    {
        public static readonly TypeNameProvider Instance = new();

        public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode.ToString();

        public string GetSystemType() => "System.Type";

        public string GetSZArrayType(string elementType) => elementType + "[]";

        public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => MetadataName(reader, handle);

        public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) => TypeReferenceName(reader, handle);

        public string GetTypeFromSerializedName(string name) => name;

        public PrimitiveTypeCode GetUnderlyingEnumType(string type) => PrimitiveTypeCode.Int32;

        public bool IsSystemType(string type) => type == "System.Type";
    }
}